@echo off
rem Builds Launcher.exe. BuildTool copies the icon, manifest and version into it after the game build.
cd /d "%~dp0"
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq delims=" %%i in (`"%VSWHERE%" -latest -products * -property installationPath`) do set "VS=%%i"
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
rem Race shaders are compiled to bytecode and linked into the exe.
del RaceShaders.h 2>nul
for %%E in (Vertex:vs DepthOnly:vs DepthCutVertex:vs DepthCutPixel:ps Pixel:ps FullVertex:vs SkyPixel:ps FinishPixel:ps) do (
    for /f "tokens=1,2 delims=:" %%a in ("%%E") do (
        fxc /nologo /O3 /T %%b_5_0 /E %%a /Vn %%aCode /Fh shader.tmp Race.hlsl >nul || exit /b 1
        type shader.tmp >> RaceShaders.h
    )
)
del shader.tmp
cl /nologo /utf-8 /std:c++17 /O2 /MT /W3 /EHsc /DUNICODE /D_UNICODE Launcher.cpp Race.cpp /Fe:Launcher.exe /link /SUBSYSTEM:WINDOWS || exit /b 1
del Race.obj 2>nul
del Launcher.obj Launcher.exp Launcher.lib 2>nul
