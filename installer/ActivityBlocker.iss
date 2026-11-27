; TimeFence Windows Setup Script (Inno Setup 6)
; Build via: powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#ifndef MyRuntime
  #define MyRuntime "win-x64"
#endif

#ifndef StagingDir
  #define StagingDir "staging\win-x64"
#endif

#define MyAppName "TimeFence"
#define MyAppPublisher "TimeFence"
#define MyAppExeName "ActivityBlocker.WinUI.exe"
#define MyWatchdogExeName "ActivityBlocker.Watchdog.exe"

[Setup]
AppId={{B4F8D291-6C5B-4B9E-8F7E-2A8D1C6B9101}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=TimeFence-Setup-{#MyAppVersion}-{#MyRuntime}
SetupIconFile=..\logo\logo_icon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
AppMutex=Local\ActivityBlocker_WinUI_SingleInstance
MinVersion=10.0.17763

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "portuguese"; MessagesFile: "compiler:Languages\Portuguese.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "autostart"; Description: "Start TimeFence automatically when Windows starts"; GroupDescription: "Startup options:"; Flags: unchecked

[Files]
Source: "{#StagingDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\logo\logo_icon.ico"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\logo\logo_icon.ico"; Tasks: desktopicon
Name: "{autoprograms}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ActivityBlocker"; ValueData: """{app}\{#MyAppExeName}"" --start-in-tray"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
procedure StopRunningActivityBlockerProcesses();
var
  ResultCode: Integer;
begin
  // Terminate Watchdog BEFORE main app so anti-bypass does not relaunch during setup/uninstall
  Exec('taskkill.exe', '/F /IM {#MyWatchdogExeName} /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /IM {#MyAppExeName} /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(400);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningActivityBlockerProcesses();
  Result := '';
end;

function InitializeUninstall(): Boolean;
var
  AppExePath: String;
  ResultCode: Integer;
begin
  AppExePath := ExpandConstant('{app}\{#MyAppExeName}');
  if FileExists(AppExePath) then
  begin
    if not Exec(AppExePath, '--uninstall-auth', '', SW_SHOWNORMAL, ewWaitUntilTerminated, ResultCode) then
    begin
      Result := False;
      Exit;
    end;
    if ResultCode <> 0 then
    begin
      Result := False;
      Exit;
    end;
  end;

  StopRunningActivityBlockerProcesses();
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  UserDataDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    // Remove startup entry if user turned it on from inside Settings
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'ActivityBlocker');
  end
  else if CurUninstallStep = usPostUninstall then
  begin
    UserDataDir := ExpandConstant('{localappdata}\ActivityBlocker');
    if DirExists(UserDataDir) then
    begin
      if MsgBox('Do you also want to remove your saved TimeFence settings, timers, and schedules?',
                mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      begin
        DelTree(UserDataDir, True, True, True);
      end;
    end;
  end;
end;
