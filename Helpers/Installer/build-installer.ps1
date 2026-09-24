<#
.SYNOPSIS
    Packs a Unity Windows build of Bullet Hero into a setup exe with Inno Setup 7.

.DESCRIPTION
    Builds land in different folders and every one is named after its version
    ("BH WIN_FREE_Release gv0.16.2"), so the build is located rather than configured:

      -Source <folder or exe>   take exactly this build
      -Auto                     take the newest build found, no dialog
      (neither)                 open a file dialog on "Bullet Hero.exe", already pointed at the
                                newest build found - Enter accepts it, or browse anywhere else

    The search looks for "Bullet Hero.exe" with a "Bullet Hero_Data" beside it, a few levels deep, in
    the repo's Build folder, Desktop, Downloads, Documents, every -SearchRoot and every path in the
    BH_BUILD_ROOTS environment variable (separated by ';').

    The version comes from "gv<x.y.z>" in the folder name; -Version overrides it, and without either
    the script asks. The exe itself carries the UNITY version, not the game's, so it cannot answer.

.EXAMPLE
    .\build-installer.ps1
.EXAMPLE
    .\build-installer.ps1 -Auto -SearchRoot D:\Builds
.EXAMPLE
    .\build-installer.ps1 -Source "E:\tmp\BH WIN_FREE_Release gv0.16.2" -OutputDir E:\Release
#>
[CmdletBinding()]
param(
    [string]   $Source,
    [switch]   $Auto,
    [string[]] $SearchRoot = @(),
    [string]   $Version,
    [string]   $OutputDir,
    [string]   $Iscc,
    [int]      $SearchDepth = 4
)

$ErrorActionPreference = 'Stop'

$ExeName  = 'Bullet Hero.exe'
$DataName = 'Bullet Hero_Data'
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$IssPath  = Join-Path $PSScriptRoot 'BulletHero.iss'
if (-not $OutputDir) { $OutputDir = Join-Path $RepoRoot 'Build\Installer' }

# A file dialog needs a single-threaded apartment; pwsh can start without one.
if ([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA' -and -not $Source -and -not $Auto) {
    $forward = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-File', $PSCommandPath)
    foreach ($p in $PSBoundParameters.GetEnumerator()) {
        if ($p.Value -is [switch]) { if ($p.Value) { $forward += "-$($p.Key)" } }
        elseif ($p.Value -is [array]) { $forward += "-$($p.Key)"; $forward += ($p.Value -join ',') }
        else { $forward += "-$($p.Key)"; $forward += "$($p.Value)" }
    }
    & powershell.exe @forward
    exit $LASTEXITCODE
}

function Test-BuildFolder([string] $dir) {
    (Test-Path -LiteralPath (Join-Path $dir $ExeName) -PathType Leaf) -and
    (Test-Path -LiteralPath (Join-Path $dir $DataName) -PathType Container)
}

function Find-Builds {
    $roots = @(
        (Join-Path $RepoRoot 'Build'),
        [Environment]::GetFolderPath('Desktop'),
        (Join-Path $env:USERPROFILE 'Downloads'),
        [Environment]::GetFolderPath('MyDocuments')
    ) + $SearchRoot
    if ($env:BH_BUILD_ROOTS) { $roots += $env:BH_BUILD_ROOTS -split ';' }

    $roots | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Container) } |
        Select-Object -Unique |
        ForEach-Object {
            Get-ChildItem -LiteralPath $_ -Filter $ExeName -File -Recurse -Depth $SearchDepth -ErrorAction SilentlyContinue
        } |
        Where-Object { Test-BuildFolder $_.DirectoryName } |
        Sort-Object FullName -Unique |
        Sort-Object LastWriteTime -Descending
}

