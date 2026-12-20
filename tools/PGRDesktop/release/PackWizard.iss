type
  TPack = record
    Id, Title, Hash, Marker, Source: String;
    Parent: Integer;
    PackageBytes, InstalledBytes: Int64;
    Installed, Wanted, Damaged: Boolean;
    Files: TArrayOfString;
  end;

var
  Packs: array of TPack;
  SourcePage: TInputDirWizardPage;
  PackPage: TInputOptionWizardPage;
  SizeLabel: TNewStaticText;
  Progress: TOutputProgressWizardPage;
  LastTarget, SavedSource, SetupFolder: String;
  PendingRemovals: TArrayOfString;

procedure AddPack(Id, Title, Hash, Marker: String; Parent: Integer; PackageBytes, InstalledBytes: Int64);
var
  I: Integer;
begin
  I := GetArrayLength(Packs);
  SetArrayLength(Packs, I + 1);
  Packs[I].Id := Id;
  Packs[I].Title := Title;
  Packs[I].Hash := Hash;
  Packs[I].Marker := Marker;
  Packs[I].Parent := Parent;
  Packs[I].PackageBytes := PackageBytes;
  Packs[I].InstalledBytes := InstalledBytes;
end;

procedure AddPackFile(I: Integer; Name: String);
var
  N: Integer;
begin
  N := GetArrayLength(Packs[I].Files);
  SetArrayLength(Packs[I].Files, N + 1);
  Packs[I].Files[N] := Name;
end;

#include WizardCatalog

function InstallPack(I: Integer): Boolean;
begin
  Result := (I < GetArrayLength(Packs)) and Packs[I].Wanted and not Packs[I].Installed;
end;

function SizeText(Bytes: Int64): String;
var
  Tenths: Int64;
begin
  Tenths := (Bytes * 10 + 524288) div 1048576;
  Result := IntToStr(Tenths div 10) + '.' + IntToStr(Tenths mod 10) + ' MiB';
end;

function SizeSummary(): String;
var
  I: Integer;
  Selected, Added, Removed: Int64;
begin
  Selected := 0;
  Added := 0;
  Removed := 0;
  for I := 0 to GetArrayLength(Packs) - 1 do begin
    if PackPage.Values[I] then begin
      Selected := Selected + Packs[I].InstalledBytes;
      if not Packs[I].Installed then Added := Added + Packs[I].InstalledBytes;
    end else if Packs[I].Installed then
      Removed := Removed + Packs[I].InstalledBytes;
  end;
  Result := '主体 ' + SizeText(CoreBytes) + '    已选组件 ' + SizeText(Selected) +
    '    预计安装后占用 ' + SizeText(CoreBytes + Selected) + #13#10 +
    '本次组件新增 ' + SizeText(Added) + '    预计释放 ' + SizeText(Removed);
end;

procedure SelectionChanged(Sender: TObject);
var
  I, Parent: Integer;
begin
  I := PackPage.CheckListBox.ItemIndex;
  if I < 0 then Exit;
  Parent := Packs[I].Parent;
  if (Parent >= 0) and PackPage.Values[I] then PackPage.Values[Parent] := True;
  if not PackPage.Values[I] then begin
    Parent := I;
    for I := 0 to GetArrayLength(Packs) - 1 do
      if Packs[I].Parent = Parent then PackPage.Values[I] := False;
  end;
  SizeLabel.Caption := SizeSummary();
end;

procedure CreatePackPages();
begin
  LoadCatalog();
  SetupFolder := ExpandConstant('{param:SETUPFOLDER|{src}}');
  SourcePage := CreateInputDirPage(wpSelectDir, '选择组件资源目录',
    '安装器会自动查找本地资源包，也可以浏览其他文件夹。',
    '默认搜索安装包所在目录、上次使用的目录和主体安装目录。也可指定资源包所在文件夹。只装原生桌面或移除组件时，可直接点击“下一步”。',
    False, SetupMessage(msgNewFolderName));
  SourcePage.Add('组件包所在目录');
  PackPage := CreateInputOptionPage(SourcePage.ID, '选择组件',
    '勾选即可安装或保留，取消勾选将移除已安装的组件。',
    '核心程序和原生桌面始终保留。选择语音会勾选对应角色，移除角色会同时移除其语音。', False, False);
  PackPage.CheckListBox.OnClickCheck := @SelectionChanged;
  SizeLabel := TNewStaticText.Create(PackPage);
  SizeLabel.Parent := PackPage.Surface;
  SizeLabel.AutoSize := False;
  SizeLabel.SetBounds(0, PackPage.SurfaceHeight - ScaleY(36), PackPage.SurfaceWidth, ScaleY(36));
  PackPage.CheckListBox.Height := SizeLabel.Top - PackPage.CheckListBox.Top - ScaleY(6);
  Progress := CreateOutputProgressPage('准备组件', '正在检查本地资源包…');
