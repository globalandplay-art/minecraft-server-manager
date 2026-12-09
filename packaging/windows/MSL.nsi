Unicode true
!include "MUI2.nsh"
!include "x64.nsh"

Name "MSL"
OutFile "${SETUP_FILE}"
InstallDir "$LOCALAPPDATA\Programs\MSL"
RequestExecutionLevel user
SetCompressor /SOLID lzma

!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MSL"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "此安装包需要 64 位 Windows。"
    Abort
  ${EndIf}
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\MSL"
FunctionEnd

Section "MSL"
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File /oname=MSL.jar "${APP_JAR}"
  File "${__FILEDIR__}/msl.cmd"
  SetOutPath "$INSTDIR\runtime"
  File /r "${RUNTIME_DIR}/*"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\MSL"
  CreateShortcut "$SMPROGRAMS\MSL\MSL.lnk" "$INSTDIR\runtime\bin\javaw.exe" '-jar "$INSTDIR\MSL.jar"'
  CreateShortcut "$SMPROGRAMS\MSL\卸载 MSL.lnk" "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "MSL"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "0.1.0-dev"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  Delete "$SMPROGRAMS\MSL\MSL.lnk"
  Delete "$SMPROGRAMS\MSL\卸载 MSL.lnk"
  RMDir "$SMPROGRAMS\MSL"
  Delete "$INSTDIR\MSL.jar"
  Delete "$INSTDIR\msl.cmd"
  RMDir /r "$INSTDIR\runtime"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
SectionEnd
