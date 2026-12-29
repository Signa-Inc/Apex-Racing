// FullLock.exe: тот же запускающий файл, что делает Unity (Source\WindowsPlayer\WindowsPlayer\Main.cpp),
// плюс загрузка, которая начинается сразу, пока движок ещё не поднялся.
//
// Загрузка — это гонка, которая рисуется на ходу (Race.cpp) из машин и обочины самой игры
// (<игра>_Data\StreamingAssets\Loading): она не зависит от того, сколько грузится.
// Когда игра нарисовала свой мир, она шлёт этому окну WM_CLOSE (LoadingScreen.cs): впереди появляются
// ворота финиша, машины проезжают их, экран темнеет, окно закрывается — и игра проявляет гараж из той же темноты.
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <Windows.h>
#include <dwmapi.h>
#include <objbase.h>
#include <shlobj.h>
#include <shellapi.h>
#include <algorithm>
#include <atomic>
#include <cstdio>
#include <filesystem>
#include <string>
#include <vector>

#include "Race.h"

#pragma comment(lib, "dwmapi.lib")
#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "advapi32.lib")
#pragma comment(lib, "shell32.lib")
#pragma comment(lib, "ole32.lib")

extern "C"
{
    __declspec(dllexport) DWORD NvOptimusEnablement = 0x00000001;          // на ноутбуках брать отдельную видеокарту
    __declspec(dllexport) int AmdPowerXpressRequestHighPerformance = 1;
    __declspec(dllexport) extern const UINT D3D12SDKVersion = 611;          // как в Main.cpp у Unity 6000.0.62f1
    __declspec(dllexport) extern const char* D3D12SDKPath = ".\\D3D12\\";
}

namespace fs = std::filesystem;

static const wchar_t* ClassName = L"ApexLoading";
static const wchar_t* GameKey = L"Software\\SignaInc\\Full Lock";      // там же, где настройки самой игры
static const wchar_t* OldKey = L"Software\\SignaInc\\Apex Racing";
static const double GiveUp = 40.0;       // с: игра не отозвалась — окно не должно висеть поверх всего
static const double Longest = 5.0;       // с после сигнала игры: дольше финиш не тянем
static const COLORREF Ink = RGB(14, 15, 17), Paper = RGB(236, 233, 226);

// ───────────── перенос сохранений после смены названия ─────────────

static fs::path Known(REFKNOWNFOLDERID id)
{
    PWSTR found = nullptr;
    fs::path result;
    if (SUCCEEDED(SHGetKnownFolderPath(id, 0, nullptr, &found))) result = found;
    CoTaskMemFree(found);
    return result;
}

// Настройки, прогресс, повторы и конфиги копируются (старые остаются), снимки и видео переезжают в новую папку.
static void MoveSaves()
{
    HKEY now, old;
    if (RegCreateKeyExW(HKEY_CURRENT_USER, GameKey, 0, nullptr, 0, KEY_ALL_ACCESS, nullptr, &now, nullptr) != ERROR_SUCCESS) return;
    const wchar_t* mark = L"MovedFromApexRacing";
    if (RegQueryValueExW(now, mark, nullptr, nullptr, nullptr, nullptr) != ERROR_SUCCESS)
    {
        if (RegOpenKeyExW(HKEY_CURRENT_USER, OldKey, 0, KEY_READ, &old) == ERROR_SUCCESS)
        {
            RegCopyTreeW(old, nullptr, now);
            RegCloseKey(old);
        }
        std::error_code ignored;
        fs::path low = Known(FOLDERID_LocalAppDataLow) / L"SignaInc";
        if (fs::exists(low / L"Apex Racing", ignored))
            fs::copy(low / L"Apex Racing", low / L"Full Lock", fs::copy_options::recursive | fs::copy_options::skip_existing, ignored);
        for (const GUID* id : { &FOLDERID_Pictures, &FOLDERID_Videos })
        {
            fs::path folder = Known(*id);
            if (fs::exists(folder / L"Apex Racing", ignored) && !fs::exists(folder / L"Full Lock", ignored))
                fs::rename(folder / L"Apex Racing", folder / L"Full Lock", ignored);
        }
        DWORD done = 1;
        RegSetValueExW(now, mark, 0, REG_DWORD, (const BYTE*)&done, sizeof done);
    }
    RegCloseKey(now);
}

