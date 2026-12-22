@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET SDK 11 is required. Install it first, then run this file again.
  pause
  exit /b 1
)
dotnet publish "src\SpaceTree.Desktop\SpaceTree.Desktop.csproj" -c Release -r win-x64 --self-contained false -o "release\win-x64"
if errorlevel 1 (
  echo Build failed. See the messages above.
  pause
  exit /b 1
)
echo Build complete. Start release\win-x64\SpaceTree.exe
pause
