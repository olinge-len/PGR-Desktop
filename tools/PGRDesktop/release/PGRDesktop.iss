#ifndef AppTitle
  #define AppTitle "PGR Desktop"
#endif
#ifndef AppIdentifier
  #define AppIdentifier "{{4ADD3908-E512-443C-A818-00D5B22F4DBD}"
#endif
#ifndef AppMutexName
  #define AppMutexName "Local\PGRDesktop.SingleInstance"
#endif
#ifndef GeneratedComponents
  #error GeneratedComponents is required
#endif
#ifndef GeneratedSelection
  #error GeneratedSelection is required
#endif

[Setup]
AppId={#AppIdentifier}
AppName={#AppTitle}
AppVersion={#ReleaseVersion}
AppPublisher={#ReleaseAuthor}
DefaultDirName={code:InstallDirectory}
DisableWelcomePage=yes
DisableDirPage=no
AppendDefaultDirName=no
DirExistsWarning=no
SetupMutex=Local\PGRDesktop.Wizard
Uninstallable=InstallCore
WizardSizePercent=120
DisableProgramGroupPage=yes
UsePreviousAppDir=yes
CreateUninstallRegKey=no
UsePreviousSetupType=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
SetupIconFile=PGRDesktop.ico
UninstallDisplayIcon={app}\PGRDesktop.exe
AppMutex={#AppMutexName}
OutputDir={#ReleaseDirectory}
OutputBaseFilename={#InstallerName}
Compression=lzma2
SolidCompression=no
WizardStyle=modern

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Files]
; The independent EXEs validate these files before unpacking to the private staging directory.
Source: "{#BuildDirectory}\PGRDesktop.exe"; Flags: dontcopy
Source: "{#BuildDirectory}\build-info.json"; Flags: dontcopy
Source: "{#BuildDirectory}\PGRDesktop_Data\Managed\PGRDesktop.dll"; Flags: dontcopy
Source: "{#BuildDirectory}\PGRDesktop_Data\character-packs.json"; Flags: dontcopy
#include GeneratedComponents

[UninstallDelete]
Type: files; Name: "{app}\installed-components.ini"
Type: files; Name: "{app}\component-source.txt"
Type: files; Name: "{userprograms}\{#AppTitle}.lnk"; Check: OwnsShellIntegration()
Type: files; Name: "{userprograms}\{#AppTitle} 组件管理器.lnk"; Check: OwnsShellIntegration()

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppIdentifier}_is1"; ValueType: string; ValueName: "DisplayName"; ValueData: "{#AppTitle}"; Flags: noerror; Check: CanRegisterShell()
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppIdentifier}_is1"; ValueType: string; ValueName: "DisplayVersion"; ValueData: "{#ReleaseVersion}"; Flags: noerror; Check: CanRegisterShell()
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppIdentifier}_is1"; ValueType: string; ValueName: "Publisher"; ValueData: "{#ReleaseAuthor}"; Flags: noerror; Check: CanRegisterShell()
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppIdentifier}_is1"; ValueType: string; ValueName: "InstallLocation"; ValueData: "{app}"; Flags: noerror; Check: CanRegisterShell()
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppIdentifier}_is1"; ValueType: string; ValueName: "Inno Setup: App Path"; ValueData: "{app}"; Flags: noerror; Check: CanRegisterShell()
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppIdentifier}_is1"; ValueType: string; ValueName: "DisplayIcon"; ValueData: "{app}\PGRDesktop.exe"; Flags: noerror; Check: CanRegisterShell()
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppIdentifier}_is1"; ValueType: string; ValueName: "UninstallString"; ValueData: """{uninstallexe}"""; Flags: noerror; Check: CanRegisterShell()
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppIdentifier}_is1"; ValueType: string; ValueName: "QuietUninstallString"; ValueData: """{uninstallexe}"" /VERYSILENT"; Flags: noerror; Check: CanRegisterShell()

[CustomMessages]
chinesesimplified.MaintenanceTitle=选择安装操作
chinesesimplified.MaintenanceSubtitle=两种操作都可以从本地资源包添加组件，或取消勾选以移除组件。
chinesesimplified.MaintenanceInstall=安装、升级或覆盖安装
chinesesimplified.MaintenanceChange=更替或安装组件
chinesesimplified.InstallFound=已检测到安装%n%1
chinesesimplified.InstallMissing=首次使用请选择安装。也可在下一步定位其他位置的主体安装目录。
chinesesimplified.InstallNotFound=此目录中未找到 PGR Desktop，请选择主体安装目录。
chinesesimplified.ComponentsPathDenied=无法写入安装目录。请选择当前账户可写的目录，或检查现有安装目录的权限。%n%1

[Code]
const
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  AppUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\';
  ModeInstall = 0;
  ModeChange = 1;

var
  OperationPage: TInputOptionWizardPage;
  InstalledDirectory: String;
  Operation: Integer;

#include GeneratedSelection

function InstallCore(): Boolean;
begin
  Result := Operation = ModeInstall;
end;

function HasInstall(Directory: String): Boolean;
var
  Normalized: String;
begin
  Result := False;
  if Directory = '' then Exit;
  Normalized := AddBackslash(Directory);
  Result := FileExists(Normalized + 'PGRDesktop.exe') and
    FileExists(Normalized + 'PGRDesktop_Data\Managed\PGRDesktop.dll') and
    FileExists(Normalized + 'PGRDesktop_Data\character-packs.json') and
    FileExists(Normalized + 'build-info.json');
end;

#include "PackWizard.iss"

function UninstallKey(): String;
begin
  Result := AppUninstallKey + ExpandConstant('{#AppIdentifier}') + '_is1';
end;

function OwnsShellIntegration(): Boolean;
var
  RegisteredPath: String;
begin
  Result := RegQueryStringValue(HKCU, UninstallKey(), 'InstallLocation', RegisteredPath) and
    (CompareText(AddBackslash(RegisteredPath), AddBackslash(ExpandConstant('{app}'))) = 0);
end;

function CanRegisterShell(): Boolean;
var
  RegisteredPath: String;
begin
  Result := InstallCore() and (not RegQueryStringValue(HKCU, UninstallKey(), 'InstallLocation', RegisteredPath) or
    OwnsShellIntegration() or not HasInstall(RegisteredPath));
end;

function InstallDirectory(Param: String): String;
begin
  if DirExists('D:\Apps') then
    Result := 'D:\Apps\{#AppTitle}\Current'
  else
    Result := ExpandConstant('{localappdata}\Programs\{#AppTitle}');
end;

procedure InitializeWizard();
var
  Details: String;
begin
  InstalledDirectory := ExpandConstant('{param:DIR|}');
  if InstalledDirectory = '' then begin
    if RegQueryStringValue(HKCU, UninstallKey(), 'InstallLocation', Details) and HasInstall(Details) then
      InstalledDirectory := Details
    else InstalledDirectory := WizardDirValue;
  end;
  WizardForm.DirEdit.Text := InstalledDirectory;
  if not HasInstall(InstalledDirectory) then InstalledDirectory := '';
  Details := CustomMessage('InstallMissing');
  if InstalledDirectory <> '' then Details := FmtMessage(CustomMessage('InstallFound'), [InstalledDirectory]);
  OperationPage := CreateInputOptionPage(wpWelcome, CustomMessage('MaintenanceTitle'),
    CustomMessage('MaintenanceSubtitle'), Details, True, False);
  OperationPage.Add(CustomMessage('MaintenanceInstall'));
  OperationPage.Add(CustomMessage('MaintenanceChange'));
  Operation := ModeInstall;
  if CompareText(ExpandConstant('{param:MODE|install}'), 'change') = 0 then Operation := ModeChange;
  OperationPage.SelectedValueIndex := Operation;
  CreatePackPages();
end;

procedure CurPageChanged(PageID: Integer);
begin
  if PageID = wpSelectDir then
    WizardForm.DiskSpaceLabel.Caption := '主体约占 ' + SizeText(CoreBytes) + '，选择组件时会显示预计总占用。';
  if InstallCore() then begin
    if PageID = wpSelectDir then WizardForm.SelectDirLabel.Caption := '请选择 PGR Desktop 的安装目录。';
    Exit;
  end;
  if PageID = wpSelectDir then begin
    WizardForm.PageNameLabel.Caption := '确认主体安装目录';
    WizardForm.PageDescriptionLabel.Caption := '请选择要更替组件的 PGR Desktop。';
    WizardForm.SelectDirLabel.Caption := '此目录应包含 PGRDesktop.exe。';
  end;
  if PageID = wpReady then begin
    WizardForm.PageNameLabel.Caption := '确认组件更改';
    WizardForm.PageDescriptionLabel.Caption := '请核对将安装和移除的组件。';
  end;
  if PageID = wpFinished then begin
    WizardForm.FinishedHeadingLabel.Caption := '组件更改已完成';
    WizardForm.FinishedLabel.Caption := '点击“完成”退出安装程序。';
  end;
end;

function NextButtonClick(PageID: Integer): Boolean;
var
  Problem: String;
begin
  Result := True;
  if PageID = OperationPage.ID then Operation := OperationPage.SelectedValueIndex;
  if PageID = wpSelectDir then begin
    if not InstallCore() and not HasInstall(WizardDirValue) then
      Problem := CustomMessage('InstallNotFound')
    else SetPackSource();
  end;
  if PageID = SourcePage.ID then Problem := ScanPacks();
  if PageID = PackPage.ID then Problem := ValidatePacks();
  if Problem <> '' then begin
    Log(Problem);
    SuppressibleMsgBox(Problem, mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  if InstallCore() then Result := CustomMessage('MaintenanceInstall')
  else Result := CustomMessage('MaintenanceChange');
  Result := Result + NewLine + WizardDirValue + NewLine + PackSummary(NewLine);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Parent, Previous, Probe: String;
begin
  Result := '';
  if (Operation <> ModeInstall) and not HasInstall(WizardDirValue) then begin
    Result := CustomMessage('InstallNotFound');
    Exit;
  end;
  Parent := RemoveBackslashUnlessRoot(WizardDirValue);
  while not DirExists(Parent) do begin
    Previous := Parent;
    Parent := ExtractFileDir(Parent);
    if (Parent = '') or (Parent = Previous) then Break;
  end;
  Probe := AddBackslash(Parent) + 'pgr-install-' + GetDateTimeString('yyyymmddhhnnsszzz', #0, #0) + '.tmp';
  if (Parent = '') or not SaveStringToFile(Probe, 'PGR Desktop install probe', False) then
    Result := FmtMessage(CustomMessage('ComponentsPathDenied'), [WizardDirValue])
  else
    DeleteFile(Probe);
  if Result = '' then Result := PreparePacks();
end;

procedure RegisterShortcut();
var
  Path: String;
begin
  if not OwnsShellIntegration() or WizardNoIcons() then Exit;
  try
    Path := ExpandConstant('{userprograms}\{#AppTitle}.lnk');
    CreateShellLink(Path, '{#AppTitle}', ExpandConstant('{app}\PGRDesktop.exe'), '',
      ExpandConstant('{app}'), '', 0, SW_SHOWNORMAL);
  except
    Log('Could not create the Start menu shortcut: ' + GetExceptionMessage());
  end;
end;

procedure CurStepChanged(Step: TSetupStep);
begin
  if Step = ssPostInstall then begin
    SaveInstalledPacks(ExpandConstant('{app}'));
    FinishRemovals(True);
    if InstallCore() then RegisterShortcut();
    if OwnsShellIntegration() then DeleteFile(ExpandConstant('{userprograms}\{#AppTitle} 组件管理器.lnk'));
    DeleteFile(ExpandConstant('{app}\PGRDesktop.ComponentManager.exe'));
    SavePackSource();
  end;
end;

procedure DeinitializeSetup();
begin
  FinishRemovals(False);
end;

function InitializeSetup(): Boolean;
var
  LegacyDirectory: String;
begin
  Result := not RegQueryStringValue(HKCU, 'Software\olinge\{#AppTitle}', 'InstallDir', LegacyDirectory);
  if not Result then
    SuppressibleMsgBox('检测到旧版 MSI。请先卸载旧版，再安装此版本。设置和进度会保留。', mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  StartupCommand: String;
begin
  if Step <> usPostUninstall then Exit;
  if OwnsShellIntegration() then RegDeleteKeyIncludingSubkeys(HKCU, UninstallKey());
  if RegQueryStringValue(HKCU, StartupKey, '{#AppTitle}', StartupCommand) and
    (CompareText(StartupCommand, '"' + ExpandConstant('{app}\PGRDesktop.exe') + '"') = 0) then
    RegDeleteValue(HKCU, StartupKey, '{#AppTitle}');
end;
