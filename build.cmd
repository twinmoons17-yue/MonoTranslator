@echo off
REM MonoTranslator 构建入口（绕过 PowerShell 执行策略，Windows 双击/命令行均可）
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
