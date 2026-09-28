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
Source: "{#SourceDir}\*"; DestDir: "{app}"; \
  Excludes: "*.zip,*.pdb,*_BurstDebugInformation_DoNotShip\,*_BackUpThisFolder_ButDontShipItWithYourGame\"; \
  Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
