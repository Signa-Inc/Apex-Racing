// Гонка на экране загрузки: рисуется на ходу из моделей самой игры, поэтому не зависит от того, сколько грузится.
#pragma once
#include <Windows.h>
#include <string>

struct RaceSetup
{
    std::wstring folder;             // <игра>_Data\StreamingAssets\Loading\, с косой чертой на конце
    std::wstring car;                // машина игрока, например s15; пусто — любая
    std::wstring tip;                // подсказка из прошлого запуска
    float paint[3], second[3];       // цвета раскраски игрока (sRGB); paint[0] < 0 — оставить заводские
    float rims[3];
    bool livery, wing;
    unsigned seed;                   // каждый запуск заезд свой
};

bool RaceStart(HWND window, const RaceSetup& setup);      // false — нет файлов или видеокарта не поддерживает
void RaceFinish();                                        // игра готова: впереди появляются ворота финиша
bool RaceFrame(double seconds);                           // рисует кадр; false — заезд доехал и экран погас
void RaceStop();

// Для проверки без экрана: кадр в файл PNG.
bool RaceShot(const wchar_t* file);
