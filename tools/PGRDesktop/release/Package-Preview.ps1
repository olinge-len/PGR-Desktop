param(
    [Parameter(Mandatory = $true)][string]$CompilerPath,
    [Parameter(Mandatory = $true)][string]$UiExtensionPath
)

$ErrorActionPreference = 'Stop'
$workspace = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$buildDirectory = Join-Path $workspace 'artifacts/win64'
$metadata = Get-Content -LiteralPath (Join-Path $buildDirectory 'build-info.json') -Raw | ConvertFrom-Json
if ($metadata.result -ne 'Succeeded' -or $metadata.target -ne 'StandaloneWindows64' -or
    $metadata.channel -ne 'preview' -or $metadata.version -notmatch '^\d+\.\d+\.\d+$' -or
    $metadata.author -notmatch '^[a-zA-Z0-9_-]+$') {
    throw 'Build the Windows x64 preview player before packaging.'
}
$compiler = (Resolve-Path -LiteralPath $CompilerPath).Path
$uiExtension = (Resolve-Path -LiteralPath $UiExtensionPath).Path
$expectedFiles = @('PGRDesktop.exe', 'UnityPlayer.dll', 'UnityCrashHandler64.exe', 'build-info.json', 'PGRDesktop_Data', 'MonoBleedingEdge')
if (Compare-Object $expectedFiles @(Get-ChildItem -LiteralPath $buildDirectory -Force -Name)) {
    throw 'The player output contains unexpected files or is incomplete.'
}
$releaseDirectory = Join-Path $workspace "artifacts/release/$($metadata.version)-preview"
$intermediateDirectory = Join-Path $workspace "artifacts/verify/wix-$($metadata.version)-preview"
$setupName = 'PGR_Desktop_Community'
New-Item -ItemType Directory -Path $releaseDirectory, $intermediateDirectory -Force | Out-Null
$installerPath = Join-Path $releaseDirectory "$setupName.msi"
$arguments = @(
    'build'
    '-arch', 'x64'
    '-culture', 'zh-CN'
    '-ext', $uiExtension
    '-d', "BuildDirectory=$buildDirectory"
    '-d', "ReleaseVersion=$($metadata.version)"
    '-d', "ReleaseAuthor=$($metadata.author)"
    '-d', "IconPath=$(Join-Path $PSScriptRoot 'PGRDesktop.ico')"
    '-d', "ReleaseSource=$PSScriptRoot"
    '-out', $installerPath
    '-intermediatefolder', $intermediateDirectory
    '-pdbtype', 'none'
    (Join-Path $PSScriptRoot 'PGRDesktop.wxs')
)
$startInfo = [System.Diagnostics.ProcessStartInfo]::new($compiler)
$startInfo.UseShellExecute = $false
# WiX's native cabinet compressor creates scratch files through the Windows temp APIs.
$startInfo.Environment['TEMP'] = $intermediateDirectory
$startInfo.Environment['TMP'] = $intermediateDirectory
foreach ($argument in $arguments) {
    $startInfo.ArgumentList.Add($argument)
}
$process = [System.Diagnostics.Process]::Start($startInfo)
try {
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) {
        throw "WiX compilation failed ($($process.ExitCode))."
    }
} finally {
    $process.Dispose()
}
$installer = Get-Item -LiteralPath $installerPath
$checksum = (Get-FileHash -LiteralPath $installer.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath (Join-Path $releaseDirectory 'SHA256SUMS.txt') -Value "$checksum  $($installer.Name)" -Encoding ascii
$installer
