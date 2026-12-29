@echo off
rem Builds Launcher.exe with the icon, manifest and version already inside. BuildTool only copies it over the Unity stub.
rem Do not patch resources into the finished exe: Windows Defender treats that as a virus (PLAN.md).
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
for /f "tokens=2" %%v in ('findstr /c:"bundleVersion:" "..\..\ProjectSettings\ProjectSettings.asset"') do set "VER=%%v"
for /f "tokens=1,2 delims=." %%a in ("%VER%.0") do set "MAJOR=%%a" & set "MINOR=%%b"
> version.h echo #define VER %MAJOR%,%MINOR%,0,0
>> version.h echo #define VERSTR "%VER%"
rc /nologo /fo Launcher.res Launcher.rc || exit /b 1
del version.h
cl /nologo /utf-8 /std:c++17 /O2 /MT /W3 /EHsc /DUNICODE /D_UNICODE Launcher.cpp Race.cpp Launcher.res /Fe:Launcher.exe /link /SUBSYSTEM:WINDOWS /MANIFEST:NO || exit /b 1
del Race.obj Launcher.res 2>nul
del Launcher.obj Launcher.exp Launcher.lib 2>nul
