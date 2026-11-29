param(
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release",

    [ValidateSet("win-x64", "win-arm64")]
    [string]$Runtime = "win-x64",

    [string]$Version = "1.0.0",

    [ValidateSet("All", "Installer", "Steam")]
    [string]$TargetMode = "All",

    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"

$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$SolutionPath = Join-Path $RepoRoot "TimeFence.sln"
$TestProjPath = Join-Path $RepoRoot "TimeFence.Core.Tests\TimeFence.Core.Tests.csproj"
$WatchdogProjPath = Join-Path $RepoRoot "TimeFence.Watchdog\TimeFence.Watchdog.csproj"
$WinUiProjPath = Join-Path $RepoRoot "TimeFence.WinUI\TimeFence.WinUI.csproj"
$StagingDir = Join-Path $PSScriptRoot "staging\$Runtime"
$WatchdogStageTemp = Join-Path $PSScriptRoot "staging\watchdog-$Runtime"
$DistDir = Join-Path $RepoRoot "dist"
$SteamStagingDir = Join-Path $DistDir "steam-staging"
$IssScriptPath = Join-Path $PSScriptRoot "TimeFence.iss"

$Platform = if ($Runtime -eq "win-arm64") { "ARM64" } else { "x64" }

Write-Host "=== TimeFence Windows Build & Packaging ===" -ForegroundColor Cyan
Write-Host "Configuration: $Configuration | Runtime: $Runtime ($Platform) | Version: $Version | Mode: $TargetMode"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET SDK (dotnet) was not found in PATH. Install .NET 8 SDK first."
}

New-Item -ItemType Directory -Force -Path $DistDir | Out-Null
if (Test-Path $StagingDir) { Remove-Item -Recurse -Force $StagingDir }
if (Test-Path $WatchdogStageTemp) { Remove-Item -Recurse -Force $WatchdogStageTemp }
New-Item -ItemType Directory -Force -Path $StagingDir | Out-Null

Write-Host "`n[1/5] Restoring NuGet packages..." -ForegroundColor Yellow
dotnet restore $SolutionPath
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

if (-not $SkipTests) {
    Write-Host "`n[2/5] Running TimeFence.Core unit tests..." -ForegroundColor Yellow
    dotnet test $TestProjPath -c $Configuration --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed." }
} else {
    Write-Host "`n[2/5] Skipping unit tests (-SkipTests)." -ForegroundColor DarkYellow
}

