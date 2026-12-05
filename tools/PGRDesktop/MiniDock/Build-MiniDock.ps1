param([string]$Toolchain = 'D:\mingw64\bin')

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$archive = Join-Path $PSScriptRoot 'MiniDock-2.9.2-source.zip'
$digest = '9eb2ebf938e8aa1b2c44b4a8f5742df4c8e71b838fb7ad393fd9f7c937a94ad9'
if ((Get-FileHash -LiteralPath $archive).Hash -ne $digest) { throw 'Unexpected MiniDock source archive.' }

$work = Join-Path $repo 'artifacts/minidock-source'
New-Item -ItemType Directory -Force $work | Out-Null
tar.exe -xf $archive -C $work
if ($LASTEXITCODE) { throw 'Could not extract MiniDock source.' }
$source = Join-Path $work 'MiniDock-2.9.2'
$patch = Join-Path $PSScriptRoot 'pgr-integration.patch'
git -C $repo -c core.autocrlf=false apply --directory=artifacts/minidock-source/MiniDock-2.9.2 --ignore-space-change --whitespace=nowarn $patch
if ($LASTEXITCODE -or !(Select-String -LiteralPath (Join-Path $source 'minidock.c') -Pattern 'static void StopPgrDock' -Quiet)) {
    throw 'Could not apply the PGR integration patch.'
}
Push-Location $source
try {
    $savedPath = $env:Path
    $env:Path = "$Toolchain;$savedPath"
    try {
        cmd.exe /d /c build.bat
        if ($LASTEXITCODE -or !(Test-Path -LiteralPath 'minidock_tap.dll')) { throw 'MiniDock compilation failed.' }
    } finally {
        $env:Path = $savedPath
    }
    $bin = Join-Path $PSScriptRoot 'bin'
    New-Item -ItemType Directory -Force $bin | Out-Null
    Copy-Item -LiteralPath 'MiniDock.exe','minidock_tap.dll' -Destination $bin -Force
    Copy-Item -LiteralPath 'LICENSE' -Destination $bin -Force
} finally {
    Pop-Location
}
