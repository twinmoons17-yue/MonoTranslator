@echo off
rem Unblock MonoTranslator.exe (remove Mark-of-the-Web) and start it.
powershell -NoProfile -ExecutionPolicy Bypass -Command "try { Unblock-File -LiteralPath '%~dp0MonoTranslator.exe' -ErrorAction SilentlyContinue } catch { }"
start "" "%~dp0MonoTranslator.exe" %*
