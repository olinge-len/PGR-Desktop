#ifndef ComponentId
  #error ComponentId is required
#endif
#ifndef ComponentName
  #error ComponentName is required
#endif
#ifndef ComponentAppId
  #error ComponentAppId is required
#endif

[Setup]
AppId={#ComponentAppId}
AppName=PGR Desktop · {#ComponentName}
AppVersion={#ReleaseVersion}
AppPublisher={#ReleaseAuthor}
DefaultDirName={code:ComponentDirectory}
DisableWelcomePage=yes
DisableDirPage=no
DisableProgramGroupPage=yes
UsePreviousAppDir=no
Uninstallable=no
AppendDefaultDirName=no
DirExistsWarning=no
AppMutex=Local\PGRDesktop.SingleInstance
SetupMutex=Local\PGRDesktop.Install
CloseApplications=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
SetupIconFile=PGRDesktop.ico
OutputDir={#ReleaseDirectory}
OutputBaseFilename={#InstallerName}
Compression=lzma2
SolidCompression=no
WizardStyle=modern

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

#include GeneratedFiles

[Code]
const
  ProductUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{4ADD3908-E512-443C-A818-00D5B22F4DBD}_is1';

#include GeneratedSelection

function HasDesktop(Directory: String): Boolean;
begin
  Directory := AddBackslash(Directory);
  Result := FileExists(Directory + 'PGRDesktop.exe') and
    FileExists(Directory + 'PGRDesktop_Data\Managed\PGRDesktop.dll') and
    FileExists(Directory + 'PGRDesktop_Data\character-packs.json') and
    FileExists(Directory + 'build-info.json');
end;

function ComponentDirectory(Param: String): String;
var
  Requested: String;
begin
  Requested := ExpandConstant('{param:DIR|}');
  if Requested <> '' then begin
    Result := Requested;
    Exit;
  end;
  Requested := ExpandConstant('{param:TARGET|}');
  if Requested <> '' then begin
    Result := Requested;
    Exit;
  end;
  if RegQueryStringValue(HKCU, ProductUninstallKey, 'InstallLocation', Result) and HasDesktop(Result) then Exit;
  if HasDesktop('D:\Apps\PGR Desktop\Current') then begin
    Result := 'D:\Apps\PGR Desktop\Current';
    Exit;
  end;
  Result := ExpandConstant('{localappdata}\Programs\PGR Desktop');
end;

function CheckTarget(): String;
var
  Directory: String;
begin
  Directory := AddBackslash(WizardDirValue);
  Result := '请先安装 PGR Desktop 主体，或选择包含 PGRDesktop.exe 的安装目录。';
  if not HasDesktop(Directory) then Exit;
  Result := '此组件需要匹配的 PGR Desktop {#ReleaseVersion} 主体，请先更新主体。';
  if (GetSHA256OfFile(Directory + 'build-info.json') <> '{#BuildHash}') or
     (GetSHA256OfFile(Directory + 'PGRDesktop_Data\character-packs.json') <> '{#CatalogHash}') then Exit;
  #if Dependency != ""
    Result := '请先安装对应的角色主包，再安装此语音。';
    if not FileExists(Directory + '{#Dependency}') then Exit;
  #endif
  Result := '';
end;

function NextButtonClick(PageID: Integer): Boolean;
var
  Problem: String;
begin
  Result := True;
  if PageID <> wpSelectDir then Exit;
  Problem := CheckTarget();
  if Problem <> '' then begin
    SuppressibleMsgBox(Problem, mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := CheckTarget();
end;

procedure CurStepChanged(Step: TSetupStep);
begin
  if Step = ssPostInstall then SaveInstalledPacks(ExpandConstant('{app}'));
end;
