// FullLock.exe: тот же запускающий файл, что делает Unity (Source\WindowsPlayer\WindowsPlayer\Main.cpp),
// плюс загрузка, которая начинается сразу, пока движок ещё не поднялся.
//
// Загрузка — это драг-заезд, снятый в самой игре: <игра>_Data\StreamingAssets\Loading\drag.mp4,
// рядом drag.txt — сколько метров проехал лидер на каждом кадре. Положение в ролике и есть ход загрузки.
// Когда игра нарисовала свой мир, она шлёт этому окну WM_CLOSE (LoadingScreen.cs): машины доезжают
// до финиша, экран темнеет, окно закрывается — и игра проявляет гараж из той же темноты.
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <Windows.h>
#include <objbase.h>
#include <shlobj.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <d3d11.h>
#include <d3d10.h>
#include <algorithm>
#include <cmath>
#include <cstdio>
#include <filesystem>
#include <string>
#include <vector>

#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "advapi32.lib")
#pragma comment(lib, "shell32.lib")
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "msimg32.lib")
#pragma comment(lib, "mfplat.lib")
#pragma comment(lib, "mfreadwrite.lib")
#pragma comment(lib, "mfuuid.lib")
#pragma comment(lib, "delayimp.lib")
#pragma comment(lib, "d3d11.lib")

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
static const double Distance = 402.34;   // м, четверть мили
static const double FilmRate = 60.0;
static const COLORREF Ink = RGB(14, 15, 17), Paper = RGB(236, 233, 226), Accent = RGB(255, 84, 33), Track = RGB(96, 96, 96);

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

// Сколько грузилось в прошлый раз: по этому числу машины распределяют дистанцию.
static double ReadExpected()
{
    DWORD ms = 0, size = sizeof ms;
    RegGetValueW(HKEY_CURRENT_USER, GameKey, L"LauncherLoadMs", RRF_RT_REG_DWORD, nullptr, &ms, &size);
    return ms ? std::min(std::max(ms / 1000.0, 3.0), 20.0) : 8.0;
}

static void WriteExpected(double seconds)
{
    DWORD ms = (DWORD)(seconds * 1000.0);
    RegSetKeyValueW(HKEY_CURRENT_USER, GameKey, L"LauncherLoadMs", REG_DWORD, &ms, sizeof ms);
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

// ───────────── ролик ─────────────

// Распаковку берёт на себя видеокарта: процессор в это время нужен движку. Не вышло — распакуем процессором.
static IMFDXGIDeviceManager* GraphicsDecoder()
{
    ID3D11Device* device = nullptr;
    if (FAILED(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, D3D11_CREATE_DEVICE_VIDEO_SUPPORT | D3D11_CREATE_DEVICE_BGRA_SUPPORT,
        nullptr, 0, D3D11_SDK_VERSION, &device, nullptr, nullptr))) return nullptr;
    ID3D10Multithread* guard = nullptr;
    if (SUCCEEDED(device->QueryInterface(IID_PPV_ARGS(&guard))))
    {
        guard->SetMultithreadProtected(TRUE);
        guard->Release();
    }
    IMFDXGIDeviceManager* manager = nullptr;
    UINT token = 0;
    if (FAILED(MFCreateDXGIDeviceManager(&token, &manager)) || FAILED(manager->ResetDevice(device, token)))
    {
        if (manager) manager->Release();
        manager = nullptr;
    }
    device->Release();
    return manager;
}

struct Film
{
    IMFSourceReader* reader = nullptr;
    int width = 0, height = 0, stride = 0;      // видимый кадр и ширина строки в буфере
    double length = 0.0, at = -1.0;             // с
    bool ended = false;
    std::vector<BYTE> pixels;                   // сверху вниз, BGRX
    std::vector<float> meters;

