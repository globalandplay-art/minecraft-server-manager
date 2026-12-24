Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MSL"
Name "MSL"
OutFile "${SETUP_FILE}"
InstallDir "$LOCALAPPDATA\Programs\MSL"
RequestExecutionLevel user
SetCompressor zlib
CRCCheck force
ShowInstDetails nevershow
ShowUninstDetails nevershow
BrandingText "MSL  ·  ${APP_VERSION}"
!define MUI_ICON "${APP_ICON}"
!define MUI_UNICON "${APP_ICON}"
!define MUI_WELCOMEPAGE_TITLE "安装 MSL"
!define MUI_WELCOMEPAGE_TEXT "已包含 Java 21 和 .NET 8，可离线安装。$\r$\n$\r$\n升级前，请先完成任务、停服并安全退出 MSL。服务器数据将保留。"
!define MUI_DIRECTORYPAGE_TEXT_TOP "选择独立的程序目录。请勿选择存档、备份或数据目录。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\MSL.Desktop.exe"
!define MUI_FINISHPAGE_RUN_TEXT "启动 MSL"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Var Mode
Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "需要 Windows x64。" /SD IDOK
    Abort
  ${EndIf}
  SetShellVarContext current
  SetRegView 64
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/ISOLATED" $1
  ${IfNot} ${Errors}
    StrCpy $Mode "isolated"
  ${Else}
    ${If} $INSTDIR == "$LOCALAPPDATA\Programs\MSL"
      ReadRegStr $1 HKCU "${UNINSTALL_KEY}" "InstallLocation"
      ${If} $1 != ""
        StrCpy $INSTDIR $1
      ${EndIf}
    ${EndIf}
  ${EndIf}
FunctionEnd

!macro RunTransaction action
  SetOutPath "$PLUGINSDIR"
  File "/oname=Transaction.exe" "${HELPER}"
  ClearErrors
  ExecWait '"$PLUGINSDIR\Transaction.exe" ${action} "$INSTDIR" "$PLUGINSDIR\payload" "${MANIFEST_HASH}" $Mode' $0
  IfErrors failed
  StrCmp $0 0 success
  failed:
    StrCpy $2 "无法完成操作，请检查磁盘空间和程序占用。"
    ClearErrors
    FileOpen $1 "$PLUGINSDIR\error.txt" r
    IfErrors notify
    FileReadUTF16LE $1 $2
    FileClose $1
  notify:
    DetailPrint "$2"
    GetTempFileName $4 "$TEMP"
    FileOpen $5 "$4" w
    FileWriteUTF16LE /BOM $5 "MSL-Setup: $2"
    FileClose $5
    MessageBox MB_ICONSTOP "$2$\r$\n日志：$4" /SD IDOK
    SetErrorLevel 1
    Abort
  success:
!macroend

!macro AddLink link name id
  ${IfNot} ${FileExists} "${link}"
    ClearErrors
    CreateShortcut "${link}" "$INSTDIR\${name}"
    ${IfNot} ${Errors}
      WriteRegDWORD HKCU "${UNINSTALL_KEY}" "${id}" 1
    ${EndIf}
  ${EndIf}
!macroend
!macro RemoveLink link id
  ReadRegDWORD $3 HKCU "${UNINSTALL_KEY}" "${id}"
  ${If} $3 == 1
    Delete "${link}"
  ${EndIf}
!macroend

Section "MSL"
  InitPluginsDir
  SetOutPath "$PLUGINSDIR\payload"
  DetailPrint "正在解压离线组件"
  File /r "${PAYLOAD}"
  WriteUninstaller "$PLUGINSDIR\payload\Uninstall.exe"
  DetailPrint "正在校验文件并验证桌面端和本地后台"
  !insertmacro RunTransaction install
  ${If} $Mode != "isolated"
    SetOutPath "$INSTDIR"
    WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\MSL.Desktop.exe"
    WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
    WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
    CreateDirectory "$SMPROGRAMS\MSL"
    !insertmacro AddLink "$SMPROGRAMS\MSL\MSL.lnk" "MSL.Desktop.exe" "Menu"
    !insertmacro AddLink "$SMPROGRAMS\MSL\卸载 MSL.lnk" "Uninstall.exe" "Remove"
    !insertmacro AddLink "$DESKTOP\MSL.lnk" "MSL.Desktop.exe" "Desktop"
  ${EndIf}
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  SetRegView 64
  InitPluginsDir
  IfFileExists "$INSTDIR\MSL.receipt" 0 +2
    StrCpy $Mode "isolated"
  !insertmacro RunTransaction remove
  ${If} $Mode != "isolated"
    !insertmacro RemoveLink "$SMPROGRAMS\MSL\MSL.lnk" "Menu"
    !insertmacro RemoveLink "$SMPROGRAMS\MSL\卸载 MSL.lnk" "Remove"
    !insertmacro RemoveLink "$DESKTOP\MSL.lnk" "Desktop"
    RMDir "$SMPROGRAMS\MSL"
    DeleteRegKey HKCU "${UNINSTALL_KEY}"
  ${EndIf}
  RMDir "$INSTDIR"
SectionEnd
