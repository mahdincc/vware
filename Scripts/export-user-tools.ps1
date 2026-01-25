<#
.SYNOPSIS
    Exports VWare user-facing tools and scripts to VWare-User distribution repository.

.DESCRIPTION
    This script ensures VWare-User repository stays in sync with the main VWare monorepo.

    RULE: All real functionality must live in the main VWare monorepo.
          VWare-User is ONLY a distribution mirror/copy for end users.

    This script:
    1. Copies diagnose.ps1 from main VWare to VWare-User/scripts/
    2. Optionally copies built executables
    3. Validates no unique functionality exists in VWare-User

.PARAMETER VWareUserPath
    Path to VWare-User repository. Default: sibling directory ../VWare-User

.PARAMETER SkipValidation
    Skip validation that VWare-User has no unique functionality

.PARAMETER CI
    Run in CI mode (minimal output, strict error handling)

.EXAMPLE
    .\Scripts\export-user-tools.ps1

.EXAMPLE
    .\Scripts\export-user-tools.ps1 -VWareUserPath "C:\repos\VWare-User"

.NOTES
    SOURCE OF TRUTH: Main VWare monorepo
    VWare-User is a distribution mirror only - never add unique functionality there.
#>

param(
    [string]$VWareUserPath,
    [switch]$SkipValidation,
    [switch]$CopyBuiltExecutables,
    [switch]$CI
)

$ErrorActionPreference = 'Stop'

# CI mode - minimal output
if ($CI) {
    $SkipValidation = $true
}

# Determine paths
$ScriptDir = $PSScriptRoot
$VWareRoot = Split-Path $ScriptDir -Parent

if (-not $VWareUserPath) {
    # Default: sibling directory
    $VWareUserPath = Join-Path (Split-Path $VWareRoot -Parent) "VWare-User"
}

Write-Host "============================================" -ForegroundColor Cyan
Write-Host "  VWare -> VWare-User Export Script" -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "Source (VWare):     $VWareRoot"
Write-Host "Target (VWare-User): $VWareUserPath"
Write-Host ""

# Validate paths
if (-not (Test-Path $VWareRoot)) {
    Write-Error "VWare root not found: $VWareRoot"
    exit 1
}

if (-not (Test-Path $VWareUserPath)) {
    Write-Error "VWare-User not found: $VWareUserPath"
    Write-Host "Expected VWare-User to be at: $VWareUserPath" -ForegroundColor Yellow
    Write-Host "Use -VWareUserPath to specify a different location." -ForegroundColor Yellow
    exit 1
}

# Track what we export
$ExportedFiles = @()
$SkippedFiles = @()

# === Export diagnose.ps1 ===
Write-Host "Exporting diagnose.ps1..." -ForegroundColor Yellow

$SourceDiagnose = Join-Path $VWareRoot "Scripts\diagnose.ps1"
$TargetDiagnose = Join-Path $VWareUserPath "scripts\diagnose.ps1"

if (Test-Path $SourceDiagnose) {
    # Ensure target directory exists
    $TargetDir = Split-Path $TargetDiagnose -Parent
    if (-not (Test-Path $TargetDir)) {
        New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
    }

    Copy-Item -Path $SourceDiagnose -Destination $TargetDiagnose -Force
    $ExportedFiles += "scripts/diagnose.ps1"
    Write-Host "  [OK] diagnose.ps1" -ForegroundColor Green
}
else {
    Write-Host "  [SKIP] diagnose.ps1 not found in source" -ForegroundColor Yellow
    $SkippedFiles += "diagnose.ps1"
}

# === Export VWare.Diagnostics shared library (source code) ===
Write-Host ""
Write-Host "Exporting VWare.Diagnostics shared library..." -ForegroundColor Yellow

$SourceDiagnosticsDir = Join-Path $VWareRoot "Shared\VWare.Diagnostics"
$TargetDiagnosticsDir = Join-Path $VWareUserPath "shared\VWare.Diagnostics"

if (Test-Path $SourceDiagnosticsDir) {
    # Create target directory
    if (-not (Test-Path $TargetDiagnosticsDir)) {
        New-Item -ItemType Directory -Path $TargetDiagnosticsDir -Force | Out-Null
    }

    # Copy all .cs files and .csproj
    $FilesToCopy = Get-ChildItem -Path $SourceDiagnosticsDir -Recurse -Include "*.cs", "*.csproj" |
        Where-Object { $_.FullName -notmatch "\\obj\\" -and $_.FullName -notmatch "\\bin\\" }

    foreach ($File in $FilesToCopy) {
        $RelativePath = $File.FullName.Substring($SourceDiagnosticsDir.Length + 1)
        $TargetPath = Join-Path $TargetDiagnosticsDir $RelativePath
        $TargetFileDir = Split-Path $TargetPath -Parent

        if (-not (Test-Path $TargetFileDir)) {
            New-Item -ItemType Directory -Path $TargetFileDir -Force | Out-Null
        }

        Copy-Item -Path $File.FullName -Destination $TargetPath -Force
        $ExportedFiles += "shared/VWare.Diagnostics/$RelativePath"
        Write-Host "  [OK] VWare.Diagnostics/$RelativePath" -ForegroundColor Green
    }
}
else {
    Write-Host "  [SKIP] VWare.Diagnostics not found" -ForegroundColor Yellow
    $SkippedFiles += "VWare.Diagnostics"
}