    bool Open(const std::wstring& folder)
    {
        // Media Foundation есть не во всех сборках Windows (N-редакции): без неё останется тёмный экран с полосой.
        if (!LoadLibraryW(L"mfplat.dll") || !LoadLibraryW(L"mfreadwrite.dll")) return false;
        if (FAILED(MFStartup(MF_VERSION, MFSTARTUP_LITE))) return false;
        IMFDXGIDeviceManager* graphics = GraphicsDecoder();
        IMFAttributes* options = nullptr;
        MFCreateAttributes(&options, 2);
        if (graphics)
        {
            options->SetUnknown(MF_SOURCE_READER_D3D_MANAGER, graphics);
            options->SetUINT32(MF_SOURCE_READER_ENABLE_ADVANCED_VIDEO_PROCESSING, TRUE);
        }
        else options->SetUINT32(MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING, TRUE);
        HRESULT opened = MFCreateSourceReaderFromURL((folder + L"drag.mp4").c_str(), options, &reader);
        options->Release();
        if (graphics) graphics->Release();
        if (FAILED(opened)) return false;

        IMFMediaType* wanted = nullptr;
        MFCreateMediaType(&wanted);
        wanted->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video);
        wanted->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_RGB32);
        HRESULT set = reader->SetCurrentMediaType((DWORD)MF_SOURCE_READER_FIRST_VIDEO_STREAM, nullptr, wanted);
        wanted->Release();
        IMFMediaType* actual = nullptr;
        if (FAILED(set) || FAILED(reader->GetCurrentMediaType((DWORD)MF_SOURCE_READER_FIRST_VIDEO_STREAM, &actual))) return false;
        UINT32 w = 0, h = 0;
        MFGetAttributeSize(actual, MF_MT_FRAME_SIZE, &w, &h);
        stride = (int)w;
        width = (int)w;
        height = (int)h;
        MFVideoArea shown = {};
        if (SUCCEEDED(actual->GetBlob(MF_MT_MINIMUM_DISPLAY_APERTURE, (UINT8*)&shown, sizeof shown, nullptr)) && shown.Area.cx > 0)
        {
            width = shown.Area.cx;
            height = shown.Area.cy;
        }
        actual->Release();

        PROPVARIANT duration;
        PropVariantInit(&duration);
        if (SUCCEEDED(reader->GetPresentationAttribute((DWORD)MF_SOURCE_READER_MEDIASOURCE, MF_PD_DURATION, &duration)))
            length = duration.uhVal.QuadPart / 1e7;
        PropVariantClear(&duration);

        FILE* list = nullptr;
        if (_wfopen_s(&list, (folder + L"drag.txt").c_str(), L"r") == 0 && list)
        {
            float value;
            while (fscanf_s(list, "%f", &value) == 1) meters.push_back(value);
            fclose(list);
        }
        pixels.assign((size_t)width * height * 4, 0);
        return length > 0.0 && !meters.empty();
    }

    // Читает кадры по порядку до нужного времени; пропущенные не копируются.
    void Seek(double time)
    {
        IMFSample* latest = nullptr;
        while (!ended && at < time)
        {
            DWORD flags = 0;
            LONGLONG stamp = 0;
            IMFSample* sample = nullptr;
            if (FAILED(reader->ReadSample((DWORD)MF_SOURCE_READER_FIRST_VIDEO_STREAM, 0, nullptr, &flags, &stamp, &sample))) ended = true;
            if (flags & MF_SOURCE_READERF_ENDOFSTREAM) ended = true;
            if (!sample) continue;
            if (latest) latest->Release();
            latest = sample;
            at = stamp / 1e7;
        }
        if (latest)
        {
            Copy(latest);
            latest->Release();
        }
    }

    void Copy(IMFSample* sample)
    {
        IMFMediaBuffer* buffer = nullptr;
        if (FAILED(sample->ConvertToContiguousBuffer(&buffer))) return;
        IMF2DBuffer* flat = nullptr;
        BYTE* first = nullptr;
        LONG pitch = 0;
        if (SUCCEEDED(buffer->QueryInterface(IID_PPV_ARGS(&flat))) && SUCCEEDED(flat->Lock2D(&first, &pitch)))
        {
            for (int y = 0; y < height; y++) memcpy(&pixels[(size_t)y * width * 4], first + (ptrdiff_t)y * pitch, (size_t)width * 4);
            flat->Unlock2D();
        }
        if (flat) flat->Release();
        buffer->Release();
    }

    float MetersAt(double time) const
    {
        if (meters.empty()) return 0.0f;
        size_t index = (size_t)std::max(0.0, time * FilmRate);
        return meters[std::min(index, meters.size() - 1)];
    }

    // Когда лидер пересекает финиш.
    double LineTime() const
    {
        for (size_t i = 0; i < meters.size(); i++)
            if (meters[i] >= Distance - 0.5) return i / FilmRate;
        return length;
    }
};

