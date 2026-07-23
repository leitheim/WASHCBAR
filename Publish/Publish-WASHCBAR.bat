@echo off
setlocal

powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Publish-WASHCBAR.ps1"
set "publish_exit_code=%ERRORLEVEL%"

endlocal & exit /b %publish_exit_code%
