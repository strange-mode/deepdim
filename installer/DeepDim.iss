; Inno Setup script for DeepDim. Build with .\build-installer.ps1 (passes AppVersion and PublishDir).

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif

#define AppName "DeepDim"
#define AppExe "DeepDim.exe"
#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"

[Setup]
; Never change AppId: it's how upgrades find the existing install.
AppId={{6B1E3C2A-8F4D-4E7B-9A51-D3C0E2F7A914}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=strange-mode
AppPublisherURL=https://github.com/strange-mode/deepdim
AppSupportURL=https://github.com/strange-mode/deepdim/issues
; Per-user install by default (no UAC prompt); the dialog lets you choose all users instead.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
SetupIconFile=..\assets\DeepDim.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
OutputDir=..\artifacts
OutputBaseFilename=DeepDim-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
; We stop DeepDim ourselves below; Restart Manager can't close a windowless tray app.
CloseApplications=no

[Tasks]
Name: startup; Description: "Start DeepDim when Windows starts"

[Files]
Source: "{#PublishDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"

[Registry]
; Same value the app's own "Start with Windows" menu item reads and writes, so they stay in sync.
Root: HKCU; Subkey: "{#RunKey}"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\{#AppExe}"""; Tasks: startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch DeepDim now"; Flags: nowait postinstall skipifsilent

[Code]
procedure StopDeepDim();
var
  ResultCode: Integer;
begin
  // Overlays vanish with the process; the backlight stays where it was.
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(300);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopDeepDim();
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // Upgrade with the box unticked: drop a startup entry left by an earlier install or the app menu.
  if (CurStep = ssPostInstall) and not WizardIsTaskSelected('startup') then
    RegDeleteValue(HKCU, '{#RunKey}', '{#AppName}');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    StopDeepDim();
    RegDeleteValue(HKCU, '{#RunKey}', '{#AppName}');
  end;
  // Settings in %APPDATA%\DeepDim are left alone so a reinstall keeps your level and shortcuts.
end;
