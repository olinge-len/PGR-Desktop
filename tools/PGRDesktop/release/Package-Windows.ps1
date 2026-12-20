param(
    [Parameter(Mandatory = $true)][string]$CompilerPath,
    [switch]$ReuseComponentPackages
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$build = Join-Path $project 'artifacts/win64-modular'
$info = Get-Content -LiteralPath (Join-Path $build 'build-info.json') -Raw | ConvertFrom-Json
if ($info.result -ne 'Succeeded' -or $info.target -ne 'StandaloneWindows64' -or
    $info.channel -ne 'preview' -or $info.version -notmatch '^\d+\.\d+\.\d+$' -or
    $info.author -notmatch '^[a-zA-Z0-9_-]+$') {
    throw 'Build the Windows x64 preview player before packaging.'
}

$expected = @('PGRDesktop.exe', 'UnityPlayer.dll', 'UnityCrashHandler64.exe', 'build-info.json', 'PGRDesktop_Data', 'MonoBleedingEdge')
if (Compare-Object $expected @(Get-ChildItem -LiteralPath $build -Force -Name)) {
    throw 'The player directory is incomplete or contains unexpected files.'
}

$output = Join-Path $project "artifacts/release/$($info.version)-preview-inno"
$generated = Join-Path $output 'installer-inputs'
New-Item -ItemType Directory -Path $output, $generated -Force | Out-Null
$compiler = (Resolve-Path -LiteralPath $CompilerPath).Path
$setup = 'PGR_Desktop_Setup'
$packDirectory = Join-Path $build 'PGRDesktop_Data/CharacterPacks'
$manifestPath = Join-Path $build 'PGRDesktop_Data/character-packs.json'
$manifest = Get-Content -LiteralPath $manifestPath -Encoding utf8 -Raw | ConvertFrom-Json
$componentDirectory = Join-Path $output 'components'
New-Item -ItemType Directory -Path $componentDirectory -Force | Out-Null

$entries = [ordered]@{}
function Add-Package([string]$id, [string]$displayName, [object[]]$files, [string]$dependency = '') {
    if (!$files.Count -or $entries.Contains($id)) { throw "Empty or duplicate package $id." }
    $marker = $files[0].target
    if ($id -eq 'ui_pgrpanel') { $marker = 'PGRDesktop_Data\PGRPanel\PGR Panel.exe' }
    $entries[$id] = @{ Name = $displayName; Files = $files; Marker = $marker; Dependency = $dependency }
}

$miniDockRoot = Join-Path $project 'tools/PGRDesktop/MiniDock/bin'
$miniDockFiles = @('MiniDock.exe', 'minidock_tap.dll', 'LICENSE') | ForEach-Object {
    @{ source = (Join-Path $miniDockRoot $_); target = "PGRDesktop_Data\MiniDock\$_" }
}
Add-Package 'ui_minidock' 'MiniDock 桌面 UI' $miniDockFiles

$panelRoot = Join-Path $project 'PGRPanel-修复版-20261209/PGRPanel-portable-20261122-2202'
$panelIntegration = Join-Path $PSScriptRoot '../PgrPanel/Apply-HostIntegration.ps1'
if (!$ReuseComponentPackages) {
    & $panelIntegration -PanelRoot $panelRoot
    if ($LASTEXITCODE -ne 0) { throw 'Could not prepare the PGR Panel host integration.' }
}
$panelFiles = Get-ChildItem -LiteralPath $panelRoot -Recurse -File
if ($panelFiles.Count -eq 0 -or -not (Test-Path -LiteralPath (Join-Path $panelRoot 'PGR Panel.exe'))) {
    throw 'The PGR Panel distribution is missing or incomplete.'
}
$panelPackageFiles = foreach ($file in $panelFiles) {
    $relative = [IO.Path]::GetRelativePath($panelRoot, $file.FullName).Replace('/', '\')
    @{ source = $file.FullName; target = "PGRDesktop_Data\PGRPanel\$relative" }
}
Add-Package 'ui_pgrpanel' 'PGR Panel（二创桌面 UI）' $panelPackageFiles

foreach ($character in $manifest.characters) {
    if ($character.id -cnotmatch '^[a-z0-9]+(?:-[a-z0-9]+)*$' -or $character.displayName -match '["|\r\n]') {
        throw "Invalid character component in the manifest ($($character.id))."
    }
    $bundleName = "$($character.id).bundle"
    $bundlePath = Join-Path $packDirectory $bundleName
    if ((Get-Item -LiteralPath $bundlePath).Length -ne $character.bytes) {
        throw "Invalid character bundle size ($($character.id))."
    }
    $characterId = "character_$($character.id.Replace('-', '_'))"
    Add-Package $characterId "角色 · $($character.displayName)（含普通话）" @(@{
        source = $bundlePath
        target = "PGRDesktop_Data\CharacterPacks\$bundleName"
    })
    $entries[$characterId].Skins = $character.skins -join '、'
    foreach ($voice in $character.voices) {
        if ($voice.language -cnotin @('ja', 'ca')) { throw "Unknown voice language: $($voice.language)" }
        $voiceName = "$($character.id).voice-$($voice.language).bundle"
        $voicePath = Join-Path $packDirectory $voiceName
        if ($voice.bytes -le 0 -or (Get-Item -LiteralPath $voicePath).Length -ne $voice.bytes) {
            throw "Invalid voice bundle size ($voiceName)."
        }
        $voiceId = "voice_$($character.id.Replace('-', '_'))_$($voice.language)"
        $language = if ($voice.language -eq 'ja') { '日语' } else { '粤语' }
        Add-Package $voiceId "语音 · $($character.displayName) · $language" @(@{
            source = $voicePath
            target = "PGRDesktop_Data\CharacterPacks\$voiceName"
        }) $characterId
    }
}

$componentsPath = Join-Path $generated 'core-components.iss'
$selectionPath = Join-Path $generated 'core-selection.iss'
$componentLines = @(
    '[Files]'
    'Source: "{#BuildDirectory}\*"; DestDir: "{app}"; Excludes: "PGRDesktop_Data\CharacterPacks\*,PGRDesktop_Data\MiniDock\*,PGRDesktop_Data\PGRPanel\*"; Flags: ignoreversion recursesubdirs; Check: InstallCore'
    '[UninstallDelete]'
)
$selectionLines = @(
    'procedure SaveInstalledPacks(Directory: String);'
    'var'
    '  Selection: String;'
    'begin'
    '  Directory := AddBackslash(Directory);'
    "  Selection := 'desktop,ui_native';"
)
$directories = [Collections.Generic.HashSet[string]]::new()
foreach ($id in $entries.Keys) {
    $entry = $entries[$id]
    $selectionLines += "  if FileExists(Directory + '$($entry.Marker)') then Selection := Selection + ',$id';"
    foreach ($file in $entry.Files) {
        $componentLines += 'Type: files; Name: "{{app}}\{0}"' -f $file.target
        $null = $directories.Add([IO.Path]::GetDirectoryName($file.target))
    }
}
foreach ($directory in ($directories | Sort-Object Length -Descending)) {
    $componentLines += 'Type: dirifempty; Name: "{{app}}\{0}"' -f $directory
}
$componentLines += 'Type: dirifempty; Name: "{app}\PGRDesktop_Data"'
$selectionLines += @(
    "  if not SetIniString('Installation', 'Components', Selection, Directory + 'installed-components.ini') then"
    "    RaiseException('无法保存组件记录，请检查安装目录的写入权限。');"
    'end;'
)
[IO.File]::WriteAllLines($selectionPath, [string[]]$selectionLines, [Text.UTF8Encoding]::new($true))
[IO.File]::WriteAllLines($componentsPath, [string[]]$componentLines, [Text.UTF8Encoding]::new($true))

$manifestFile = Join-Path $generated 'component-manifest.txt'
$manifestLines = [Collections.Generic.List[string]]::new()
if ($ReuseComponentPackages) { $previousManifest = Get-Content -LiteralPath $manifestFile -Encoding utf8 }
$wizardPath = Join-Path $generated 'wizard-packs.iss'
$coreBytes = (Get-ChildItem -LiteralPath $build -Recurse -File |
    Where-Object { $_.FullName -notmatch '\\PGRDesktop_Data\\(CharacterPacks|MiniDock|PGRPanel)\\' } |
    Measure-Object Length -Sum).Sum
$wizardLines = @("const CoreBytes = $coreBytes;", 'procedure LoadCatalog();', 'begin')
$readmeRows = @()
$totalPackages = 0L
$totalInstalled = 0L
function Format-Size([long]$bytes) {
    return ($bytes / 1MB).ToString('F1', [Globalization.CultureInfo]::InvariantCulture) + ' MiB'
}
$externalFiles = @('[Files]')
$index = 0
$buildHash = (Get-FileHash -LiteralPath (Join-Path $build 'build-info.json')).Hash.ToLowerInvariant()
$catalogHash = (Get-FileHash -LiteralPath $manifestPath).Hash.ToLowerInvariant()
foreach ($id in $entries.Keys) {
    $entry = $entries[$id]
    $displayName = $entry.Name
    $files = $entry.Files
    $dependencyFile = if ($entry.Dependency) { $entries[$entry.Dependency].Marker } else { '' }
    $componentOutput = Join-Path $componentDirectory $id
    New-Item -ItemType Directory -Path $componentOutput -Force | Out-Null
    $packageName = "PGR_Desktop_Component_$id"
    $fileLines = @('[Files]')
    foreach ($file in $files) {
        if (-not (Test-Path -LiteralPath $file.source -PathType Leaf)) {
            throw "Missing component payload: $($file.source)"
        }
        $targetDirectory = [IO.Path]::GetDirectoryName($file.target).Replace('/', '\')
        $fileLines += 'Source: "{0}"; DestDir: "{{app}}\{1}"; Flags: ignoreversion' -f $file.source, $targetDirectory
    }
    $filesPath = Join-Path $generated "$id-files.iss"
    [IO.File]::WriteAllLines($filesPath, [string[]]$fileLines, [Text.UTF8Encoding]::new($true))
    $arguments = @(
        '/Q'
        "/DReleaseDirectory=$componentOutput"
        "/DReleaseVersion=$($info.version)"
        "/DReleaseAuthor=$($info.author)"
        "/DComponentId=$id"
        "/DComponentName=$displayName"
        "/DComponentAppId=PGRDesktop.Component.$id"
        "/DGeneratedSelection=$selectionPath"
        "/DDependency=$dependencyFile"
        "/DBuildHash=$buildHash"
        "/DCatalogHash=$catalogHash"
        "/DGeneratedFiles=$filesPath"
        "/DInstallerName=$packageName"
        (Join-Path $PSScriptRoot 'PGRDesktop.Component.iss')
    )
    $package = Join-Path $componentOutput "$packageName.exe"
    if (!$ReuseComponentPackages) {
        Write-Host "Building $id"
        & $compiler @arguments
        if ($LASTEXITCODE -ne 0) { throw "Component installer compilation failed for $id ($LASTEXITCODE)." }
        & icacls.exe $package /setintegritylevel M | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Could not set component installer integrity for $id ($LASTEXITCODE)." }
    }
    $digest = (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash.ToLowerInvariant()
    $line = "$id|$displayName|$digest|$($entry.Marker)|$($entry.Dependency)"
    if ($ReuseComponentPackages -and $previousManifest -cnotcontains $line) {
        throw "Package $id does not match the previous manifest. Rebuild the components."
    }
    Set-Content -LiteralPath (Join-Path $componentOutput 'SHA256SUMS.txt') -Value "$digest  $packageName.exe" -Encoding ascii
    $manifestLines.Add($line)
    $parent = [array]::IndexOf(@($entries.Keys), $entry.Dependency)
    $title = $displayName.Replace("'", "''")
    $packageBytes = (Get-Item -LiteralPath $package).Length
    $installedBytes = ($files | ForEach-Object { Get-Item -LiteralPath $_.source } | Measure-Object Length -Sum).Sum
    $wizardLines += "  AddPack('$id', '$title', '$digest', '$($entry.Marker)', $parent, $packageBytes, $installedBytes);"
    $resource = $displayName
    if ($entry.Skins) { $resource += "，涂装有$($entry.Skins)" }
    $requires = if ($entry.Dependency) { $entries[$entry.Dependency].Name } else { '主体' }
    $readmeRows += '| [{0}.exe]({1}/{0}.exe) | {2} | {3} | {4} | {5} |' -f $packageName, $id, $resource,
        (Format-Size $packageBytes), (Format-Size $installedBytes), $requires
    $totalPackages += $packageBytes
    $totalInstalled += $installedBytes
    foreach ($file in $files) {
        $dest = [IO.Path]::GetDirectoryName($file.target)
        $size = (Get-Item -LiteralPath $file.source).Length
        $externalFiles += 'Source: "{{tmp}}\packs\{0}"; DestDir: "{{app}}\{1}"; ExternalSize: {2}; Flags: external ignoreversion; Check: InstallPack({3})' -f $file.target, $dest, $size, $index
        $wizardLines += "  AddPackFile($index, '$($file.target.Replace("'", "''"))');"
    }
    $index++
}

$wizardLines += 'end;'
[IO.File]::WriteAllLines($manifestFile, $manifestLines, [Text.UTF8Encoding]::new($true))
[IO.File]::WriteAllLines($wizardPath, [string[]]$wizardLines, [Text.UTF8Encoding]::new($true))
[IO.File]::AppendAllLines($componentsPath, [string[]]$externalFiles, [Text.UTF8Encoding]::new($false))
$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$icon = Join-Path $PSScriptRoot 'PGRDesktop.ico'
$payloadName = 'PGR_Desktop_Setup_Payload'
& $compiler /Q "/DBuildDirectory=$build" "/DReleaseDirectory=$generated" "/DReleaseAuthor=$($info.author)" `
    "/DReleaseVersion=$($info.version)" "/DInstallerName=$payloadName" "/DWizardCatalog=$wizardPath" "/DGeneratedComponents=$componentsPath" `
    "/DBuildHash=$buildHash" "/DCatalogHash=$catalogHash" `
    "/DGeneratedSelection=$selectionPath" (Join-Path $PSScriptRoot 'PGRDesktop.iss')
if ($LASTEXITCODE -ne 0) { throw "Core installer compilation failed ($LASTEXITCODE)." }

$payload = Join-Path $generated "$payloadName.exe"
$launcher = Join-Path $generated "$setup.exe"
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /r:System.Windows.Forms.dll `
    "/win32icon:$icon" "/resource:$payload,PGRDesktop.Setup" "/out:$launcher" (Join-Path $PSScriptRoot 'SetupLauncher.cs')
if ($LASTEXITCODE -ne 0) { throw "Core setup launcher compilation failed ($LASTEXITCODE)." }

$installerPath = Join-Path $output "$setup.exe"
Move-Item -LiteralPath $launcher -Destination $installerPath -Force
& icacls.exe $installerPath /setintegritylevel M | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Could not set installer integrity ($LASTEXITCODE)." }

$mainDigest = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Value "$mainDigest  $($setup).exe" -Encoding ascii
$installer = Get-Item -LiteralPath $installerPath
$readme = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Components.template.md') -Raw -Encoding utf8
$readme = $readme.Replace('@version@', $info.version).Replace('@setup@', (Format-Size $installer.Length)).
    Replace('@core@', (Format-Size $coreBytes)).Replace('@packages@', (Format-Size $totalPackages)).
    Replace('@installed@', (Format-Size $totalInstalled)).Replace('@total@', (Format-Size ($coreBytes + $totalInstalled))).
    Replace('@rows@', ($readmeRows -join [Environment]::NewLine))
[IO.File]::WriteAllText((Join-Path $componentDirectory 'README.md'), $readme, [Text.UTF8Encoding]::new($false))
Write-Output "Core installer: $($installer.FullName) ($([math]::Round($installer.Length / 1MB, 1)) MB)"
Write-Output "Separate component packages: $((Get-ChildItem -LiteralPath $componentDirectory -Recurse -Filter '*.exe').Count)"
