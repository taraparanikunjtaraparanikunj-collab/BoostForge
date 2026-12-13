#define AppName "BoostForge"
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif

[Setup]
AppId={{8D3C3A52-5E47-4E4B-9D7C-2B6E0C1B5A77}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=BoostForge
DefaultDirName={autopf}\BoostForge
DefaultGroupName=BoostForge
DisableProgramGroupPage=yes
OutputDir=output
OutputBaseFilename=BoostForge-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayIcon={app}\BoostForge.exe
MinVersion=10.0

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\BoostForge"; Filename: "{app}\BoostForge.exe"
Name: "{group}\Uninstall BoostForge"; Filename: "{uninstallexe}"
Name: "{autodesktop}\BoostForge"; Filename: "{app}\BoostForge.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\BoostForge.exe"; Description: "Start BoostForge"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
// BoostForge keeps its saved values in %ProgramData%\BoostForge. The uninstaller
// leaves that folder in place so the user can still restore old values by hand.
