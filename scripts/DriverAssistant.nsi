Unicode True
RequestExecutionLevel user
!include "MUI2.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"
Name "驱动助手"
OutFile "..\dist\DriverAssistant-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\DriverAssistant"
SetCompressor zlib
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!define MUI_DIRECTORYPAGE_TEXT_TOP "请选择当前用户可写的独立文件夹。可直接输入路径，或点击“浏览”更改安装位置。"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK "需要 Windows x64 系统。"
    Abort
  ${EndIf}
FunctionEnd
Section
  SetOutPath "$INSTDIR"
  File /r "..\.tooling\publish\*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/TESTONLY" $1
  IfErrors register
  Goto done
  register:
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DriverAssistant" "InstallLocation" "$INSTDIR"
  CreateShortcut "$SMPROGRAMS\驱动助手.lnk" "$INSTDIR\DriverAssistant.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DriverAssistant" "DisplayName" "驱动助手"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DriverAssistant" "DisplayVersion" "0.1.0"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DriverAssistant" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  done:
SectionEnd
Section "Uninstall"
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "DriverAssistant"
  StrCmp $0 '"$INSTDIR\DriverAssistant.exe" --tray' 0 +2
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "DriverAssistant"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DriverAssistant"
  Delete "$SMPROGRAMS\驱动助手.lnk"
  !include "..\.tooling\remove-files.nsh"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
