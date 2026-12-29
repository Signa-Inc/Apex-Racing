// Гонка на экране загрузки: рисуется на ходу из моделей самой игры, поэтому не зависит от того, сколько грузится.
#pragma once
#include <Windows.h>
#include <string>

struct RaceSetup
{
    std::wstring folder;             // <игра>_Data\StreamingAssets\Loading\, с косой чертой на конце
    std::wstring car;                // левая машина для проверки кадрами, например s15; пусто — случайная
    std::wstring tip;                // подсказка из прошлого запуска
    unsigned seed;                   // каждый запуск заезд свой
};

bool RaceStart(HWND window, const RaceSetup& setup);      // false — нет файлов или видеокарта не поддерживает
void RaceFinish();                                        // игра готова: впереди появляются ворота финиша
bool RaceFrame(double seconds);                           // рисует кадр; false — заезд доехал и экран погас
void RaceStop();
unsigned long RaceError();                                 // где оборвалось: строка Race.cpp или код Windows; 0 — не обрывалось

// Для проверки без экрана: кадр в файл PNG.
bool RaceShot(const wchar_t* file);
