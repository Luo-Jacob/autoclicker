@echo off
setlocal

call build.bat
if errorlevel 1 exit /b 1

echo [3/3] Publishing single-file portable AutoClicker.exe to dist\...
set "Platform="
if exist "dist" rmdir /s /q "dist"
dotnet publish ui\AutoClicker.vbproj -c Release -r win-x64 --self-contained false -o dist
if errorlevel 1 exit /b 1

echo [4/4] Copying AutoClicker.exe to Desktop...
powershell -NoProfile -Command "$d = [Environment]::GetFolderPath('Desktop'); Copy-Item -Force 'dist\AutoClicker.exe' (Join-Path $d 'AutoClicker.exe'); Write-Host ('[OK] Copied to ' + (Join-Path $d 'AutoClicker.exe'))"
if errorlevel 1 exit /b 1