function Select-BuildExe([string] $initialDir) {
    Add-Type -AssemblyName System.Windows.Forms
    $dialog = New-Object System.Windows.Forms.OpenFileDialog
    $dialog.Title = "Pick the build to pack - its $ExeName"
    $dialog.Filter = "$ExeName|$ExeName|Executables (*.exe)|*.exe"
    $dialog.FileName = $ExeName
    if ($initialDir) { $dialog.InitialDirectory = $initialDir }
    if ($dialog.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { return $null }
    $dialog.FileName
}

# --- 1. The build -----------------------------------------------------------------------------

if ($Source) {
    $buildDir = if (Test-Path -LiteralPath $Source -PathType Leaf) { Split-Path -Parent $Source } else { $Source }
} else {
    Write-Host 'Searching for builds...'
    $found = @(Find-Builds)
    foreach ($b in $found | Select-Object -First 5) {
        Write-Host ("  {0:yyyy-MM-dd HH:mm}  {1}" -f $b.LastWriteTime, $b.DirectoryName)
    }
    if ($found.Count -eq 0) { Write-Host '  nothing found' }

    if ($Auto) {
        if ($found.Count -eq 0) { throw 'No build found. Pass -Source, -SearchRoot or set BH_BUILD_ROOTS.' }
        $buildDir = $found[0].DirectoryName
    } else {
        $initial = if ($found.Count -gt 0) { $found[0].DirectoryName } else { Join-Path $RepoRoot 'Build' }
        $picked = Select-BuildExe $initial
        if (-not $picked) { Write-Host 'Cancelled.'; exit 1 }
        $buildDir = Split-Path -Parent $picked
    }
}

$buildDir = (Resolve-Path -LiteralPath $buildDir).Path
if (-not (Test-BuildFolder $buildDir)) {
    throw "'$buildDir' is not a Bullet Hero build: expected '$ExeName' and '$DataName' in it."
}
$folderName = Split-Path -Leaf $buildDir
Write-Host "Build:   $buildDir"

# --- 2. Version and profile -------------------------------------------------------------------

if (-not $Version) {
    if ($folderName -match 'gv(\d+(?:\.\d+){1,3})') { $Version = $Matches[1] }
    else { $Version = Read-Host "No 'gv<version>' in '$folderName'. Version (e.g. 0.16.2)" }
}
if ($Version -notmatch '^\d+(\.\d+){1,3}$') { throw "Version '$Version' is not numeric x.y.z." }
Write-Host "Version: $Version"

$buildProfile = if ($folderName -match '^BH (\S+) gv') { $Matches[1] } else { $null }
if ($buildProfile) { Write-Host "Profile: $buildProfile" }
if ($buildProfile -and $buildProfile -notmatch '^WIN_FREE_') {
    Write-Warning "'$buildProfile' is not a WIN_FREE build. A store build expects its own client (Steam, VK Play) to be running."
    if ((Read-Host 'Pack it anyway? [y/N]') -notmatch '^[yY]') { exit 1 }
}
$outputName = "BulletHero-Setup-$Version"
if ($buildProfile -and $buildProfile -ne 'WIN_FREE_Release') { $outputName += "-$buildProfile" }

# --- 3. Inno Setup ----------------------------------------------------------------------------

if (-not $Iscc) {
    $candidates = @(
        "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe"
    )
    $Iscc = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $Iscc) { $Iscc = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source }
    if (-not $Iscc) { throw 'ISCC.exe (Inno Setup 7) not found. Pass -Iscc <path>.' }
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$isccArgs = @(
    "/DSourceDir=$buildDir",
    "/DAppVersion=$Version",
    "/DOutputDir=$OutputDir",
    "/DOutputName=$outputName"
)
$icon = Join-Path $PSScriptRoot 'icon.ico'
if (Test-Path -LiteralPath $icon) { $isccArgs += "/DSetupIcon=$icon" }

& $Iscc @isccArgs $IssPath
if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit code $LASTEXITCODE." }

$result = Join-Path $OutputDir "$outputName.exe"
Write-Host ''
Write-Host "Done: $result" -ForegroundColor Green
