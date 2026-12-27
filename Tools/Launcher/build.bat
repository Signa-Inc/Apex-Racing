@echo off
rem Builds Launcher.exe. BuildTool copies the icon, manifest and version into it after the game build.
cd /d "%~dp0"
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq delims=" %%i in (`"%VSWHERE%" -latest -products * -property installationPath`) do set "VS=%%i"
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
cl /nologo /utf-8 /std:c++17 /O2 /MT /W3 /EHsc /DUNICODE /D_UNICODE Launcher.cpp /Fe:Launcher.exe /link /SUBSYSTEM:WINDOWS /DELAYLOAD:mfplat.dll /DELAYLOAD:mfreadwrite.dll || exit /b 1
del Launcher.obj Launcher.exp Launcher.lib 2>nul
