// Check configured device instances and installed tools. Orphaned driver files alone
// can remain after a successful switch to Microsoft USB MIDI.
const
  MidiGuide = 'https://www.korg.com/us/news/2026/0312/';
  MidiEnumKey = 'SYSTEM\CurrentControlSet\Enum\USB\VID_0944&PID_0147';
  MidiClassKey = 'SYSTEM\CurrentControlSet\Control\Class';
  MidiUninstallKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall';

function DriverAdviceApplies(Build: Cardinal; ProductType: Byte): Boolean;
begin
  Result := (Build >= 26100) and (ProductType = 1);
end;

function FindKorgDevice(Root: Integer; const EnumKey, ClassKey: String): String;
var
  Names: TArrayOfString;
  I: Integer;
  Key, Service, Driver, Version: String;
begin
  Result := '';
  if not RegGetSubkeyNames(Root, EnumKey, Names) then Exit;
  for I := 0 to GetArrayLength(Names) - 1 do begin
    Key := EnumKey + '\' + Names[I];
    if RegQueryStringValue(Root, Key, 'Service', Service) and (CompareText(Service, 'KORGUMDS') = 0) then begin
      Result := 'KORG USB-MIDI';
      if RegQueryStringValue(Root, Key, 'Driver', Driver) and
         RegQueryStringValue(Root, ClassKey + '\' + Driver, 'DriverVersion', Version) then
        Result := Result + ' ' + Version;
      Exit;
    end;
  end;
end;

function FindKorgTools(Root: Integer; const Base: String): String;
var
  Names: TArrayOfString;
  I: Integer;
  Key, Title, Version: String;
begin
  Result := '';
  if not RegGetSubkeyNames(Root, Base, Names) then Exit;
  for I := 0 to GetArrayLength(Names) - 1 do begin
    Key := Base + '\' + Names[I];
    if RegQueryStringValue(Root, Key, 'DisplayName', Title) and
       (Pos('KORG USB-MIDI DRIVER TOOLS', Uppercase(Trim(Title))) = 1) then begin
      Result := 'KORG USB-MIDI Tools';
      if RegQueryStringValue(Root, Key, 'DisplayVersion', Version) then
        Result := Result + ' ' + Version;
      Exit;
    end;
  end;
end;

procedure OpenMidiGuide(Sender: TObject);
var
  Code: Integer;
begin
  if not ShellExec('open', MidiGuide, '', '', SW_SHOWNORMAL, ewNoWait, Code) then
    MsgBox(MidiGuide, mbInformation, MB_OK);
end;

procedure OpenWindowsUpdate(Sender: TObject);
var
  Code: Integer;
begin
  if not ShellExec('open', 'ms-settings:windowsupdate', '', '', SW_SHOWNORMAL, ewNoWait, Code) then
    MsgBox(CustomMessage('UpdateHint'), mbInformation, MB_OK);
end;

procedure ShowMidiGuide(const SystemVersion, Driver: String);
var
  Page: TWizardPage;
  Title: TNewStaticText;
  Guide: TNewMemo;
  Link, Updates: TNewButton;
begin
  Page := CreateCustomPage(wpWelcome, CustomMessage('MidiTitle'), CustomMessage('MidiSubtitle'));
  Title := TNewStaticText.Create(Page);
  Title.Parent := Page.Surface;
  Title.AutoSize := False;
  Title.SetBounds(0, 0, Page.SurfaceWidth, ScaleY(22));
  Title.Font.Style := [fsBold];
  Title.Font.Color := $00281FA5;
  Title.Caption := SystemVersion + '    /    ' + Driver;
  Link := TNewButton.Create(Page);
  Link.Parent := Page.Surface;
  Link.SetBounds(0, Page.SurfaceHeight - ScaleY(25), ScaleX(209), ScaleY(25));
  Link.Caption := CustomMessage('MidiLink');
  Link.OnClick := @OpenMidiGuide;
  Updates := TNewButton.Create(Page);
  Updates.Parent := Page.Surface;
  Updates.SetBounds(Page.SurfaceWidth - ScaleX(145), Link.Top, ScaleX(145), Link.Height);
  Updates.Caption := 'Windows Update';
  Updates.OnClick := @OpenWindowsUpdate;
  Guide := TNewMemo.Create(Page);
  Guide.Parent := Page.Surface;
  Guide.SetBounds(0, Title.Height, Page.SurfaceWidth, Link.Top - Title.Height - ScaleY(8));
  Guide.ReadOnly := True;
  Guide.Color := $001F1D1D;
  Guide.Font.Color := $00F8FAFA;
  Guide.ScrollBars := ssVertical;
  Guide.WordWrap := True;
  Guide.Text := CustomMessage('MidiSteps') + #13#10#13#10 + CustomMessage('UpdateHint');
end;

procedure CheckMidiDriver;
var
  Version: TWindowsVersion;
  LabelText, ReleaseName, Driver: String;
begin
  GetWindowsVersionEx(Version);
  RegQueryStringValue(HKLM64, 'SOFTWARE\Microsoft\Windows NT\CurrentVersion', 'DisplayVersion', ReleaseName);
  LabelText := 'Windows 11 ' + ReleaseName + ' (' + IntToStr(Version.Build) + ')';
  Driver := '';
  if DriverAdviceApplies(Version.Build, Version.ProductType) then begin
    Driver := FindKorgDevice(HKLM64, MidiEnumKey, MidiClassKey);
    if Driver = '' then Driver := FindKorgTools(HKLM64, MidiUninstallKey);
    if Driver = '' then Driver := FindKorgTools(HKLM32, MidiUninstallKey);
  end;
  Log('VolcaDesk MIDI detection [' + Driver + ']');
#ifdef SmokeTest
  if DriverAdviceApplies(22631, 1) or DriverAdviceApplies(26100, 3) or
     not DriverAdviceApplies(26100, 1) then RaiseException('MIDI build detection');
  Driver := FindKorgDevice(HKCU, '{#AppKeys}\Fixture\USB', '{#AppKeys}\Fixture\Class');
  if Driver = '' then Driver := FindKorgTools(HKCU, '{#AppKeys}\Fixture\Apps');
  Log('VolcaDesk MIDI fixture [' + Driver + ']');
  if (Length(CustomMessage('MidiSteps')) < 100) or (Length(CustomMessage('MidiTitle')) < 3) then
    RaiseException('Missing MIDI translation');
#endif
  if Driver <> '' then ShowMidiGuide(LabelText, Driver);
end;
