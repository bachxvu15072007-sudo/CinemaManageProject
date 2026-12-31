@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Rebuild-Database.ps1" %*
exit /b %ERRORLEVEL%
