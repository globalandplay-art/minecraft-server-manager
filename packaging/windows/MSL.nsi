Unicode true
!include "MUI2.nsh"
!include "x64.nsh"

Name "MSL"
OutFile "${SETUP_FILE}"
InstallDir "$LOCALAPPDATA\Programs\MSL"
RequestExecutionLevel user
SetCompressor /SOLID lzma

!ifndef APP_JAR
  !error "APP_JAR must be defined (path to MSL.jar)"
!endif
!ifndef RUNTIME_DIR
  !error "RUNTIME_DIR must be defined (path to Windows JRE directory)"
!endif
!ifndef DESKTOP_DIR
  !error "DESKTOP_DIR must be defined (path to published win-x64 desktop directory)"
!endif
!ifndef SETUP_FILE
  !error "SETUP_FILE must be defined (output setup executable path)"
!endif

!ifndef APP_VERSION
  !define APP_VERSION "0.1.0-dev"
!endif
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

  ; Clear legacy framework-dependent companions before writing current desktop payload so mode upgrades leave no orphans.
  Delete "$INSTDIR\MSL.Desktop.dll"
  Delete "$INSTDIR\MSL.Desktop.runtimeconfig.json"
  Delete "$INSTDIR\MSL.Desktop.deps.json"

  File /oname=MSL.jar "${APP_JAR}"
!ifdef DESKTOP_INSTALL_NSH
  !include "${DESKTOP_INSTALL_NSH}"
!else
  File /oname=MSL.Desktop.exe "${DESKTOP_DIR}/MSL.Desktop.exe"
!endif
  SetOutPath "$INSTDIR"
  File "${__FILEDIR__}/msl.cmd"
  ; Clean previous bundled runtime on upgrade so stale JRE files are never left behind.
  ; User server instances, worlds, backups, and credentials in %LOCALAPPDATA%\MSL-Data are NOT touched.
  RMDir /r "$INSTDIR\runtime"
  SetOutPath "$INSTDIR\runtime"
  File /r "${RUNTIME_DIR}/*"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\MSL"
  CreateShortcut "$SMPROGRAMS\MSL\MSL.lnk" "$INSTDIR\MSL.Desktop.exe" '--jar "$INSTDIR\MSL.jar" --java "$INSTDIR\runtime\bin\java.exe"' "$INSTDIR\MSL.Desktop.exe" 0
  CreateShortcut "$SMPROGRAMS\MSL\卸载 MSL.lnk" "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "MSL"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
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
!ifdef DESKTOP_UNINSTALL_NSH
  !include "${DESKTOP_UNINSTALL_NSH}"
!endif
  Delete "$INSTDIR\MSL.Desktop.exe"
  Delete "$INSTDIR\MSL.Desktop.dll"
  Delete "$INSTDIR\MSL.Desktop.runtimeconfig.json"
  Delete "$INSTDIR\MSL.Desktop.deps.json"
  Delete "$INSTDIR\MSL.jar"
  Delete "$INSTDIR\msl.cmd"
  RMDir /r "$INSTDIR\runtime"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
SectionEnd