// ───────────── окно ─────────────

static Film film;
static bool filmed, ready;
static double position, line = 1.0, expected = 8.0;
static std::wstring tip;
static LARGE_INTEGER began, last, frequency, signalled;

static double Since(const LARGE_INTEGER& from)
{
    LARGE_INTEGER now;
    QueryPerformanceCounter(&now);
    return (now.QuadPart - from.QuadPart) / (double)frequency.QuadPart;
}

static void Fill(HDC target, int left, int top, int right, int bottom, COLORREF color)
{
    RECT area = { left, top, right, bottom };
    SetDCBrushColor(target, color);
    FillRect(target, &area, (HBRUSH)GetStockObject(DC_BRUSH));
}

// Затемнение поверх прямоугольника: однотонный пиксель, растянутый с прозрачностью.
static void Shade(HDC target, const RECT& area, BYTE alpha)
{
    static HDC dot;
    if (!dot)
    {
        dot = CreateCompatibleDC(target);
        SelectObject(dot, CreateCompatibleBitmap(target, 1, 1));
        SetPixel(dot, 0, 0, Ink);
    }
    BLENDFUNCTION blend = { AC_SRC_OVER, 0, alpha, 0 };
    AlphaBlend(target, area.left, area.top, area.right - area.left, area.bottom - area.top, dot, 0, 0, 1, 1, blend);
}

static HFONT Face(int size, int weight, bool slanted)
{
    return CreateFontW(-size, 0, 0, 0, weight, slanted, 0, 0, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS,
        ANTIALIASED_QUALITY, DEFAULT_PITCH, L"Segoe UI");
}

static void Write(HDC target, HFONT font, const wchar_t* text, int x, int y, UINT align, COLORREF color)
{
    SelectObject(target, font);
    SetTextColor(target, color);
    SetTextAlign(target, align | TA_BASELINE);
    TextOutW(target, x, y, text, (int)wcslen(text));
}

static double Dark()
{
    if (!ready) return 0.0;
    double end = filmed ? std::min(film.length, line + 0.7) : line + 0.35;
    return std::min(std::max((position - (end - 0.4)) / 0.4, 0.0), 1.0);
}

