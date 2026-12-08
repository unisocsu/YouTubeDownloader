; סקריפט Inno Setup ליצירת קובץ התקנה (instalador) ל-YouTube Downloader
; כדי להשתמש: התקן את Inno Setup מ-https://jrsoftware.org/is.php,
; פתח את הקובץ הזה ב-Inno Setup Compiler ולחץ על Compile.

#define MyAppName "YouTube Downloader"
#define MyAppVersion "1.2"
#define MyAppPublisher "YouTube Downloader"
#define MyAppExeName "YouTubeDownloader.exe"

[Setup]
AppId={{A1B2C3D4-E5F6-7890-ABCD-1234567890AB}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
LicenseFile=LICENSE.txt
OutputDir=installer
OutputBaseFilename=YouTubeDownloader_Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "hebrew"; MessagesFile: "compiler:Languages\Hebrew.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; קובץ ההרצה הראשי
Source: "publish\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

; קובצי תצורה נלווים (אם יש)
; Source: "publish\*.dll"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{desktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
