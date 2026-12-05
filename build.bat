@echo off
setlocal enabledelayedexpansion

echo [1/2] Building C Core DLL (autoclicker_core.dll)...
if not exist "core\out" mkdir "core\out"

set "VCVARS="
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do (
    set "VCVARS=%%i\VC\Auxiliary\Build\vcvars64.bat"
)

if not exist "%VCVARS%" (
    echo [ERROR] Visual Studio C++ Build Tools not found.
    exit /b 1
)

call "%VCVARS%" >nul
cl /nologo /O2 /W3 /utf-8 /DAC_CORE_EXPORTS /LD ^
    core\ac_input.c core\ac_hotkey.c core\ac_engine.c core\ac_script.c core\ac_exports.c ^
    /Fe:core\out\autoclicker_core.dll /Fo:core\out\ user32.lib gdi32.lib
if errorlevel 1 exit /b 1

echo [2/2] Building VB.NET WPF UI (AutoClicker.exe)...
set "Platform="
dotnet build ui\AutoClicker.vbproj -c Release
if errorlevel 1 exit /b 1

echo [OK] Build succeeded! Output: ui\bin\Release\net10.0-windows\
