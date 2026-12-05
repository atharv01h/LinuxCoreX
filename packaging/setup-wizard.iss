[Code]
var
  HostPage: TOutputMsgMemoWizardPage;
  EnginePage: TInputOptionWizardPage;
  StorePage: TInputOptionWizardPage;

function Inventory(const TableName, FieldName: String): String;
var
  Locator, Services, Items, Item: Variant;
  I: Integer;
begin
  Result := '';
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Services := Locator.ConnectServer('.', 'root\cimv2');
    Items := Services.ExecQuery('SELECT ' + FieldName + ' FROM ' + TableName);
    for I := 0 to Items.Count - 1 do begin
      Item := Items.ItemIndex(I);
      if Result <> '' then Result := Result + ', ';
      Result := Result + String(Item.Properties_.Item(FieldName).Value);
    end;
    if Result = '' then Result := 'No entries reported';
  except
    Result := 'Unavailable';
  end;
end;

function RegisteredGuests(): String;
var
  Keys: TArrayOfString;
  I: Integer;
  Name, Base: String;
  Version: Cardinal;
begin
  Base := 'Software\Microsoft\Windows\CurrentVersion\Lxss';
  Result := '';
  if RegGetSubkeyNames(HKCU, Base, Keys) then
    for I := 0 to GetArrayLength(Keys) - 1 do
      if RegQueryStringValue(HKCU, Base + '\' + Keys[I], 'DistributionName', Name) then begin
        if Result <> '' then Result := Result + ', ';
        Result := Result + Name;
        if RegQueryDWordValue(HKCU, Base + '\' + Keys[I], 'Version', Version) then
          Result := Result + ' (WSL ' + IntToStr(Version) + ')';
      end;
  if Result = '' then Result := 'None registered';
end;

procedure InitializeWizard();
var
  HasGuests, HasStoreWsl: Boolean;
begin
  HasGuests := RegisteredGuests() <> 'None registered';
  HasStoreWsl := FileExists(ExpandConstant('{pf64}\WSL\wsl.exe'));
  HostPage := CreateOutputMsgMemoPage(wpLicense, 'Windows host', 'Hardware and environment discovery', 'Detected on this computer', '');
  EnginePage := CreateInputOptionPage(HostPage.ID, 'Linux execution engine', 'Choose which platform components to install',
    'The workstation can use existing installations. Windows may ask for administrator approval or require a restart when enabling WSL.', False, False);
  EnginePage.Add('Install missing WSL prerequisites through Microsoft');
  EnginePage.Values[0] := (not HasGuests) and (not HasStoreWsl);
  StorePage := CreateInputOptionPage(EnginePage.ID, 'Linux distribution', 'Choose an optional WSL 2 distribution',
    'Additional distributions are available through the catalog or automatic first-launch setup in LinuxCore X.', True, False);
  StorePage.Add('Use existing environments or let LinuxCore X set up on launch');
  StorePage.Add('Install Debian');
  StorePage.Add('Install Ubuntu');
  if (not HasGuests) and HasStoreWsl then
    StorePage.SelectedValueIndex := 1
  else
    StorePage.SelectedValueIndex := 0;
end;

procedure CurPageChanged(CurPageID: Integer);
var
  FreeMB, TotalMB: Cardinal;
  Contents: String;
begin
  if CurPageID = HostPage.ID then begin
    Contents := 'Windows: ' + Inventory('Win32_OperatingSystem','Caption') + ' (' + GetWindowsVersionString() + ')' + #13#10 +
      'Architecture: ' + Inventory('Win32_OperatingSystem','OSArchitecture') + #13#10 +
      'CPU: ' + Inventory('Win32_Processor','Name') + #13#10 +
      'RAM (bytes): ' + Inventory('Win32_ComputerSystem','TotalPhysicalMemory') + #13#10 +
      'Hypervisor present: ' + Inventory('Win32_ComputerSystem','HypervisorPresent') + #13#10 +
      'Firmware virtualization: ' + Inventory('Win32_Processor','VirtualizationFirmwareEnabled') + #13#10 +
      'Graphics: ' + Inventory('Win32_VideoController','Name') + #13#10 +
      'Audio: ' + Inventory('Win32_SoundDevice','Name') + #13#10 +
      'Network: ' + Inventory('Win32_NetworkAdapter WHERE PhysicalAdapter=True','Name') + #13#10 +
      'WSL environments: ' + RegisteredGuests() + #13#10;
    if GetSpaceOnDisk(ExpandConstant('{localappdata}'), True, FreeMB, TotalMB) then
      Contents := Contents + 'Available disk space (MiB): ' + IntToStr(FreeMB) + #13#10;
    if FileExists(ExpandConstant('{pf64}\qemu\qemu-system-x86_64.exe')) then Contents := Contents + 'QEMU: installed';
    HostPage.RichEditViewer.Lines.Text := Contents;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
  Distro, Wsl, DataRoot, WslDest: String;
begin
  if (CurStep <> ssPostInstall) or WizardSilent then Exit;
  DataRoot := ExpandConstant('{app}\data');
  ForceDirectories(DataRoot + '\wsl');
  ForceDirectories(DataRoot + '\vm');
  ForceDirectories(DataRoot + '\backups');
  RegWriteStringValue(HKCU, 'Software\LinuxCoreX', 'StorageRoot', DataRoot);
  Wsl := ExpandConstant('{sys}\wsl.exe');
  if EnginePage.Values[0] then begin
    if not ShellExec('runas', Wsl, '--install --no-distribution', '', SW_SHOW, ewWaitUntilTerminated, Code) or (Code <> 0) then begin
      MsgBox('WSL setup returned ' + IntToStr(Code) + '. If prompted by Windows, restart before installing a distribution. The workstation is installed.', mbInformation, MB_OK);
      Exit;
    end;
  end;
  if StorePage.SelectedValueIndex = 0 then Exit;
  if StorePage.SelectedValueIndex = 1 then Distro := 'Debian' else Distro := 'Ubuntu';
  WslDest := DataRoot + '\wsl\' + Distro;
  if not Exec(ExpandConstant('{app}\linuxcore.exe'), 'install ' + Distro + ' "' + WslDest + '"', '', SW_SHOW, ewWaitUntilTerminated, Code) or (Code <> 0) then
    MsgBox('Distribution setup returned ' + IntToStr(Code) + '. Check Windows virtualization, restart if requested, and retry from Distributions.', mbInformation, MB_OK);
end;
