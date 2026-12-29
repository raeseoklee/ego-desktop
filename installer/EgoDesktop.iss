[Setup]
AppId={{465252CA-2118-4382-926A-E1F9A175D477}
AppName=Ego Desktop
AppVersion={#ReleaseVersion}
VersionInfoVersion={#ReleaseVersion}.0
VersionInfoProductName=Ego Desktop
VersionInfoProductTextVersion={#ReleaseVersion}
AppPublisher=Ego Desktop
DefaultDirName={localappdata}\Programs\Ego Desktop
DefaultGroupName=Ego Desktop
PrivilegesRequired=lowest
Uninstallable=not IsPackageTest
CreateUninstallRegKey=not IsPackageTest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern dark polar hidebevels
WizardBackImageFile=art\background.png
WizardImageFile=art\welcome.png
WizardSmallImageFile=art\icon.png
WizardResizable=yes
WizardSizePercent=125
LanguageDetectionMethod=none
UsePreviousLanguage=no
ShowLanguageDialog=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=yes
DisableReadyPage=yes
SetupIconFile=..\assets\EgoDesktop.ico
UninstallDisplayIcon={app}\EgoDesktop.exe
OutputDir=..\artifacts
OutputBaseFilename=EgoDesktop-{#ReleaseVersion}-win-x64
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"

[LangOptions]
en.DialogFontName=Segoe UI
ko.DialogFontName=맑은 고딕
en.DialogFontSize=10
ko.DialogFontSize=10
en.WelcomeFontSize=18
ko.WelcomeFontSize=18

[Messages]
en.SetupWindowTitle=Ego Desktop Setup
ko.SetupWindowTitle=Ego Desktop 설치
en.WelcomeLabel1=Install Ego Desktop
ko.WelcomeLabel1=Ego Desktop 설치
en.WelcomeLabel2=Keep working on your PC while your agent%nuses apps on a separate desktop.%n%nSetup installs Ego Desktop, the MCP server%nand .NET runtime for your Windows account.
ko.WelcomeLabel2=내 PC에서 작업을 계속하는 동안 에이전트는%n별도 화면에서 앱을 조작합니다.%n%n현재 Windows 계정에 Ego Desktop과 MCP 서버,%n.NET 런타임을 함께 설치합니다.
en.ClickNext=After installation, open the app to enable child sessions.
ko.ClickNext=설치 후 앱에서 자식 세션 기능을 켤 수 있습니다.
en.WizardSelectTasks=Shortcuts
ko.WizardSelectTasks=바로 가기
en.SelectTasksDesc=Choose where to launch Ego Desktop.
ko.SelectTasksDesc=Ego Desktop을 실행할 위치를 선택하세요.
en.SelectTasksLabel2=You can always open Ego Desktop from the Start menu.
ko.SelectTasksLabel2=시작 메뉴에는 Ego Desktop이 자동으로 추가됩니다.
en.WizardInstalling=Installing Ego Desktop
ko.WizardInstalling=Ego Desktop 설치 중
en.InstallingLabel=Setting up the app, MCP server and .NET runtime.
ko.InstallingLabel=앱과 MCP 서버, .NET 런타임을 설치하고 있습니다.
en.FinishedHeadingLabel=Ego Desktop is ready
ko.FinishedHeadingLabel=설치 완료
en.FinishedLabel=Open Ego Desktop to set the screen resolution and connect your agent.%n%nBoth desktops share your Windows account. Only connect agents you trust.
ko.FinishedLabel=Ego Desktop에서 화면 해상도를 설정하고%n에이전트를 연결하세요.%n%n두 화면은 같은 Windows 계정을 사용합니다.%n신뢰하는 에이전트만 연결하세요.
en.FinishedLabelNoIcons=Open Ego Desktop to set the screen resolution and connect your agent.%n%nBoth desktops share your Windows account. Only connect agents you trust.
ko.FinishedLabelNoIcons=Ego Desktop에서 화면 해상도를 설정하고%n에이전트를 연결하세요.%n%n두 화면은 같은 Windows 계정을 사용합니다.%n신뢰하는 에이전트만 연결하세요.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#Stage}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\SECURITY.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\CODE_SIGNING*.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\PRIVACY*.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Ego Desktop"; Check: not IsPackageTest; Filename: "{app}\EgoDesktop.exe"
Name: "{userdesktop}\Ego Desktop"; Filename: "{app}\EgoDesktop.exe"; Tasks: desktopicon; Check: not IsPackageTest

[Run]
Filename: "{app}\EgoDesktop.exe"; Description: "{cm:LaunchProgram,Ego Desktop}"; Flags: nowait postinstall skipifsilent; Check: not IsPackageTest


[Code]
procedure InitializeWizard;
begin
  WizardForm.WelcomeLabel1.Top := ScaleY(52);
  WizardForm.WelcomeLabel2.Top := ScaleY(108);
  WizardForm.FinishedHeadingLabel.Top := ScaleY(52);
  WizardForm.FinishedLabel.Top := ScaleY(108);
end;

function IsPackageTest: Boolean;
begin
  Result := ExpandConstant('{param:PackageTest|0}') = '1';
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectTasks then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Preference: String;
begin
  if CurStep = ssPostInstall then begin
    Preference := ExpandConstant('{app}\language.txt');
    if not FileExists(Preference) then
      SaveStringToFile(Preference, ActiveLanguage, False);
  end;
end;
