; MonoTranslator NSIS 安装程序
Unicode true
!include "MUI2.nsh"

!define APP_NAME "MonoTranslator"
!define APP_VERSION "0.4.21"
!define APP_PUBLISHER "单面性拾月 / Monotober"
!define APP_EXE "MonoTranslator.exe"
!define APP_UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MonoTranslator"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "..\release\MonoTranslator-Setup-${APP_VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\MonoTranslator"
InstallDirRegKey HKCU "Software\MonoTranslator" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 32
Icon "..\assets\icon.ico"
UninstallIcon "..\assets\icon.ico"

VIProductVersion "0.4.21.0"
VIAddVersionKey "ProductName" "MonoTranslator"
VIAddVersionKey "CompanyName" "Monotober"
VIAddVersionKey "FileDescription" "MonoTranslator 安装程序"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "LegalCopyright" "Copyright © 2026 单面性拾月 / Monotober"

!define MUI_ABORTWARNING
!define MUI_ICON "..\assets\icon.ico"
!define MUI_UNICON "..\assets\icon.ico"
!define MUI_WELCOMEPAGE_TITLE "安装 ${APP_NAME} ${APP_VERSION}"
!define MUI_WELCOMEPAGE_TEXT "MonoTranslator 是一款 Windows 快速翻译工具。\r\n\r\n作者：单面性拾月 / Monotober\r\n\r\n安装前会自动结束正在运行的 MonoTranslator 旧实例。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "启动 MonoTranslator"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Section "MonoTranslator" SecMain
  SetShellVarContext current
  nsExec::ExecToLog 'taskkill /F /IM MonoTranslator.exe'
  Pop $0

  SetOutPath "$INSTDIR"
  File "..\dist\MonoTranslator.exe"
  File "..\dist\icon.ico"
  File "..\dist\README.md"
  File "..\dist\Monotober-CodeSigning.cer"
  File "..\dist\Run-MonoTranslator.cmd"
  File "..\dist\Initialize-MonoTranslator.cmd"

  WriteUninstaller "$INSTDIR\uninstall.exe"

  CreateDirectory "$SMPROGRAMS\MonoTranslator"
  CreateShortCut "$SMPROGRAMS\MonoTranslator\MonoTranslator.lnk" "$INSTDIR\MonoTranslator.exe" "" "$INSTDIR\icon.ico"
  CreateShortCut "$SMPROGRAMS\MonoTranslator\卸载 MonoTranslator.lnk" "$INSTDIR\uninstall.exe"
  CreateShortCut "$DESKTOP\MonoTranslator.lnk" "$INSTDIR\MonoTranslator.exe" "" "$INSTDIR\icon.ico"

  WriteRegStr HKCU "Software\MonoTranslator" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${APP_UNINST_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKCU "${APP_UNINST_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${APP_UNINST_KEY}" "Publisher" "${APP_PUBLISHER}"
  WriteRegStr HKCU "${APP_UNINST_KEY}" "DisplayIcon" "$INSTDIR\icon.ico"
  WriteRegStr HKCU "${APP_UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${APP_UNINST_KEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKCU "${APP_UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
  WriteRegDWORD HKCU "${APP_UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${APP_UNINST_KEY}" "NoRepair" 1
  WriteRegDWORD HKCU "${APP_UNINST_KEY}" "EstimatedSize" 1200

  ; 初始化本机信任：把随包证书加入当前用户的根/受信任发布者，并解除 exe 的 MOTW
  nsExec::ExecToLog 'certutil -user -addstore Root "$INSTDIR\Monotober-CodeSigning.cer"'
  Pop $0
  nsExec::ExecToLog 'certutil -user -addstore TrustedPublisher "$INSTDIR\Monotober-CodeSigning.cer"'
  Pop $0
  Pop $0
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  nsExec::ExecToLog 'taskkill /F /IM MonoTranslator.exe'
  Pop $0

  Delete "$DESKTOP\MonoTranslator.lnk"
  Delete "$SMPROGRAMS\MonoTranslator\MonoTranslator.lnk"
  Delete "$SMPROGRAMS\MonoTranslator\卸载 MonoTranslator.lnk"
  RMDir "$SMPROGRAMS\MonoTranslator"

  Delete "$INSTDIR\MonoTranslator.exe"
  Delete "$INSTDIR\icon.ico"
  Delete "$INSTDIR\README.md"
  Delete "$INSTDIR\Monotober-CodeSigning.cer"
  Delete "$INSTDIR\Run-MonoTranslator.cmd"
  Delete "$INSTDIR\Initialize-MonoTranslator.cmd"
  Delete "$INSTDIR\uninstall.exe"
  RMDir "$INSTDIR"

  DeleteRegKey HKCU "${APP_UNINST_KEY}"
  DeleteRegKey HKCU "Software\MonoTranslator"

  IfSilent KeepData
  MessageBox MB_YESNO|MB_ICONQUESTION "是否同时删除用户数据（翻译历史、设置与 API Key）？\r\n\r\n选择“否”会保留：$PROFILE\.monoTranslator" IDNO KeepData
  RMDir /r "$PROFILE\.monoTranslator"
  KeepData:
SectionEnd
