; Bullet Hero - Windows installer (Inno Setup 7).
;
; Not meant to be compiled by hand: build-installer.ps1 finds (or asks for) the Unity build folder,
; reads the version from its name and passes everything below as /D defines. Compiling from the IDE
; works too, as long as SourceDir and AppVersion are defined on the command line or at the top here.
;
; Only a WIN_FREE build belongs in here. A Steam or VK Play build is installed by its own store
; and would try to talk to a client the player may not have.

#ifndef SourceDir
  #error SourceDir is not defined. Run build-installer.ps1, or pass /DSourceDir="<unity build folder>".
#endif
#ifndef AppVersion
  #error AppVersion is not defined. Run build-installer.ps1, or pass /DAppVersion=0.16.2.
#endif
#ifndef OutputDir
  #define OutputDir SourcePath + "..\..\Build\Installer"
#endif
#ifndef OutputName
  #define OutputName "BulletHero-Setup-" + AppVersion
#endif

#define AppName "Bullet Hero"
#define AppExe "Bullet Hero.exe"
#define AppPublisher "vertoker"

[Setup]
; AppId identifies the installation across versions - an upgrade finds the previous one by it.
; NEVER change it, or every new version installs next to the old one instead of over it.
AppId={{B1A02266-25A9-484E-B8CF-627D6CE1E010}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
; Per-user by default (no UAC, installs into %LocalAppData%\Programs); the dialog lets the player
; switch to an all-users install into Program Files.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Restart Manager closes a console program with Ctrl+C to its whole console, which takes down the
; MCP client (a terminal) sharing it. The [Code] section kills the server alone instead.
CloseApplicationsFilterExcludes=BH.MCP.exe
WizardStyle=modern dynamic
Compression=lzma2/max
SolidCompression=yes
OutputDir={#OutputDir}
OutputBaseFilename={#OutputName}
#ifdef SetupIcon
SetupIconFile={#SetupIcon}
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
; Checked by default: an unchecked task is skipped by every player who clicks Next through the wizard
; and by every /SILENT install, which never shows this page - the shortcut then never appears.
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
; An upgrade must not leave the previous build's data behind - a stale bundle in StreamingAssets or
; a leftover plugin DLL is loaded as if it belonged to the new build. Saves and levels live in
; persistentDataPath (AppData\LocalLow), never in here, so wiping the data folder loses nothing.
Type: filesandordirs; Name: "{app}\Bullet Hero_Data"

[Files]
; unins000.exe and unins000.json are the free build's own uninstaller (BH.UNINS), for a player who
; unpacked a zip. Installed, Setup's own uninstaller removes the game and its Apps entry, and it is ALSO
; named unins000.exe: let in, ours would overwrite it or be overwritten by it.
Source: "{#SourceDir}\*"; DestDir: "{app}"; \
  Excludes: "*.zip,*.pdb,*_BurstDebugInformation_DoNotShip\,*_BackUpThisFolder_ButDontShipItWithYourGame\,\unins000.exe,\unins000.json"; \
  Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
// An MCP client keeps the bundled server running, and a running image cannot be overwritten or
// deleted: upgrade and uninstall both kill the copy in {app} first, and only that copy.
const
  ServerExe = 'BH.MCP.exe';

procedure StopServer();
var
  Path, Script: String;
  ResultCode: Integer;
begin
  Path := ExpandConstant('{app}\') + ServerExe;
  if not FileExists(Path) then Exit;

  StringChangeEx(Path, '''', '''''', True);
  Script := 'Get-Process -Name BH.MCP -ErrorAction SilentlyContinue | ' +
    'Where-Object { $_.Path -eq ''' + Path + ''' } | ' +
    'ForEach-Object { $_.Kill(); [void]$_.WaitForExit(5000) }';
  // {sysnative}: Setup is 32-bit, and a 32-bit PowerShell reads a 64-bit process's path as empty.
  Exec(ExpandConstant('{sysnative}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + Script + '"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Log('Stopped the MCP server running from {app}, PowerShell exit code ' + IntToStr(ResultCode));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopServer();
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then StopServer();
end;