// Подсказку игра записала в прошлый раз (LoadingScreen.cs): клавиши в ней те, что выбрал игрок.
static std::wstring PickTip()
{
    FILE* list = nullptr;
    fs::path file = Known(FOLDERID_LocalAppDataLow) / L"SignaInc" / L"Full Lock" / L"tips.txt";
    if (_wfopen_s(&list, file.c_str(), L"rb") != 0 || !list) return L"";
    std::vector<std::wstring> tips;
    char line[1024];
    while (fgets(line, sizeof line, list))
    {
        std::string text(line);
        if (text.rfind("\xEF\xBB\xBF", 0) == 0) text.erase(0, 3);
        while (!text.empty() && (text.back() == '\n' || text.back() == '\r')) text.pop_back();
        wchar_t wide[1024];
        int length = MultiByteToWideChar(CP_UTF8, 0, text.c_str(), (int)text.size(), wide, 1024);
        if (length > 0) tips.emplace_back(wide, length);
    }
    fclose(list);
    LARGE_INTEGER now;
    QueryPerformanceCounter(&now);
    return tips.empty() ? L"" : tips[(size_t)(now.QuadPart % tips.size())];
}

static std::wstring LoadingFolder()
{
    wchar_t path[MAX_PATH];
    GetModuleFileNameW(nullptr, path, MAX_PATH);
    std::wstring folder(path);
    return folder.substr(0, folder.rfind(L'.')) + L"_Data\\StreamingAssets\\Loading\\";
}

// ───────────── окно ─────────────

enum class Screen { Loading, Running, Plain, Done };
static std::atomic<Screen> screen{ Screen::Loading };
static std::atomic<bool> ready{ false }, stop{ false };
static LARGE_INTEGER began, frequency, signalled;
static HANDLE splashThread, renderThread;

static double Since(const LARGE_INTEGER& from)
{
    LARGE_INTEGER now;
    QueryPerformanceCounter(&now);
    return (now.QuadPart - from.QuadPart) / (double)frequency.QuadPart;
}

static BOOL CALLBACK FindGame(HWND window, LPARAM found)
{
    DWORD owner = 0;
    wchar_t kind[32];
    GetWindowThreadProcessId(window, &owner);
    if (owner != GetCurrentProcessId() || !GetClassNameW(window, kind, 32) || wcscmp(kind, L"UnityWndClass") != 0) return TRUE;
    *(HWND*)found = window;
    return FALSE;
}

// Без видеокарты или файлов остаётся тёмный экран с названием.
static void Plain(HWND window, HDC target)
{
    RECT area;
    GetClientRect(window, &area);
    SetDCBrushColor(target, Ink);
    FillRect(target, &area, (HBRUSH)GetStockObject(DC_BRUSH));
    int size = area.bottom / 14;
    HFONT font = CreateFontW(-size, 0, 0, 0, FW_BOLD, TRUE, 0, 0, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS,
        ANTIALIASED_QUALITY, DEFAULT_PITCH, L"Segoe UI");
    HGDIOBJ old = SelectObject(target, font);
    SetBkMode(target, TRANSPARENT);
    SetTextColor(target, Paper);
    DrawTextW(target, L"Full Lock", -1, &area, DT_CENTER | DT_VCENTER | DT_SINGLELINE);
    SelectObject(target, old);
    DeleteObject(font);
}

// Клавиатуру отдаём игре: без неё Unity стоит на паузе.
static void FocusGame(HWND window)
{
    if (GetForegroundWindow() != window) return;
    HWND game = nullptr;
    EnumWindows(FindGame, (LPARAM)&game);
    if (game && IsWindowVisible(game)) SetForegroundWindow(game);
}

