; Photo Watermark Pro — Inno Setup Script (Windows ISCC.exe)
; By NitaiStudio | Made in India | https://www.nitaistudio.org

#define MyAppName "Photo Watermark Pro"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Nitai Studio"
#define MyAppURL "https://www.nitaistudio.org"
#define MyAppExeName "PhotoWatermarkPro.exe"

[Setup]
AppId={{8F6F2A7C-9D5E-4C11-94F4-6C51F6F97201}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL=mailto:support@nitaistudio.org
DefaultDirName={localappdata}\Programs\NitaiStudio\PhotoWatermarkPro
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
LicenseFile=..\Documentation\LICENSES_AND_NOTICES.md
OutputDir=Output
OutputBaseFilename=PhotoWatermarkPro-InnoSetup-{#MyAppVersion}-x64
SetupIconFile=..\src\PhotoWatermarkPro\Assets\PhotoWatermarkPro.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
VersionInfoVersion=1.0.0.0
VersionInfoCompany=Nitai Studio
VersionInfoProductName=Photo Watermark Pro
VersionInfoCopyright=Copyright (C) 2026 NitaiStudio. Made in India.

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\Documentation\*"; DestDir: "{app}\Documentation"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Classes\.pwpproj"; ValueType: string; ValueData: "NitaiStudio.PhotoWatermarkPro.Project"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\NitaiStudio.PhotoWatermarkPro.Project"; ValueType: string; ValueData: "Photo Watermark Pro Project"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\NitaiStudio.PhotoWatermarkPro.Project\DefaultIcon"; ValueType: string; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCU; Subkey: "Software\Classes\NitaiStudio.PhotoWatermarkPro.Project\shell\open\command"; ValueType: string; ValueData: """{app}\{#MyAppExeName}"" ""%1"""

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
