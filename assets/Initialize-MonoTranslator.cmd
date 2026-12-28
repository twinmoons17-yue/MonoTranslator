@echo off
rem Trust the bundled Monotober code-signing certificate for the current user
rem and unblock the bundled files (remove Mark-of-the-Web).
setlocal
if not exist "%~dp0Monotober-CodeSigning.cer" goto :unblock
certutil -user -addstore Root "%~dp0Monotober-CodeSigning.cer" >nul
certutil -user -addstore TrustedPublisher "%~dp0Monotober-CodeSigning.cer" >nul
:unblock
powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-ChildItem -LiteralPath '%~dp0' -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue"
echo Monotober certificate trusted for the current user. You can now run MonoTranslator.exe.
endlocal
