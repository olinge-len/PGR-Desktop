param(
    [Parameter(Mandatory = $true)]
    [string]$PanelRoot
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$patchCommand = Join-Path $env:ProgramFiles 'Git/usr/bin/patch.exe'
$panelDirectory = (Resolve-Path -LiteralPath $PanelRoot).Path
$archive = Join-Path $panelDirectory 'resources/app.asar'
if (!(Test-Path -LiteralPath $archive)) { throw "Missing Panel archive: $archive" }
if (!(Test-Path -LiteralPath $patchCommand)) { throw "Missing patch utility: $patchCommand" }

$workDirectory = Join-Path $project 'artifacts/pgrpanel-host-cache'
$appDirectory = Join-Path $workDirectory 'app'
$stagedArchive = Join-Path $workDirectory 'app.asar'
New-Item -ItemType Directory -Path $workDirectory -Force | Out-Null
$asar = @('--yes', '--prefer-offline', '--package=@electron/asar@4.3.4', 'asar')
$patches = [ordered]@{
    'host-integration.patch' = 'PGR Desktop reparents this BrowserWindow'
    'layout-integration.patch' = 'PGR Desktop embedded host integration v2'
    'embedded-window.patch' = 'PGR Desktop embedded host integration v3'
}
if (!(Test-Path -LiteralPath $patchCommand)) { throw "Missing patch utility: $patchCommand" }
New-Item -ItemType Directory -Path $appDirectory -Force | Out-Null
& npx.cmd @asar extract $archive $appDirectory
if ($LASTEXITCODE -ne 0) { throw 'Could not extract the Panel archive.' }
Push-Location $appDirectory
try {
    foreach ($name in $patches.Keys) {
        if (Select-String -LiteralPath 'electron/main.cjs' -SimpleMatch $patches[$name] -Quiet) { continue }
        & $patchCommand --batch --no-backup-if-mismatch -p1 -i (Join-Path $PSScriptRoot $name)
        if ($LASTEXITCODE -ne 0) { throw "Could not apply $name to PGR Panel." }
    }
    $mainProcess = Join-Path $appDirectory 'electron/main.cjs'
    $mainSource = [IO.File]::ReadAllText($mainProcess)
    $hostIgnore = '  win.setIgnoreMouseEvents(!PGR_DESKTOP_HOST, { forward: true });'
    $initialIgnore = '  win.setIgnoreMouseEvents(true, { forward: true });'
    if ($mainSource.Contains($initialIgnore) -and !$mainSource.Contains($hostIgnore)) {
        $firstIgnore = $mainSource.IndexOf($initialIgnore, [StringComparison]::Ordinal)
        $mainSource = $mainSource.Substring(0, $firstIgnore) + $hostIgnore +
            $mainSource.Substring($firstIgnore + $initialIgnore.Length)
        [IO.File]::WriteAllText($mainProcess, $mainSource, [Text.UTF8Encoding]::new($false))
    }
    if (!$mainSource.Contains($hostIgnore)) {
        throw 'Could not enable pointer input for the PGR Panel embedded host.'
    }
    $hostReady = '    if (!PGR_DESKTOP_HOST) return win.show();'
    $hostReadyVisible = '    if (PGR_DESKTOP_HOST) win.showInactive(); else return win.show();'
    if ($mainSource.Contains($hostReady) -and !$mainSource.Contains($hostReadyVisible)) {
        $mainSource = $mainSource.Replace($hostReady, $hostReadyVisible)
        [IO.File]::WriteAllText($mainProcess, $mainSource, [Text.UTF8Encoding]::new($false))
    }
    if (!$mainSource.Contains($hostReadyVisible)) {
        throw 'Could not make the PGR Panel host window visible after ready-to-show.'
    }
    $hostOpenMarker = '// PGR Desktop embedded host integration v4. Open the Panel surface inside the host.'
    if (!$mainSource.Contains($hostOpenMarker)) {
        $readyHandler = '  win.once("ready-to-show", () => {'
        if (!$mainSource.Contains($readyHandler)) {
            throw 'Could not find the PGR Panel ready-to-show handler.'
        }
        $hostOpen = @"
  $hostOpenMarker
  if (PGR_DESKTOP_HOST) {
    win.webContents.once("did-finish-load", () => {
      setTimeout(() => {
        win.webContents.executeJavaScript("document.querySelector('.dock')?.click();").catch(() => {});
      }, 120);
    });
  }

"@
        $mainSource = $mainSource.Replace($readyHandler, $hostOpen + $readyHandler)
        [IO.File]::WriteAllText($mainProcess, $mainSource, [Text.UTF8Encoding]::new($false))
    }
    & node.exe --check 'electron/main.cjs'
    if ($LASTEXITCODE -ne 0) { throw 'Invalid Panel main process script.' }
} finally {
    Pop-Location
}
& npx.cmd @asar pack $appDirectory $stagedArchive
if ($LASTEXITCODE -ne 0) { throw 'Could not repackage the Panel archive.' }
Copy-Item -LiteralPath $stagedArchive -Destination $archive -Force
