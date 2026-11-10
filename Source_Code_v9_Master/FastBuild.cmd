@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0FastBuild.ps1" %*
exit /b %ERRORLEVEL%
