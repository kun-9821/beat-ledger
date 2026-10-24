@echo off
rem Copy the client from dist\RefluxScoreManager (run build-dist.bat first) to the folder it is used from.
rem client.json and reflux-client.db there are left as they are (they aren't in dist).
rem Usage: install-client.bat [folder]   (default C:\RefluxScoreManager)
setlocal
cd /d "%~dp0"
set TARGET=%~1
if "%TARGET%"=="" set TARGET=C:\RefluxScoreManager
if not exist "dist\RefluxScoreManager\RefluxScoreManager.exe" (
  echo dist\RefluxScoreManager not found. Run build-dist.bat first.
  exit /b 1
)
tasklist /fi "imagename eq RefluxScoreManager.exe" | find /i "RefluxScoreManager.exe" >nul
if not errorlevel 1 (
  echo RefluxScoreManager.exe is running. Close it and try again.
  exit /b 1
)
if not exist "%TARGET%" mkdir "%TARGET%"
robocopy "dist\RefluxScoreManager" "%TARGET%" /e /njh /njs /ndl /nc /ns /np
if errorlevel 8 (
  echo Copy failed.
  exit /b 1
)
echo Installed to %TARGET%
exit /b 0
