@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Publish-Release.ps1" %*
exit /b %ERRORLEVEL%
