[Setup]
AppId={{465252CA-2118-4382-926A-E1F9A175D477}
AppName=Ego Desktop
AppVersion=0.2.0
AppPublisher=Ego Desktop
DefaultDirName={localappdata}\Programs\Ego Desktop
DefaultGroupName=Ego Desktop
PrivilegesRequired=lowest
Uninstallable=not IsPackageTest
CreateUninstallRegKey=not IsPackageTest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=yes
DisableReadyPage=yes
SetupIconFile=..\assets\EgoDesktop.ico
UninstallDisplayIcon={app}\EgoDesktop.exe
OutputDir=..\artifacts
OutputBaseFilename=EgoDesktop-0.2.0-win-x64
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#Stage}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\SECURITY.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Ego Desktop"; Check: not IsPackageTest; Filename: "{app}\EgoDesktop.exe"
Name: "{userdesktop}\Ego Desktop"; Filename: "{app}\EgoDesktop.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\EgoDesktop.exe"; Description: "{cm:LaunchProgram,Ego Desktop}"; Flags: nowait postinstall skipifsilent


[Code]
function IsPackageTest: Boolean;
begin
  Result := ExpandConstant('{param:PackageTest|0}') = '1';
end;
