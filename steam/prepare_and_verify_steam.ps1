param(
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release",

    [string]$Version = "1.0.0",

    [switch]$SkipBuild,
    [switch]$SkipTests,
    [switch]$Upload,
    [string]$SteamUser = ""
)

$ErrorActionPreference = "Stop"

$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$BuildScript = Join-Path $RepoRoot "installer\build-installer.ps1"
$SteamStagingDir = Join-Path $RepoRoot "dist\steam-staging"
$SteamOutputDir = Join-Path $RepoRoot "dist\steam-output"
$AppVdfPath = Join-Path $PSScriptRoot "app_build_template.vdf"
$DepotVdfPath = Join-Path $PSScriptRoot "depot_build_win64.vdf"

Write-Host "=== TimeFence Steam Release Pre-Flight ===" -ForegroundColor Cyan

if (-not $SkipBuild) {
    $buildArgs = @(
        "-ExecutionPolicy", "Bypass",
        "-File", $BuildScript,
        "-Configuration", $Configuration,
        "-Runtime", "win-x64",
        "-Version", $Version,
        "-TargetMode", "Steam"
    )
    if ($SkipTests) { $buildArgs += "-SkipTests" }

    & powershell @buildArgs
    if ($LASTEXITCODE -ne 0) { throw "Steam build failed." }
}

if (-not (Test-Path $SteamStagingDir)) {
    throw "Steam staging directory not found at $SteamStagingDir. Run without -SkipBuild first."
}

New-Item -ItemType Directory -Force -Path $SteamOutputDir | Out-Null

# 1. Verify required executables and assets
$Required = @(
    "TimeFence.exe",
    "TimeFence.Watchdog.exe",
    "languages\en.json",
    "logo\logo_icon.ico",
    "sounds\notification_sound.mp3"
)

foreach ($rel in $Required) {
    $path = Join-Path $SteamStagingDir $rel
    if (-not (Test-Path $path)) {
        throw "Pre-flight FAILED: missing required file '$rel' in $SteamStagingDir"
    }
}

# 2. Verify no leftover forbidden/legacy/dev artifacts exist inside depot folder
$LeakedFiles = @()
$LeakedFiles += Get-ChildItem -Path $SteamStagingDir -Filter "*.pdb" -Recurse
$LeakedFiles += Get-ChildItem -Path $SteamStagingDir -Filter "*.log" -Recurse
$LeakedFiles += Get-ChildItem -Path $SteamStagingDir -Filter "ActivityBlocker*" -Recurse
$LeakedFiles += Get-ChildItem -Path $SteamStagingDir -Filter "steam_appid*.txt" -Recurse

if ($LeakedFiles.Count -gt 0) {
    $names = ($LeakedFiles | ForEach-Object { $_.FullName }) -join "`n  "
    throw "Pre-flight FAILED: forbidden or legacy files present in Steam staging:`n  $names"
}

# 3. Check optional Steamworks binary
$SteamApiDll = Join-Path $SteamStagingDir "steam_api64.dll"
if (Test-Path $SteamApiDll) {
    Write-Host "[OK] steam_api64.dll is bundled in depot root." -ForegroundColor Green
} else {
    Write-Warning "steam_api64.dll is not present. Download Steamworks SDK from partner.steamgames.com and copy redistributable_bin\win64\steam_api64.dll into steam\steam_api64.dll if you want SteamAPI_Init/Callbacks active."
}

# 4. Validate VDF configuration
$appVdfText = Get-Content -Raw -Path $AppVdfPath
$depotVdfText = Get-Content -Raw -Path $DepotVdfPath

$hasPlaceholderIds = ($appVdfText -match '"0000000"') -or ($appVdfText -match '"0000001"') -or ($depotVdfText -match '"0000001"')
if ($hasPlaceholderIds) {
    Write-Warning "Steam VDF files still contain placeholder IDs (0000000 / 0000001). Replace them in steam\app_build_template.vdf and steam\depot_build_win64.vdf with your Steamworks AppID and DepotID before uploading."
} else {
    Write-Host "[OK] Steam VDF AppID and DepotID are configured." -ForegroundColor Green
}

Write-Host "`nSteam staging pre-flight PASSED: $SteamStagingDir" -ForegroundColor Green

if ($Upload) {
    if ($hasPlaceholderIds) {
        throw "Cannot upload with placeholder AppID/DepotID in steam\*.vdf."
    }
    if ([string]::IsNullOrWhiteSpace($SteamUser)) {
        throw "Pass -SteamUser <your_steam_build_account> when using -Upload."
    }
    $steamCmd = Get-Command steamcmd -ErrorAction SilentlyContinue
    if (-not $steamCmd) {
        throw "steamcmd.exe was not found in PATH."
    }

    Write-Host "`nUploading build to SteamPipe via steamcmd..." -ForegroundColor Yellow
    & $steamCmd.Source "+login" $SteamUser "+run_app_build" $AppVdfPath "+quit"
    if ($LASTEXITCODE -ne 0) { throw "steamcmd upload failed." }
    Write-Host "SteamPipe upload completed." -ForegroundColor Green
}