static void Draw(HWND window, HDC target)
{
    RECT area;
    GetClientRect(window, &area);
    int width = area.right, height = area.bottom;
    static HDC back;
    if (!back)
    {
        back = CreateCompatibleDC(target);
        SelectObject(back, CreateCompatibleBitmap(target, width, height));
        SetBkMode(back, TRANSPARENT);
    }
    Fill(back, 0, 0, width, height, Ink);

    // Кадр вписан целиком, как вид самой игры: на экране 16:10 сверху и снизу остаются поля.
    int w = width, h = width * 9 / 16;
    if (h > height) { h = height; w = height * 16 / 9; }
    int left = (width - w) / 2, top = (height - h) / 2;
    float unit = h / 1080.0f;
    if (filmed && film.at >= 0.0)
    {
        BITMAPINFO info = {};
        info.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        info.bmiHeader.biWidth = film.width;
        info.bmiHeader.biHeight = -film.height;
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        SetStretchBltMode(back, w < film.width ? HALFTONE : COLORONCOLOR);
        StretchDIBits(back, left, top, w, h, 0, 0, film.width, film.height, film.pixels.data(), &info, DIB_RGB_COLORS, SRCCOPY);
    }
    // Подложка под подписи: три ступени, чтобы край не резал глаз.
    for (int step = 0; step < 3; step++)
    {
        RECT band = { left, top + h - (int)((210 - step * 40) * unit), left + w, top + h };
        Shade(back, band, 60);
    }

    double done = filmed ? film.MetersAt(position) / Distance : position / line;
    done = std::min(std::max(done, 0.0), 1.0);
    int x0 = left + (int)(64 * unit), x1 = left + w - (int)(64 * unit), y = top + h - (int)(58 * unit), thick = std::max(3, (int)(6 * unit));
    Fill(back, x0, y, x1, y + thick, Track);
    Fill(back, x0, y, x0 + (int)((x1 - x0) * done), y + thick, Accent);
    int square = std::max(3, (int)(9 * unit));
    for (int column = 0; column < 2; column++)
        for (int row = 0; row < 4; row++)
            if ((column + row) % 2 == 0)
                Fill(back, x1 + column * square, y + thick / 2 - 2 * square + row * square, x1 + (column + 1) * square, y + thick / 2 - 2 * square + (row + 1) * square, Paper);

    static HFONT title = Face((int)(64 * unit), FW_BOLD, true), number = Face((int)(48 * unit), FW_SEMIBOLD, true);
    Write(back, title, L"Full Lock", x0, y - (int)(22 * unit), TA_LEFT, Paper);
    wchar_t text[32];
    if (done >= 0.999) wcscpy_s(text, L"Финиш");
    else swprintf_s(text, L"%d из 402 м", (int)(done * Distance));
    Write(back, number, text, x1, y - (int)(22 * unit), TA_RIGHT, done >= 0.999 ? Accent : Paper);

    if (!tip.empty())
    {
        static HFONT hint = Face((int)(26 * unit), FW_NORMAL, false);
        SIZE size;
        SelectObject(back, hint);
        GetTextExtentPoint32W(back, tip.c_str(), (int)tip.size(), &size);
        RECT plate = { left + (int)(48 * unit), top + (int)(40 * unit), left + (int)(48 * unit) + size.cx + (int)(32 * unit), top + (int)(40 * unit) + size.cy + (int)(20 * unit) };
        Shade(back, plate, 170);
        SetTextColor(back, Paper);
        SetTextAlign(back, TA_LEFT | TA_TOP);
        TextOutW(back, plate.left + (int)(16 * unit), plate.top + (int)(10 * unit), tip.c_str(), (int)tip.size());
    }

    double dark = Dark();
    if (dark > 0.0)
    {
        RECT all = { 0, 0, width, height };
        Shade(back, all, (BYTE)(dark * 255));
    }
    BitBlt(target, 0, 0, width, height, back, 0, 0, SRCCOPY);
}