# === Optionally export built executables ===
if ($CopyBuiltExecutables) {
    Write-Host ""
    Write-Host "Exporting built executables..." -ForegroundColor Yellow

    # Crawler Service
    $CrawlerExe = Join-Path $VWareRoot "Client\VWare.Crawler.Service\bin\Release\net9.0\win-x64\publish\*"
    $CrawlerTarget = Join-Path $VWareUserPath "tools\crawler-lite\dist"

    if (Test-Path (Join-Path $VWareRoot "Client\VWare.Crawler.Service\bin\Release\net9.0\win-x64\publish")) {
        if (-not (Test-Path $CrawlerTarget)) {
            New-Item -ItemType Directory -Path $CrawlerTarget -Force | Out-Null
        }
        Copy-Item -Path $CrawlerExe -Destination $CrawlerTarget -Recurse -Force
        $ExportedFiles += "tools/crawler-lite/dist/*"
        Write-Host "  [OK] Crawler Service executables" -ForegroundColor Green
    }
    else {
        Write-Host "  [SKIP] Crawler Service not built (run: dotnet publish -c Release)" -ForegroundColor Yellow
    }

    # Calculator Service
    $CalculatorExe = Join-Path $VWareRoot "Client\VWare.Calculator.Service\bin\Release\net9.0\win-x64\publish\*"
    $CalculatorTarget = Join-Path $VWareUserPath "tools\calculator-lite\build"

    if (Test-Path (Join-Path $VWareRoot "Client\VWare.Calculator.Service\bin\Release\net9.0\win-x64\publish")) {
        if (-not (Test-Path $CalculatorTarget)) {
            New-Item -ItemType Directory -Path $CalculatorTarget -Force | Out-Null
        }
        Copy-Item -Path $CalculatorExe -Destination $CalculatorTarget -Recurse -Force
        $ExportedFiles += "tools/calculator-lite/build/*"
        Write-Host "  [OK] Calculator Service executables" -ForegroundColor Green
    }
    else {
        Write-Host "  [SKIP] Calculator Service not built (run: dotnet publish -c Release)" -ForegroundColor Yellow
    }
}

# === Validation: Check VWare-User has no unique functionality ===
if (-not $SkipValidation) {
    Write-Host ""
    Write-Host "Validating VWare-User has no unique functionality..." -ForegroundColor Yellow

    $Warnings = @()

    # Check for HealthService files that should come from VWare.Diagnostics
    $HealthServiceFiles = Get-ChildItem -Path $VWareUserPath -Recurse -Filter "HealthService.cs" -ErrorAction SilentlyContinue

    if ($HealthServiceFiles.Count -gt 0) {
        $Warnings += "Found HealthService.cs files in VWare-User. Consider migrating to VWare.Diagnostics:"
        foreach ($f in $HealthServiceFiles) {
            $RelPath = $f.FullName.Substring($VWareUserPath.Length + 1)
            $Warnings += "  - $RelPath"
        }
    }

    # Check for diagnose.ps1 modifications (compare hash)
    if ((Test-Path $SourceDiagnose) -and (Test-Path $TargetDiagnose)) {
        $SourceHash = (Get-FileHash $SourceDiagnose -Algorithm SHA256).Hash
        $TargetHash = (Get-FileHash $TargetDiagnose -Algorithm SHA256).Hash

        if ($SourceHash -ne $TargetHash) {
            $Warnings += "diagnose.ps1 in VWare-User differs from source! Was just overwritten."
        }
    }

    if ($Warnings.Count -gt 0) {
        Write-Host ""
        Write-Host "WARNINGS:" -ForegroundColor Yellow
        foreach ($w in $Warnings) {
            Write-Host "  $w" -ForegroundColor Yellow
        }
        Write-Host ""
        Write-Host "NOTE: These warnings indicate potential drift. VWare is the source of truth." -ForegroundColor Yellow
    }
    else {
        Write-Host "  [OK] No drift detected" -ForegroundColor Green
    }
}

# === Summary ===
Write-Host ""
Write-Host "============================================" -ForegroundColor Cyan
Write-Host "  Export Summary" -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "Exported files: $($ExportedFiles.Count)" -ForegroundColor Green

if ($ExportedFiles.Count -gt 0) {
    foreach ($f in $ExportedFiles) {
        Write-Host "  + $f" -ForegroundColor Green
    }
}

if ($SkippedFiles.Count -gt 0) {
    Write-Host ""
    Write-Host "Skipped files: $($SkippedFiles.Count)" -ForegroundColor Yellow
    foreach ($f in $SkippedFiles) {
        Write-Host "  - $f" -ForegroundColor Yellow
    }
}

Write-Host ""
Write-Host "REMINDER: VWare is the source of truth." -ForegroundColor Cyan
Write-Host "          VWare-User is a distribution mirror only." -ForegroundColor Cyan
Write-Host ""

# Exit with success
exit 0
