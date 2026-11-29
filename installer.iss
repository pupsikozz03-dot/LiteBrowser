[Setup]
AppId={{8E4A9B21-3C7D-4F12-9A5E-1D2B3C4E5F60}
AppName=LiteBrowser
AppVersion=1.10.1
AppPublisher=pupsikozz03-dot
AppPublisherURL=https://github.com/pupsikozz03-dot/LiteBrowser
DefaultDirName={localappdata}\Programs\LiteBrowser
DefaultGroupName=LiteBrowser
DisableProgramGroupPage=yes
OutputDir=.\installer
OutputBaseFilename=LiteBrowser-Setup-v1.10.1
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
CloseApplications=yes
SetupIconFile=.\app.ico
UninstallDisplayIcon={app}\LiteBrowser.exe

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: ".\single\LiteBrowser.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\LiteBrowser"; Filename: "{app}\LiteBrowser.exe"
Name: "{autodesktop}\LiteBrowser"; Filename: "{app}\LiteBrowser.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\LiteBrowser.exe"; Description: "Запустить LiteBrowser"; Flags: nowait postinstall

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\LiteBrowser"
