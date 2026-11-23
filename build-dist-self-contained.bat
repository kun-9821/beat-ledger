@echo off
rem Distribution set that includes the .NET runtime (about 50 MB, runs without installing anything). Output: dist\self-contained
call "%~dp0distribution\build-dist.cmd" self-contained