// Держим загрузку над окном игры: оно чёрное, пока мир не нарисован. WM_ACTIVATEAPP тут не годится: он приходит и тогда,
// когда ввод берёт своё же окно из другого потока. Поэтому смотрим, чьё окно впереди: ушли в чужую программу — не лезем поверх неё.
static void KeepOnTop(HWND window)
{
    static bool had = false;
    HWND active = GetForegroundWindow();
    if (!active) return;                // ввод как раз переходит от окна к окну
    DWORD owner = 0;
    GetWindowThreadProcessId(active, &owner);
    const UINT still = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE;
    bool topmost = (GetWindowLongW(window, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
    if (owner != GetCurrentProcessId())
    {
        if (had && topmost) SetWindowPos(window, active, 0, 0, 0, 0, still);
        return;
    }
    had = true;
    bool covered = false;               // окно игры оказалось выше: в полном экране оно тоже может быть «поверх всех»
    for (HWND above = GetWindow(window, GW_HWNDPREV); above && !covered; above = GetWindow(above, GW_HWNDPREV))
    {
        DWORD other = 0;
        GetWindowThreadProcessId(above, &other);
        covered = other == owner && IsWindowVisible(above);
    }
    if (!topmost || covered) SetWindowPos(window, HWND_TOPMOST, 0, 0, 0, 0, still);
}

// Пока идёт загрузка, окно игры не видно ни на экране, ни в Alt+Tab: там остаётся только загрузка. Windows «укрывает»
// окно, но рисовать и принимать ввод оно продолжает. Перед закрытием загрузки окно игры открываем.
static void HideGame(BOOL hidden)
{
    HWND game = nullptr;
    EnumWindows(FindGame, (LPARAM)&game);
    if (game) DwmSetWindowAttribute(game, DWMWA_CLOAK, &hidden, sizeof hidden);
}

static LRESULT CALLBACK Proc(HWND window, UINT message, WPARAM w, LPARAM l)
{
    switch (message)
    {
    case WM_ERASEBKGND: return 1;      // фон класса тёмный, а каждый кадр рисуется целиком
    case WM_PAINT:
    {
        PAINTSTRUCT paint;
        HDC dc = BeginPaint(window, &paint);
        if (screen != Screen::Running) Plain(window, dc);
        EndPaint(window, &paint);
        return 0;
    }
    case WM_CLOSE:             // игра готова: впереди ворота финиша, после них закрываемся сами
        if (!ready)
        {
            ready = true;
            QueryPerformanceCounter(&signalled);
        }
        return 0;
    case WM_DESTROY:
        PostQuitMessage(0);
        return 0;
    }
    return DefWindowProcW(window, message, w, l);
}

static RaceSetup Setup()
{
    RaceSetup setup = {};
    setup.folder = LoadingFolder();
    setup.tip = PickTip();
    LARGE_INTEGER now;
    QueryPerformanceCounter(&now);
    setup.seed = (unsigned)now.QuadPart;
    return setup;
}

// Загрузка пошла не так — строка в журнал рядом с настройками, иначе причину потом не узнать.
static void Report(unsigned long where, const char* why)
{
    FILE* file = nullptr;
    fs::path path = Known(FOLDERID_LocalAppDataLow) / L"SignaInc" / L"Full Lock" / L"loading.log";
    if (_wfopen_s(&file, path.c_str(), L"a") != 0 || !file) return;
    SYSTEMTIME t;
    GetLocalTime(&t);
    fprintf(file, "%04d-%02d-%02d %02d:%02d %s; код %lu (0x%08lX)\n", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, why, where, where);
    fclose(file);
}

// Только этот поток обращается к гонке и видеокарте.
static DWORD WINAPI RenderSplash(LPVOID param)
{
    HWND window = (HWND)param;
    HRESULT com = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    try
    {
        RaceSetup setup = Setup();
        if (!stop && RaceStart(window, setup))
        {
            screen = Screen::Running;
            LARGE_INTEGER last;
            QueryPerformanceCounter(&last);
            while (!stop)
            {
                if (ready) RaceFinish();
                double dt = Since(last);
                QueryPerformanceCounter(&last);
                if (!RaceFrame(dt)) break;
            }
            if (!ready && !stop) Report(RaceError(), "гонка: кадры оборвались");
            screen = ready ? Screen::Done : Screen::Plain;      // гонка оборвалась сама (сбой видеокарты) — остаётся тёмный экран
        }
        else
        {
            if (!stop) Report(RaceError(), "гонка не запустилась");
            screen = Screen::Plain;
        }
    }
    catch (const std::exception& error)
    {
        Report(RaceError(), error.what());
        screen = Screen::Plain;
    }
    RaceStop();
    if (SUCCEEDED(com)) CoUninitialize();
    return 0;
}

// Сторож сам владеет окном и закрывает его, даже если загрузка или Present встали.
static DWORD WINAPI Splash(LPVOID)
{
    HINSTANCE instance = GetModuleHandleW(nullptr);
    WNDCLASSW kind = {};
    kind.lpfnWndProc = Proc;
    kind.hInstance = instance;
    kind.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    kind.hIcon = LoadIconW(instance, MAKEINTRESOURCEW(103));
    kind.lpszClassName = ClassName;
    kind.hbrBackground = CreateSolidBrush(Ink);
    RegisterClassW(&kind);
    HWND window = CreateWindowExW(WS_EX_TOPMOST | WS_EX_APPWINDOW, ClassName, L"Full Lock", WS_POPUP,
        0, 0, GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN), nullptr, nullptr, instance, nullptr);
    if (!window) return 0;
    ShowWindow(window, SW_SHOW);
    HDC first = GetDC(window);          // сначала тёмный экран с названием, гонка открывается чуть дольше
    Plain(window, first);
    ReleaseDC(window, first);

    renderThread = CreateThread(nullptr, 0, RenderSplash, window, 0, nullptr);
    if (!renderThread) screen = Screen::Plain;

    MSG message = {};
    bool plain = false;
    while (!stop && Since(began) < GiveUp)
    {
        Screen state = screen.load();
        if (state == Screen::Done || (ready && Since(signalled) >= (state == Screen::Plain ? 0.3 : Longest))) break;
        if (state == Screen::Plain && !plain)
        {
            plain = true;
            InvalidateRect(window, nullptr, FALSE);
        }
        if (PeekMessageW(&message, nullptr, 0, 0, PM_REMOVE))
        {
            if (message.message == WM_QUIT) break;
            TranslateMessage(&message);
            DispatchMessageW(&message);
            continue;
        }
        HideGame(TRUE);
        KeepOnTop(window);              // раньше, чем отдать ввод: занятая игра принимает его не сразу
        FocusGame(window);
        MsgWaitForMultipleObjects(0, nullptr, FALSE, 15, QS_ALLINPUT);
    }
    if (!ready && Since(began) >= GiveUp) Report(0, "игра не прислала сигнал, окно закрыто по времени");
    stop = true;
    HideGame(FALSE);
    ShowWindow(window, SW_HIDE);
    DestroyWindow(window);
    return 0;
}

// Проверка без экрана: заезд считается в невидимом окне, кадры пишутся в PNG.
//   FullLock.exe -loadshot <папка> [машина]
static int Shots(const wchar_t* folder, const wchar_t* car)
{
    CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    WNDCLASSW kind = {};
    kind.lpfnWndProc = DefWindowProcW;
    kind.hInstance = GetModuleHandleW(nullptr);
    kind.lpszClassName = L"ApexShots";
    RegisterClassW(&kind);
    HWND window = CreateWindowExW(0, kind.lpszClassName, L"", WS_POPUP, 0, 0, 1920, 1080, nullptr, nullptr, kind.hInstance, nullptr);
    RaceSetup setup = Setup();
    if (car) setup.car = car;
    setup.seed = 7;
    if (!RaceStart(window, setup)) return 2;
    CreateDirectoryW(folder, nullptr);
    double clock = 0.0, finished = -1.0;
    int shot = 0;
    for (int frame = 0; frame < 60 * 14; frame++)
    {
        if (finished < 0.0 && clock >= 9.0) { RaceFinish(); finished = clock; }
        if (!RaceFrame(1.0 / 60.0)) break;
        clock += 1.0 / 60.0;
        if (frame % 30 == 15)
        {
            wchar_t name[MAX_PATH];
            swprintf_s(name, L"%s\\load%02d.png", folder, shot++);
            RaceShot(name);
        }
    }
    RaceStop();
    return 0;
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, LPWSTR commandLine, int show)
{
    QueryPerformanceFrequency(&frequency);
    QueryPerformanceCounter(&began);
    int count = 0;
    LPWSTR* words = CommandLineToArgvW(GetCommandLineW(), &count);
    for (int i = 1; words && i + 1 < count; i++)
        if (wcscmp(words[i], L"-loadshot") == 0) return Shots(words[i + 1], i + 2 < count ? words[i + 2] : nullptr);
    // Те же проверки, что в DemoRun.Modes: они не посылают WM_CLOSE.
    const wchar_t* modes[] = { L"-demo", L"-capture", L"-keytest", L"-gputest", L"-benchmark", L"-garagetest",
        L"-laps", L"-drift", L"-look", L"-menutest", L"-racetest", L"-script", L"-perf", L"-loadingshot" };
    bool automatic = false, batch = false;
    for (int i = 1; words && i < count; i++)
    {
        if (!_wcsicmp(words[i], L"-batchmode") || !_wcsicmp(words[i], L"-nographics")) batch = true;
        for (const wchar_t* mode : modes) if (!_wcsicmp(words[i], mode)) automatic = true;
    }
    LocalFree(words);
    if (!batch)
    {
        MoveSaves();
        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        if (!automatic)
            splashThread = CreateThread(nullptr, 0, Splash, nullptr, 0, nullptr);
    }
    // UnityPlayer.dll грузим уже после окна: она большая.
    typedef int (*UnityMain)(HINSTANCE, LPCWSTR, LPWSTR, int);
    HMODULE player = LoadLibraryW(L"UnityPlayer.dll");
    UnityMain run = player ? (UnityMain)GetProcAddress(player, "UnityMain2") : nullptr;
    if (!run)
    {
        MessageBoxW(nullptr, L"Не найден UnityPlayer.dll рядом с игрой.", L"Full Lock", MB_ICONERROR);
        return 1;
    }
    int code = run(instance, nullptr, commandLine, show);
    // Игру закрыли, не дождавшись загрузки: сначала останавливаем заставку, иначе она рисует, пока всё разрушается.
    stop = true;
    if (splashThread) WaitForSingleObject(splashThread, 5000);
    if (renderThread) WaitForSingleObject(renderThread, 5000);
    return code;
}
