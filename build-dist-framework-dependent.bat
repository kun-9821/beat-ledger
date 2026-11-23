@echo off
rem Distribution set that needs the .NET 9 Desktop Runtime (about 13 MB). Output: dist\framework-dependent
call "%~dp0distribution\build-dist.cmd" framework-dependent
