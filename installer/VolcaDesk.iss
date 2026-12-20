#ifndef Payload
  #error Run Build.ps1 to prepare the self-contained Windows application
#endif

[Setup]
#ifdef SmokeTest
AppId=VolcaDesk.InstallTest
CreateUninstallRegKey=no
UsePreviousAppDir=no
#else
AppId=VolcaDesk
#endif
AppName=VolcaDesk
AppVersion={#AppVersion}
AppVerName=VolcaDesk {#AppVersion} beta
VersionInfoVersion={#AppVersion}.0
VersionInfoDescription=VolcaDesk Setup
DefaultDirName={localappdata}\Programs\VolcaDesk
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableProgramGroupPage=yes
DisableDirPage=no
DisableWelcomePage=no
SetupIconFile=..\src\VD.ico
UninstallDisplayIcon={app}\VolcaDesk.exe
OutputBaseFilename=VolcaDesk-{#AppVersion}-beta-win-x64-Setup
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
UsePreviousLanguage=no
CloseApplications=no
RestartApplications=no
AllowNoIcons=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "zh"; MessagesFile: "{#ChineseMessages}"

[Files]
#if Ver >= EncodeVer(6, 6, 1)
  #define TimeFlag "notimestamp"
#else
  #define TimeFlag ""
#endif
Source: "{#Payload}\*"; Excludes: "VolcaDesk.config.json"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs {#TimeFlag}
Source: "{#Payload}\VolcaDesk.config.json"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall {#TimeFlag}

[INI]
Filename: "{app}\VolcaDesk.install.ini"; Section: "Setup"; Key: "Language"; String: "{language}"

[UninstallDelete]
Type: files; Name: "{app}\VolcaDesk.install.ini"

#ifndef SmokeTest
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Icons]
Name: "{userprograms}\VolcaDesk"; Filename: "{app}\VolcaDesk.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\VolcaDesk"; Filename: "{app}\VolcaDesk.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\VolcaDesk.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,VolcaDesk}"; Flags: nowait postinstall skipifsilent unchecked
#endif
