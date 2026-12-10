; Observer Widgets Preview — per-user Windows installer.
; Unsigned preview installers may still trigger Microsoft SmartScreen.
#ifndef MyAppVersion
  #define MyAppVersion "2.7.0-preview.2"
#endif

#define AppName "Observer Widgets Preview"
#define AppExe "Observer.ControlCenter.exe"

[Setup]
AppId={{6B4E6538-886D-4D36-BD7A-2E8F5470B0B1}
AppName={#AppName}
AppVerName={#AppName} {#MyAppVersion}
AppVersion={#MyAppVersion}
AppPublisher=KingProjects12
AppPublisherURL=https://github.com/KingProjects12/Observer-Control-Center
AppSupportURL=https://github.com/KingProjects12/Observer-Control-Center/issues
AppUpdatesURL=https://github.com/KingProjects12/Observer-Control-Center/releases
DefaultDirName={localappdata}\Programs\Observer Widgets Preview
DefaultGroupName=Observer Widgets Preview
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=Observer-Control-Center-Setup-{#MyAppVersion}-win-x64
SetupIconFile=..\Assets\ObserverApp.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern dark
WizardSizePercent=115
WizardImageFile=..\Assets\ObserverSetupBanner.png
WizardSmallImageFile=..\Assets\ObserverBrand.png
WizardImageBackColor=#080A0D
WizardSmallImageBackColor=#10151A
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UsePreviousAppDir=no
CloseApplications=no
RestartApplications=no
SetupLogging=yes
DisableWelcomePage=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
english.ObserverWelcome=Welcome to Observer Widgets Preview — network analytics and read-only collection.
russian.ObserverWelcome=Добро пожаловать в Observer Widgets Preview — сетевая аналитика и сбор только для чтения.

[Registry]
Root: HKCU; Subkey: "Software\KingProjects12\ObserverControlCenter.WidgetsPreview"; ValueType: string; ValueName: "Language"; ValueData: "{language}"; Flags: uninsdeletevalue

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Observer Widgets Preview"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{autodesktop}\Observer Widgets Preview"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,Observer Widgets Preview}"; Flags: nowait postinstall skipifsilent

[Code]
procedure InitializeWizard;
begin
  WizardForm.WelcomeLabel2.Caption := CustomMessage('ObserverWelcome');
end;
