#ifndef Payload
  #error Run Build.ps1 to prepare the self-contained Windows application
#endif

[Setup]
#ifdef SmokeTest
AppId=VolcaDesk.InstallTest
CreateUninstallRegKey=no
UsePreviousAppDir=no
#define AppKeys "Software\VolcaDesk-" + SmokeTest
#else
AppId=VolcaDesk
ChangesAssociations=yes
#define AppKeys "Software"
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
WizardImageFile={#Art}\Panel.bmp
WizardSmallImageFile={#Art}\Mark.bmp
WizardImageStretch=yes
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

[Messages]
WelcomeLabel1=VolcaDesk
en.FinishedLabel=Setup will open VolcaDesk and Windows Settings. Confirm VolcaDesk for .vlcspllib in Windows. You can uncheck either option below.
pl.FinishedLabel=Instalator uruchomi VolcaDesk i otworzy ustawienia Windows. Potwierdź tam wybór VolcaDesk dla .vlcspllib. Każdą z opcji możesz odznaczyć.
de.FinishedLabel=Das Setup öffnet VolcaDesk und die Windows-Einstellungen. Bestätige dort VolcaDesk für .vlcspllib. Du kannst beide Optionen einzeln abwählen.
es.FinishedLabel=Se abrirán VolcaDesk y la configuración de Windows. Confirma allí VolcaDesk para .vlcspllib. Puedes desmarcar cualquiera de las dos opciones.
zh.FinishedLabel=安装程序将启动 VolcaDesk 并打开 Windows 设置。请在设置中确认使用 VolcaDesk 打开 .vlcspllib 文件。你可以取消勾选下方任一选项。
en.WelcomeLabel2=Sample and pattern editor for volca sample 2.%n%nOpen a library on your computer, edit samples and build rhythms. Connect your Volca when you want to transfer changes.%n%nSetup installs the app for your Windows account.
pl.WelcomeLabel2=Edytor sampli i patternów do volca sample 2.%n%nOtwórz bibliotekę na komputerze, edytuj nagrania i układaj rytmy. Volkę podłącz, gdy chcesz przesłać zmiany.%n%nInstalacja dotyczy Twojego konta Windows.
de.WelcomeLabel2=Sample- und Pattern-Editor für volca sample 2.%n%nÖffne eine Bibliothek, bearbeite Samples und erstelle Rhythmen. Schließe die Volca an, wenn du Änderungen übertragen möchtest.%n%nDie Installation gilt für dein Windows-Konto.
es.WelcomeLabel2=Editor de muestras y patrones para volca sample 2.%n%nAbre una biblioteca en tu equipo, edita grabaciones y crea ritmos. Conecta tu Volca cuando quieras transferir los cambios.%n%nSe instalará para tu cuenta de Windows.
zh.WelcomeLabel2=适用于 volca sample 2 的采样与节奏型编辑器。%n%n在电脑上打开采样库、编辑采样并编排节奏。需要传输更改时再连接 Volca。%n%n本次安装仅适用于你的 Windows 账户。

[CustomMessages]
en.DefaultApp=Set VolcaDesk as the default app for .vlcspllib
pl.DefaultApp=Ustaw VolcaDesk jako domyślną aplikację dla .vlcspllib
de.DefaultApp=VolcaDesk als Standard-App für .vlcspllib festlegen
es.DefaultApp=Usar VolcaDesk de forma predeterminada para .vlcspllib
zh.DefaultApp=将 VolcaDesk 设为 .vlcspllib 的默认应用
en.LibraryType=volca sample 2 library
pl.LibraryType=Biblioteka volca sample 2
de.LibraryType=Bibliothek für volca sample 2
es.LibraryType=Biblioteca de volca sample 2
zh.LibraryType=volca sample 2 采样库
#include "MidiMessages.iss"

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
#endif

[Registry]
; Register a handler for this user. Never write to UserChoice or replace another editor's association.
#ifdef SmokeTest
Root: HKCU; Subkey: "{#AppKeys}"; Flags: uninsdeletekey
#endif
Root: HKCU; Subkey: "{#AppKeys}\Classes\VolcaDesk.Library"; ValueType: string; ValueData: "{cm:LibraryType}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "{#AppKeys}\Classes\VolcaDesk.Library\DefaultIcon"; ValueType: string; ValueData: """{app}\VolcaDesk.exe"",0"
Root: HKCU; Subkey: "{#AppKeys}\Classes\VolcaDesk.Library\shell\open\command"; ValueType: string; ValueData: """{app}\VolcaDesk.exe"" ""%1"""
Root: HKCU; Subkey: "{#AppKeys}\Classes\.vlcspllib"; Flags: uninsdeletekeyifempty
Root: HKCU; Subkey: "{#AppKeys}\Classes\.vlcspllib\OpenWithProgids"; ValueType: string; ValueName: "VolcaDesk.Library"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "{#AppKeys}\VolcaDesk"; Flags: uninsdeletekeyifempty
Root: HKCU; Subkey: "{#AppKeys}\VolcaDesk\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "VolcaDesk"; Flags: uninsdeletekey
Root: HKCU; Subkey: "{#AppKeys}\VolcaDesk\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "{cm:LibraryType}"
Root: HKCU; Subkey: "{#AppKeys}\VolcaDesk\Capabilities\FileAssociations"; ValueType: string; ValueName: ".vlcspllib"; ValueData: "VolcaDesk.Library"
Root: HKCU; Subkey: "{#AppKeys}\RegisteredApplications"; ValueType: string; ValueName: "VolcaDesk"; ValueData: "{#AppKeys}\VolcaDesk\Capabilities"; Flags: uninsdeletevalue

#ifndef SmokeTest

[Icons]
Name: "{userprograms}\VolcaDesk"; Filename: "{app}\VolcaDesk.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\VolcaDesk"; Filename: "{app}\VolcaDesk.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\VolcaDesk.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,VolcaDesk}"; Flags: nowait postinstall skipifsilent
Filename: "ms-settings:defaultapps?registeredAppUser=VolcaDesk"; Description: "{cm:DefaultApp}"; Flags: shellexec nowait postinstall skipifsilent
#endif

[Code]
#include "MidiCheck.iss"
#ifdef SmokeTest
// A test build must never install into the normal application folder.
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if (not WizardSilent) or
     (CompareText(ExpandConstant('{app}'), ExpandConstant('{src}\Install test')) <> 0) then
    Result := 'Test-Setup.ps1 only';
end;
#endif

procedure InitializeWizard;
begin
  WizardForm.Color := $00DEDFE0;
  WizardForm.MainPanel.Color := $001F1D1D;
  WizardForm.PageNameLabel.Color := $001F1D1D;
  WizardForm.PageNameLabel.Font.Color := $005359FF;
  WizardForm.PageDescriptionLabel.Color := $001F1D1D;
  WizardForm.PageDescriptionLabel.Font.Color := $00F8FAFA;
  WizardForm.WelcomeLabel1.Font.Name := 'Segoe UI';
  WizardForm.WelcomeLabel1.Font.Size := 20;
  WizardForm.WelcomeLabel1.Font.Color := $00281FA5;
  WizardForm.WelcomeLabel2.Font.Color := $002B2A29;
  WizardForm.FinishedHeadingLabel.Font.Color := $00281FA5;
  CheckMidiDriver;
end;
