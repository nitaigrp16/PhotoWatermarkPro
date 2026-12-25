; Photo Watermark Pro — NSIS Standalone Windows x64 Installer Script
; By NitaiStudio | Made in India | https://www.nitaistudio.org
; Compiles natively on both Linux (makensis) and Windows (NSIS 3.x)

!include "MUI2.nsh"

!define APP_NAME "Photo Watermark Pro"
!define APP_VERSION "1.0.0"
!define APP_PUBLISHER "Nitai Studio"
!define APP_WEBSITE "https://www.nitaistudio.org"
!define APP_SUPPORT "mailto:support@nitaistudio.org"
!define APP_EXE "PhotoWatermarkPro.exe"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\NitaiStudio.PhotoWatermarkPro"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "Output\PhotoWatermarkPro-Setup-${APP_VERSION}-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\NitaiStudio\PhotoWatermarkPro"
InstallDirRegKey HKCU "${UNINSTALL_KEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
Unicode true

VIProductVersion "1.0.0.0"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "CompanyName" "${APP_PUBLISHER}"
VIAddVersionKey "FileDescription" "${APP_NAME} Setup — Protect. Brand. Publish. (By NitaiStudio | Made in India)"
VIAddVersionKey "FileVersion" "1.0.0.0"
VIAddVersionKey "ProductVersion" "1.0.0.0"
VIAddVersionKey "LegalCopyright" "Copyright (C) 2026 NitaiStudio. Made in India."

!define MUI_ICON "..\src\PhotoWatermarkPro\Assets\PhotoWatermarkPro.ico"
!define MUI_UNICON "..\src\PhotoWatermarkPro\Assets\PhotoWatermarkPro.ico"
!define MUI_ABORTWARNING

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "..\Documentation\LICENSES_AND_NOTICES.md"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

Section "Photo Watermark Pro (x64)" SecMain
  SetOutPath "$INSTDIR"

  ; Package the published Release x64 files (excluding large native debug PDB symbols)
  File /r /x *.pdb "..\publish\win-x64\*.*"

  ; Documentation & Notices
  CreateDirectory "$INSTDIR\Documentation"
  File /oname=Documentation\README.md "..\README.md"
  File /oname=Documentation\USER_GUIDE.md "..\Documentation\USER_GUIDE.md"
  File /oname=Documentation\PRIVACY_POLICY.md "..\Documentation\PRIVACY_POLICY.md"
  File /oname=Documentation\LICENSES_AND_NOTICES.md "..\Documentation\LICENSES_AND_NOTICES.md"

  ; Start Menu & Desktop Shortcuts
  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\Uninstall ${APP_NAME}.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortCut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0

  ; Project file association (.pwpproj)
  WriteRegStr HKCU "Software\Classes\.pwpproj" "" "NitaiStudio.PhotoWatermarkPro.Project"
  WriteRegStr HKCU "Software\Classes\NitaiStudio.PhotoWatermarkPro.Project" "" "Photo Watermark Pro Project"
  WriteRegStr HKCU "Software\Classes\NitaiStudio.PhotoWatermarkPro.Project\DefaultIcon" "" "$INSTDIR\${APP_EXE},0"
  WriteRegStr HKCU "Software\Classes\NitaiStudio.PhotoWatermarkPro.Project\shell\open\command" "" '"$INSTDIR\${APP_EXE}" "%1"'

  ; Uninstaller & Windows Add/Remove Programs metadata
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "${APP_PUBLISHER}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "URLInfoAbout" "${APP_WEBSITE}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "HelpLink" "${APP_SUPPORT}"
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  Delete "$DESKTOP\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\Uninstall ${APP_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_NAME}"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  DeleteRegKey HKCU "Software\Classes\.pwpproj"
  DeleteRegKey HKCU "Software\Classes\NitaiStudio.PhotoWatermarkPro.Project"
SectionEnd
