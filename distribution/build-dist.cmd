@echo off
rem Build the distribution set of Beat Ledger into dist\<mode>\BeatLedger and a zip of it.
rem Called by build-dist-self-contained.bat / build-dist-framework-dependent.bat in the repository root.
rem   self-contained       : includes the .NET runtime (about 50 MB, nothing to install)
rem   framework-dependent  : needs the .NET 9 Desktop Runtime (about 13 MB)
rem dist\ is ignored by git.
rem Usage: distribution\build-dist.cmd self-contained|framework-dependent
setlocal
rem Keep this file ASCII only: cmd reads it in the console code page, which may not be cp932
set MODE=%~1
if /i not "%MODE%"=="self-contained" if /i not "%MODE%"=="framework-dependent" (
  echo Usage: %~nx0 self-contained^|framework-dependent
  exit /b 1
)
cd /d "%~dp0.."
set DIST=%CD%\dist\%MODE%

for /f "usebackq delims=" %%v in (`powershell -NoProfile -Command "([xml](Get-Content 'BeatLedger\BeatLedger.csproj')).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1"`) do set CLIENT_VER=%%v
for /f "usebackq delims=" %%d in (`powershell -NoProfile -Command "Get-Date -Format yyyyMMdd"`) do set BUILD_DATE=%%d
set CLIENT_NAME=BeatLedger-%CLIENT_VER%+%BUILD_DATE%
if /i "%MODE%"=="framework-dependent" set CLIENT_NAME=%CLIENT_NAME%-needs-dotnet9
echo Client %CLIENT_NAME%

if exist "%DIST%\BeatLedger" rmdir /s /q "%DIST%\BeatLedger"
if not exist "%DIST%" mkdir "%DIST%"

echo.
echo === Client (BeatLedger) ===
if /i "%MODE%"=="self-contained" (
  dotnet publish BeatLedger\BeatLedger.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "%DIST%\BeatLedger" -nologo -v q
) else (
  dotnet publish BeatLedger\BeatLedger.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "%DIST%\BeatLedger" -nologo -v q
)
if errorlevel 1 goto :failed
del /q "%DIST%\BeatLedger\*.pdb" 2>nul
copy /y "LICENSE" "%DIST%\BeatLedger\" >nul
copy /y "distribution\BeatLedger\*.txt" "%DIST%\BeatLedger\" >nul
if /i "%MODE%"=="framework-dependent" copy /y "distribution\framework-dependent\*.txt" "%DIST%\BeatLedger\" >nul

echo.
echo === Zip ===
del /q "%DIST%\BeatLedger-*.zip" 2>nul
powershell -NoProfile -Command "Compress-Archive -Path '%DIST%\BeatLedger' -DestinationPath '%DIST%\%CLIENT_NAME%.zip' -Force"
if errorlevel 1 goto :failed

echo.
echo Done: %DIST%
dir /b "%DIST%"
exit /b 0

:failed
echo.
echo Build failed.
exit /b 1