end;

procedure SetPackSource();
var
  Saved: AnsiString;
begin
  if CompareText(LastTarget, WizardDirValue) = 0 then Exit;
  LastTarget := WizardDirValue;
  SavedSource := '';
  if LoadStringFromFile(AddBackslash(LastTarget) + 'component-source.txt', Saved) then
    SavedSource := Trim(UTF8Decode(Saved));
  SourcePage.Values[0] := ExpandConstant('{param:SOURCEPATH|}');
  if SourcePage.Values[0] = '' then SourcePage.Values[0] := SetupFolder;
end;

procedure TryPackage(I: Integer; Path: String);
begin
  if (Packs[I].Source <> '') or not FileExists(Path) then Exit;
  try
    if GetSHA256OfFile(Path) = Packs[I].Hash then begin
      Packs[I].Source := Path;
      Exit;
    end;
  except
    Log(GetExceptionMessage());
  end;
  Packs[I].Damaged := True;
end;

procedure SearchFolder(I: Integer; Root: String);
var
  Name, Relative: String;
begin
  if (Root = '') or (Packs[I].Source <> '') then Exit;
  Root := AddBackslash(Root);
  Name := 'PGR_Desktop_Component_' + Packs[I].Id + '.exe';
  Relative := Packs[I].Id + '\' + Name;
  TryPackage(I, Root + Name);
  TryPackage(I, Root + Relative);
  TryPackage(I, Root + 'components\' + Name);
  TryPackage(I, Root + 'components\' + Relative);
end;

function ApplyRequestedSelection(): String;
var
  Requested, Id: String;
  I, J, Parent: Integer;
  Known: Boolean;
  Ids: TArrayOfString;
begin
  Result := '';
  Requested := Lowercase(ExpandConstant('{param:COMPONENTS|}'));
  if Requested = '' then Exit;
  Ids := StringSplit(Requested, [','], stExcludeEmpty);
  if GetArrayLength(Ids) = 0 then begin
    Result := '组件列表为空。';
    Exit;
  end;
  for I := 0 to GetArrayLength(Packs) - 1 do PackPage.Values[I] := False;
  for J := 0 to GetArrayLength(Ids) - 1 do begin
    Id := Trim(Ids[J]);
    Known := (Id = 'desktop') or (Id = 'ui_native') or (Id = 'voice_ja') or (Id = 'voice_ca');
    for I := 0 to GetArrayLength(Packs) - 1 do
      if Packs[I].Id = Id then begin
        Known := True;
        PackPage.Values[I] := True;
        Parent := Packs[I].Parent;
        if Parent >= 0 then PackPage.Values[Parent] := True;
      end;
    if not Known then begin
      Result := '未知组件：' + Id;
      Exit;
    end;
  end;
  { Older setups used language-wide voice IDs. }
  for I := 0 to GetArrayLength(Packs) - 1 do begin
    Parent := Packs[I].Parent;
    if (Parent >= 0) and PackPage.Values[Parent] then
      if Pos(',voice_' + Copy(Packs[I].Id, Length(Packs[I].Id) - 1, 2) + ',', ',' + Requested + ',') > 0 then
        PackPage.Values[I] := True;
  end;
end;

function ScanPacks(): String;
var
  I, Parent: Integer;
  Status, Folder: String;
  Enabled, Automatic: Boolean;
begin
  Folder := SourcePage.Values[0];
  Automatic := (CompareText(Folder, SetupFolder) = 0) and (ExpandConstant('{param:SOURCEPATH|}') = '');
  PackPage.CheckListBox.Items.Clear();
  Progress.Show();
  try
    for I := 0 to GetArrayLength(Packs) - 1 do begin
      Progress.SetText('正在扫描并校验组件包', Packs[I].Title);
      Progress.SetProgress(I, GetArrayLength(Packs));
      Packs[I].Installed := FileExists(AddBackslash(WizardDirValue) + Packs[I].Marker);
      Packs[I].Source := '';
      Packs[I].Damaged := False;
      if not Packs[I].Installed then begin
        SearchFolder(I, Folder);
        if Automatic then begin
          if CompareText(Folder, SavedSource) <> 0 then SearchFolder(I, SavedSource);
          SearchFolder(I, WizardDirValue);
        end;
      end;
      Enabled := Packs[I].Installed or (Packs[I].Source <> '');
      Parent := Packs[I].Parent;
      if Packs[I].Installed then Status := '已安装'
      else if Packs[I].Damaged and not Enabled then Status := '校验失败'
      else if not Enabled then Status := '缺少资源包'
      else if (Parent >= 0) and not Packs[Parent].Installed and (Packs[Parent].Source = '') then begin
        Enabled := False;
        Status := '缺少角色包';
      end else Status := '可安装';
      Status := Status + '    下载 ' + SizeText(Packs[I].PackageBytes) + '    安装后 ' + SizeText(Packs[I].InstalledBytes);
      PackPage.CheckListBox.AddCheckBox(Packs[I].Title, Status, 0, Packs[I].Installed, Enabled, False, True, nil);
    end;
    Result := ApplyRequestedSelection();
    SizeLabel.Caption := SizeSummary();
  finally
    Progress.Hide();
  end;
end;

procedure SavePackSource();
var
  Folder: String;
begin
  Folder := SourcePage.Values[0];
  if (CompareText(Folder, SetupFolder) = 0) and (SavedSource <> '') and DirExists(SavedSource) then Exit;
  SaveStringToFile(ExpandConstant('{app}\component-source.txt'), UTF8Encode(Folder), False);
end;

function ValidatePacks(): String;
var
  I, Parent: Integer;
begin
  Result := '';
  if PackPage.CheckListBox.Items.Count <> GetArrayLength(Packs) then begin
    Result := '组件列表加载不完整，请返回上一步重新扫描。';
    Exit;
  end;
  for I := 0 to GetArrayLength(Packs) - 1 do begin
    Packs[I].Wanted := PackPage.Values[I];
    Parent := Packs[I].Parent;
    if Packs[I].Wanted and (Parent >= 0) and not PackPage.Values[Parent] then begin
      Result := '请先选择对应的角色：' + Packs[Parent].Title;
      Exit;
    end;
    if InstallPack(I) and (Packs[I].Source = '') then begin
      Result := '缺少可用的组件包，请返回检查资源目录：' + Packs[I].Title;
      Exit;
    end;
  end;
end;

function PackSummary(NewLine: String): String;
var
  I: Integer;
  Added, Removed: String;
begin
  Result := '';
  for I := 0 to GetArrayLength(Packs) - 1 do begin
    if InstallPack(I) then Added := Added + NewLine + '    ' + Packs[I].Title;
    if Packs[I].Installed and not Packs[I].Wanted then
      Removed := Removed + NewLine + '    ' + Packs[I].Title;
  end;
  if Added <> '' then Result := NewLine + '将安装' + Added + NewLine;
  if Removed <> '' then Result := Result + NewLine + '将移除' + Removed + NewLine;
  if Result = '' then Result := NewLine + '可选组件保持当前选择。';
  Result := NewLine + SizeLabel.Caption + NewLine + Result;
end;


procedure FinishRemovals(Commit: Boolean);
var
  I: Integer;
  Path, Backup, Folder: String;
begin
  for I := GetArrayLength(PendingRemovals) - 1 downto 0 do begin
    Path := PendingRemovals[I];
    Backup := Path + '.pgr-removing';
    if Commit then begin
      if not DeleteFile(Backup) then Log('Could not delete ' + Backup);
      Folder := ExtractFileDir(Path);
      while (CompareText(Folder, AddBackslash(WizardDirValue) + 'PGRDesktop_Data') <> 0)
        and RemoveDir(Folder) do Folder := ExtractFileDir(Folder);
    end else if not RenameFile(Backup, Path) then
      Log('Could not restore ' + Path);
  end;
  SetArrayLength(PendingRemovals, 0);
end;

procedure StageRemovals();
var
  I, J, N: Integer;
  Path: String;
begin
  for I := 0 to GetArrayLength(Packs) - 1 do
    if Packs[I].Installed and not Packs[I].Wanted then
      for J := 0 to GetArrayLength(Packs[I].Files) - 1 do begin
        Path := AddBackslash(WizardDirValue) + Packs[I].Files[J];
        if FileExists(Path) then begin
          if not RenameFile(Path, Path + '.pgr-removing') then
            RaiseException('无法移除组件，请关闭占用文件的程序后重试：' + Path);
          N := GetArrayLength(PendingRemovals);
          SetArrayLength(PendingRemovals, N + 1);
          PendingRemovals[N] := Path;
        end;
      end;
end;

procedure StageIdentity(Root, Relative: String);
var
  Name: String;
begin
  Name := ExtractFileName(Relative);
  if FileExists(Root + Relative) then Exit;
  if not FileExists(ExpandConstant('{tmp}\') + Name) then ExtractTemporaryFile(Name);
  if not FileCopy(ExpandConstant('{tmp}\') + Name, Root + Relative, False) then
    RaiseException('无法准备组件安装目录：' + Root);
end;

procedure StagePack(I: Integer; Root: String);
var
  Parent, J, Code: Integer;
  Package, Marker: String;
begin
  Package := ExpandConstant('{tmp}\') + ExtractFileName(Packs[I].Source);
  if not FileCopy(Packs[I].Source, Package, False) or (GetSHA256OfFile(Package) <> Packs[I].Hash) then
    RaiseException('资源包读取或校验失败：' + Packs[I].Title);
  Parent := Packs[I].Parent;
  if (Parent >= 0) and Packs[Parent].Installed then begin
    { A voice installer checks for the parent bundle in its temporary target. }
    Marker := Root + Packs[Parent].Marker;
    if not FileExists(AddBackslash(WizardDirValue) + Packs[Parent].Marker) or
      not ForceDirectories(ExtractFileDir(Marker)) or not SaveStringToFile(Marker, '', False) then
      RaiseException('请检查已安装角色：' + Packs[Parent].Title);
  end;
  if not Exec(Package, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR="' +
    RemoveBackslashUnlessRoot(Root) + '"', Root, SW_HIDE, ewWaitUntilTerminated, Code) or (Code <> 0) then
    RaiseException('无法解包：' + Packs[I].Title + '，错误码 ' + IntToStr(Code));
  DeleteFile(Package);
  for J := 0 to GetArrayLength(Packs[I].Files) - 1 do
    if not FileExists(Root + Packs[I].Files[J]) then
      RaiseException('资源包文件不完整：' + Packs[I].Files[J]);
end;

function PreparePacks(): String;
var
  I: Integer;
  Root, Target: String;
  Initialized: Boolean;
begin
  FinishRemovals(False);
  Result := ValidatePacks();
  if Result <> '' then Exit;
  Root := ExpandConstant('{tmp}\packs\');
  Target := AddBackslash(WizardDirValue);
  Initialized := False;
  Progress.Show();
  try
    try
      for I := 0 to GetArrayLength(Packs) - 1 do begin
        if InstallPack(I) then begin
          Progress.SetText('正在解包', Packs[I].Title);
          Progress.SetProgress(I, GetArrayLength(Packs));
          if not Initialized then begin
            if not InstallCore() and ((GetSHA256OfFile(Target + 'build-info.json') <> '{#BuildHash}') or
              (GetSHA256OfFile(Target + 'PGRDesktop_Data\character-packs.json') <> '{#CatalogHash}')) then
              RaiseException('当前主体与组件版本不匹配，请先选择“安装、升级或覆盖安装”。');
            if not ForceDirectories(Root + 'PGRDesktop_Data\Managed') then
              RaiseException('无法创建组件临时目录。');
            StageIdentity(Root, 'PGRDesktop.exe');
            StageIdentity(Root, 'build-info.json');
            StageIdentity(Root, 'PGRDesktop_Data\Managed\PGRDesktop.dll');
            StageIdentity(Root, 'PGRDesktop_Data\character-packs.json');
            Initialized := True;
          end;
          StagePack(I, Root);
        end;
      end;
      Progress.SetText('正在准备应用组件更改', '');
      StageRemovals();
    except
      Result := GetExceptionMessage();
      FinishRemovals(False);
    end;
  finally
    Progress.Hide();
  end;
end;