Write-Host "`n[3/5] Publishing self-contained TimeFence.Watchdog ($Runtime)..." -ForegroundColor Yellow
dotnet publish $WatchdogProjPath `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $WatchdogStageTemp
if ($LASTEXITCODE -ne 0) { throw "Failed to publish TimeFence.Watchdog." }

Write-Host "`n[4/5] Publishing self-contained TimeFence ($Runtime)..." -ForegroundColor Yellow
dotnet publish $WinUiProjPath `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:Platform=$Platform `
    -p:WindowsPackageType=None `
    -p:WindowsAppSDKSelfContained=true `
    -p:Version=$Version `
    -o $StagingDir
if ($LASTEXITCODE -ne 0) { throw "Failed to publish TimeFence." }

# Copy single-file self-contained Watchdog into staged app folder (overwriting non-RID copy if any)
$PublishedWatchdogExe = Join-Path $WatchdogStageTemp "TimeFence.Watchdog.exe"
if (-not (Test-Path $PublishedWatchdogExe)) {
    throw "Expected watchdog executable not found at $PublishedWatchdogExe"
}
Copy-Item -Force $PublishedWatchdogExe (Join-Path $StagingDir "TimeFence.Watchdog.exe")
Remove-Item -Recurse -Force $WatchdogStageTemp

# Ensure shared asset folders exist in staging
foreach ($folder in @("languages", "logo", "sounds")) {
    $srcAsset = Join-Path $RepoRoot $folder
    $dstAsset = Join-Path $StagingDir $folder
    if ((Test-Path $srcAsset) -and (-not (Test-Path $dstAsset))) {
        Copy-Item -Recurse -Force $srcAsset $dstAsset
    }
}

# Verify critical files before creating packages
$RequiredFiles = @(
    "TimeFence.exe",
    "TimeFence.Watchdog.exe",
    "languages\en.json",
    "logo\logo_icon.ico",
    "sounds\notification_sound.mp3"
)
foreach ($rel in $RequiredFiles) {
    $full = Join-Path $StagingDir $rel
    if (-not (Test-Path $full)) {
        throw "Verification failed: missing required staged file '$full'"
    }
}

# Build SteamPipe clean depot staging directory
if ($TargetMode -eq "All" -or $TargetMode -eq "Steam") {
    Write-Host "`n[Steam] Preparing clean SteamPipe staging folder..." -ForegroundColor Yellow
    if (Test-Path $SteamStagingDir) { Remove-Item -Recurse -Force $SteamStagingDir }
    New-Item -ItemType Directory -Force -Path $SteamStagingDir | Out-Null
    Copy-Item -Path (Join-Path $StagingDir "*") -Destination $SteamStagingDir -Recurse -Force

    # Strip debug symbols, local logs, and dev-only steam_appid overrides
    Get-ChildItem -Path $SteamStagingDir -Filter "*.pdb" -Recurse | Remove-Item -Force
    Get-ChildItem -Path $SteamStagingDir -Filter "*.log" -Recurse | Remove-Item -Force
    foreach ($devFile in @("steam_appid.txt", "steam_appid.dev.txt")) {
        $devPath = Join-Path $SteamStagingDir $devFile
        if (Test-Path $devPath) { Remove-Item -Force $devPath }
    }

    # Bundle steam_api64.dll automatically if developer placed it in steam/
    $BundledSteamDll = Join-Path $RepoRoot "steam\steam_api64.dll"
    if (Test-Path $BundledSteamDll) {
        Copy-Item -Force $BundledSteamDll (Join-Path $SteamStagingDir "steam_api64.dll")
        Write-Host "Bundled Steamworks SDK binary: steam_api64.dll" -ForegroundColor Green
    } else {
        Write-Warning "steam\steam_api64.dll not found. Optional Steamworks callbacks will remain inactive unless you place Valve's steam_api64.dll inside steam\ before packaging."
    }

    Write-Host "Steam depot staging folder ready: $SteamStagingDir" -ForegroundColor Green
}

if ($TargetMode -eq "All" -or $TargetMode -eq "Installer") {
    # Generate portable ZIP archive cleanly
    $PortableZip = Join-Path $DistDir "TimeFence-$Version-$Runtime-portable.zip"
    if (Test-Path $PortableZip) { Remove-Item -Force $PortableZip }
    Compress-Archive -Path (Join-Path $StagingDir "*") -DestinationPath $PortableZip -CompressionLevel Optimal
    Write-Host "Portable package created: $PortableZip" -ForegroundColor Green

    Write-Host "`n[5/5] Compiling Windows Setup Wizard (.exe) with Inno Setup..." -ForegroundColor Yellow
    $IsccCandidates = @(
        (Get-Command iscc -ErrorAction SilentlyContinue | ForEach-Object { $_.Source }),
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
        "${env:LOCALAPPDATA}\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path $_) }

    $IsccExe = $IsccCandidates | Select-Object -First 1
    if (-not $IsccExe) {
        Write-Warning "Inno Setup 6 (ISCC.exe) was not found. Install Inno Setup 6 (e.g. 'winget install JRSoftware.InnoSetup' or 'choco install innosetup') to build the Setup .exe."
        Write-Host "Portable archive is ready at: $PortableZip" -ForegroundColor Green
        exit 0
    }

    & $IsccExe `
        "/DMyAppVersion=$Version" `
        "/DMyRuntime=$Runtime" `
        "/DStagingDir=$StagingDir" `
        $IssScriptPath
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed." }

    $SetupExe = Join-Path $DistDir "TimeFence-Setup-$Version-$Runtime.exe"
    Write-Host "`nSUCCESS! Windows Installer created at:`n  $SetupExe" -ForegroundColor Green
}