static void Step(HWND window)
{
    double now = Since(began), dt = std::min(Since(last), 0.1);
    QueryPerformanceCounter(&last);
    double hold = std::max(line - 1.0, 0.0);
    if (!ready)
    {
        // Пока игра грузится, до финиша не доезжаем: чем дольше тянется, тем медленнее едем.
        double u = now / expected;
        double part = u < 0.85 ? u : 0.85 + 0.15 * (1.0 - std::exp(-(u - 0.85) / 0.15));
        position = std::max(position, (filmed ? hold : line * 0.92) * part);
        if (now > GiveUp) { DestroyWindow(window); return; }
    }
    else
    {
        // Далеко до финиша — долетаем быстрее, но сам финиш идёт с обычной скоростью.
        double rate = position < line - 0.3 ? std::min(std::max((line - 0.3 - position) / 0.8, 2.5), 5.0) : 1.0;
        position += dt * rate;
        double end = filmed ? std::min(film.length, line + 0.7) : line + 0.35;
        if (position >= end || Since(signalled) > 4.0) { DestroyWindow(window); return; }      // ролик подтормаживает — не держим игрока
    }
    if (filmed) film.Seek(position);
    InvalidateRect(window, nullptr, FALSE);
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

static LRESULT CALLBACK Proc(HWND window, UINT message, WPARAM w, LPARAM l)
{
    switch (message)
    {
    case WM_ERASEBKGND: return 1;      // фон класса тёмный, а каждый кадр рисуется целиком
    case WM_PAINT:
    {
        PAINTSTRUCT paint;
        HDC dc = BeginPaint(window, &paint);
        Draw(window, dc);
        EndPaint(window, &paint);
        return 0;
    }
    case WM_TIMER:
        // Окно игры появилось под нашим — клавиатуру отдаём ему: без неё Unity стоит на паузе (runInBackground выключен).
        if (GetForegroundWindow() == window)
        {
            HWND game = nullptr;
            EnumWindows(FindGame, (LPARAM)&game);
            if (game && IsWindowVisible(game)) SetForegroundWindow(game);
        }
        Step(window);
        return 0;
    case WM_CLOSE:             // игра готова: доезжаем до финиша и закрываемся сами
        if (!ready)
        {
            ready = true;
            QueryPerformanceCounter(&signalled);
            WriteExpected(Since(began));
        }
        return 0;
    case WM_ACTIVATEAPP:       // свернул или переключился — не лезем поверх чужих окон
        SetWindowPos(window, w ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        return 0;
    case WM_DESTROY:
        PostQuitMessage(0);
        return 0;
    }
    return DefWindowProcW(window, message, w, l);
}

static std::wstring FilmFolder()
{
    wchar_t path[MAX_PATH];
    GetModuleFileNameW(nullptr, path, MAX_PATH);
    std::wstring folder(path);
    return folder.substr(0, folder.rfind(L'.')) + L"_Data\\StreamingAssets\\Loading\\";
}

static DWORD WINAPI Splash(LPVOID)
{
    CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    HINSTANCE instance = GetModuleHandleW(nullptr);
    WNDCLASSW kind = {};
    kind.lpfnWndProc = Proc;
    kind.hInstance = instance;
    kind.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    kind.hIcon = LoadIconW(instance, MAKEINTRESOURCEW(103));
    kind.lpszClassName = ClassName;
    RegisterClassW(&kind);
    HWND window = CreateWindowExW(WS_EX_TOPMOST | WS_EX_APPWINDOW, ClassName, L"Full Lock", WS_POPUP,
        0, 0, GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN), nullptr, nullptr, instance, nullptr);
    ShowWindow(window, SW_SHOW);
    HDC first = GetDC(window);          // сначала тёмный экран, ролик открывается чуть дольше
    Fill(first, 0, 0, GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN), Ink);
    ReleaseDC(window, first);

    expected = ReadExpected();
    tip = PickTip();
    filmed = film.Open(FilmFolder());
    line = filmed ? film.LineTime() : expected;
    if (filmed) film.Seek(0.0);
    QueryPerformanceCounter(&last);
    UpdateWindow(window);
    SetTimer(window, 1, 15, nullptr);

    MSG message;
    while (GetMessageW(&message, nullptr, 0, 0) > 0)
    {
        TranslateMessage(&message);
        DispatchMessageW(&message);
    }
    if (film.reader) film.reader->Release();
    CoUninitialize();
    return 0;
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, LPWSTR commandLine, int show)
{
    QueryPerformanceFrequency(&frequency);
    QueryPerformanceCounter(&began);
    last = began;
    if (!wcsstr(commandLine, L"-batchmode") && !wcsstr(commandLine, L"-nographics"))
    {
        MoveSaves();
        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        CloseHandle(CreateThread(nullptr, 0, Splash, nullptr, 0, nullptr));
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
    return run(instance, nullptr, commandLine, show);
}
