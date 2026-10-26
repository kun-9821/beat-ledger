@echo off
rem Copy the client from dist\<mode>\RefluxScoreManager (run build-dist-<mode>.bat first) to the folder it is used from.
rem client.json and reflux-client.db there are left as they are (they aren't in dist).
rem Usage: install-client.bat [folder] [self-contained|framework-dependent]
rem   folder: default C:\RefluxScoreManager. mode: default self-contained (framework-dependent when only that one is built)
setlocal
cd /d "%~dp0"
set TARGET=%~1
if "%TARGET%"=="" set TARGET=C:\RefluxScoreManager
set MODE=%~2
if "%MODE%"=="" (
  set MODE=self-contained
  if not exist "dist\self-contained\RefluxScoreManager\RefluxScoreManager.exe" set MODE=framework-dependent
)
set SRC=dist\%MODE%\RefluxScoreManager
if not exist "%SRC%\RefluxScoreManager.exe" (
  echo %SRC% not found. Run build-dist-%MODE%.bat first.
  exit /b 1
)
tasklist /fi "imagename eq RefluxScoreManager.exe" | find /i "RefluxScoreManager.exe" >nul
if not errorlevel 1 (
  echo RefluxScoreManager.exe is running. Close it and try again.
  exit /b 1
)
if not exist "%TARGET%" mkdir "%TARGET%"
robocopy "%SRC%" "%TARGET%" /e /njh /njs /ndl /nc /ns /np
if errorlevel 8 (
  echo Copy failed.
  exit /b 1
)
echo Installed %MODE% build to %TARGET%
exit /b 0
