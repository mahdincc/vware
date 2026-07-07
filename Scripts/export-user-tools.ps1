<#
.SYNOPSIS
    Exports VWare user-facing tools and scripts to VWare-User distribution repository.

.DESCRIPTION
    This script ensures VWare-User repository stays in sync with the main VWare monorepo.

    RULE: All real functionality must live in the main VWare monorepo.
          VWare-User is ONLY a distribution mirror/copy for end users.

    This script:
    1. Copies diagnose.ps1 from main VWare to VWare-User/scripts/
    2. Copies vware-ui.ps1 from main VWare to VWare-User/scripts/
    3. Copies VWare.Diagnostics shared library
    4. Copies Presentation/index.html to VWare-User/presentation/
    5. Optionally copies built executables
    6. Validates no unique functionality exists in VWare-User

    EXIT CODES:
      0  - Success
      10 - Prerequisite missing (source/target paths not found)
      20 - Copy/export failure
      30 - Unexpected files in target (validation failure)

.PARAMETER VWareUserPath
    Path to VWare-User repository. Default: sibling directory ../VWare-User

.PARAMETER SkipValidation
    Skip validation that VWare-User has no unique functionality

.PARAMETER CI
    Run in CI mode (minimal output, strict error handling)

.PARAMETER AllowedPaths
    Comma-separated list of path prefixes allowed to change in VWare-User.
    Used in CI to validate only expected paths are modified.

.EXAMPLE
    .\Scripts\export-user-tools.ps1

.EXAMPLE
    .\Scripts\export-user-tools.ps1 -VWareUserPath "C:\repos\VWare-User" -CI

.NOTES
    SOURCE OF TRUTH: Main VWare monorepo
    VWare-User is a distribution mirror only - never add unique functionality there.
#>

param(
    [string]$VWareUserPath,
    [switch]$SkipValidation,
    [switch]$CopyBuiltExecutables,
    [switch]$CI,
    [string]$AllowedPaths = "scripts/,shared/,presentation/,README.md"
)

# Exit codes
$EXIT_SUCCESS = 0
$EXIT_PREREQ_MISSING = 10
$EXIT_COPY_FAILURE = 20
$EXIT_VALIDATION_FAILURE = 30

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

# Validate paths (EXIT_PREREQ_MISSING = 10)
if (-not (Test-Path $VWareRoot)) {
    Write-Error "VWare root not found: $VWareRoot"
    exit $EXIT_PREREQ_MISSING
}

if (-not (Test-Path $VWareUserPath)) {
    Write-Error "VWare-User not found: $VWareUserPath"
    Write-Host "Expected VWare-User to be at: $VWareUserPath" -ForegroundColor Yellow
    Write-Host "Use -VWareUserPath to specify a different location." -ForegroundColor Yellow
    exit $EXIT_PREREQ_MISSING
}

# Track what we export
$ExportedFiles = @()
$SkippedFiles = @()
$CopyErrors = @()

# === Export diagnose.ps1 ===
Write-Host "Exporting diagnose.ps1..." -ForegroundColor Yellow

$SourceDiagnose = Join-Path $VWareRoot "Scripts\diagnose.ps1"
$TargetDiagnose = Join-Path $VWareUserPath "scripts\diagnose.ps1"

if (Test-Path $SourceDiagnose) {
    try {
        # Ensure target directory exists
        $TargetDir = Split-Path $TargetDiagnose -Parent
        if (-not (Test-Path $TargetDir)) {
            New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
        }

        Copy-Item -Path $SourceDiagnose -Destination $TargetDiagnose -Force
        $ExportedFiles += "scripts/diagnose.ps1"
        Write-Host "  [OK] diagnose.ps1" -ForegroundColor Green
    }
    catch {
        $CopyErrors += "diagnose.ps1: $_"
        Write-Host "  [FAIL] diagnose.ps1: $_" -ForegroundColor Red
    }
}
else {
    Write-Host "  [SKIP] diagnose.ps1 not found in source" -ForegroundColor Yellow
    $SkippedFiles += "diagnose.ps1"
}

# === Export vware-ui.ps1 ===
Write-Host ""
Write-Host "Exporting vware-ui.ps1..." -ForegroundColor Yellow

$SourceVWareUI = Join-Path $VWareRoot "Scripts\vware-ui.ps1"
$TargetVWareUI = Join-Path $VWareUserPath "scripts\vware-ui.ps1"

if (Test-Path $SourceVWareUI) {
    try {
        # Ensure target directory exists
        $TargetDir = Split-Path $TargetVWareUI -Parent
        if (-not (Test-Path $TargetDir)) {
            New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
        }

        Copy-Item -Path $SourceVWareUI -Destination $TargetVWareUI -Force
        $ExportedFiles += "scripts/vware-ui.ps1"
        Write-Host "  [OK] vware-ui.ps1" -ForegroundColor Green
    }
    catch {
        $CopyErrors += "vware-ui.ps1: $_"
        Write-Host "  [FAIL] vware-ui.ps1: $_" -ForegroundColor Red
    }
}
else {
    Write-Host "  [SKIP] vware-ui.ps1 not found in source" -ForegroundColor Yellow
    $SkippedFiles += "vware-ui.ps1"
}

# === Export VWare.Diagnostics shared library (source code) ===
Write-Host ""
Write-Host "Exporting VWare.Diagnostics shared library..." -ForegroundColor Yellow

$SourceDiagnosticsDir = Join-Path $VWareRoot "Shared\VWare.Diagnostics"
$TargetDiagnosticsDir = Join-Path $VWareUserPath "shared\VWare.Diagnostics"

if (Test-Path $SourceDiagnosticsDir) {
    try {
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
    catch {
        $CopyErrors += "VWare.Diagnostics: $_"
        Write-Host "  [FAIL] VWare.Diagnostics: $_" -ForegroundColor Red
    }
}
else {
    Write-Host "  [SKIP] VWare.Diagnostics not found" -ForegroundColor Yellow
    $SkippedFiles += "VWare.Diagnostics"
}

# === Export Presentation/index.html (Help Desk UI) ===
Write-Host ""
Write-Host "Exporting Presentation/index.html..." -ForegroundColor Yellow

$SourceIndexHtml = Join-Path $VWareRoot "Presentation\index.html"
$TargetIndexHtml = Join-Path $VWareUserPath "presentation\index.html"

if (Test-Path $SourceIndexHtml) {
    try {
        # Ensure target directory exists
        $TargetDir = Split-Path $TargetIndexHtml -Parent
        if (-not (Test-Path $TargetDir)) {
            New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
        }

        Copy-Item -Path $SourceIndexHtml -Destination $TargetIndexHtml -Force
        $ExportedFiles += "presentation/index.html"
        Write-Host "  [OK] index.html" -ForegroundColor Green
    }
    catch {
        $CopyErrors += "index.html: $_"
        Write-Host "  [FAIL] index.html: $_" -ForegroundColor Red
    }
}
else {
    Write-Host "  [SKIP] index.html not found in source" -ForegroundColor Yellow
    $SkippedFiles += "index.html"
}

# === Optionally export built executables ===
if ($CopyBuiltExecutables) {
    Write-Host ""
    Write-Host "Exporting built executables..." -ForegroundColor Yellow

    # Crawler Service
    $CrawlerPublishDir = Join-Path $VWareRoot "Client\VWare.Crawler.Service\bin\Release\net9.0\win-x64\publish"
    $CrawlerTarget = Join-Path $VWareUserPath "tools\crawler-lite\dist"

    if (Test-Path $CrawlerPublishDir) {
        try {
            if (-not (Test-Path $CrawlerTarget)) {
                New-Item -ItemType Directory -Path $CrawlerTarget -Force | Out-Null
            }
            Copy-Item -Path "$CrawlerPublishDir\*" -Destination $CrawlerTarget -Recurse -Force
            $ExportedFiles += "tools/crawler-lite/dist/*"
            Write-Host "  [OK] Crawler Service executables" -ForegroundColor Green
        }
        catch {
            $CopyErrors += "Crawler executables: $_"
            Write-Host "  [FAIL] Crawler executables: $_" -ForegroundColor Red
        }
    }
    else {
        Write-Host "  [SKIP] Crawler Service not built (run: dotnet publish -c Release)" -ForegroundColor Yellow
    }

    # Calculator Service
    $CalculatorPublishDir = Join-Path $VWareRoot "Client\VWare.Calculator.Service\bin\Release\net9.0\win-x64\publish"
    $CalculatorTarget = Join-Path $VWareUserPath "tools\calculator-lite\build"

    if (Test-Path $CalculatorPublishDir) {
        try {
            if (-not (Test-Path $CalculatorTarget)) {
                New-Item -ItemType Directory -Path $CalculatorTarget -Force | Out-Null
            }
            Copy-Item -Path "$CalculatorPublishDir\*" -Destination $CalculatorTarget -Recurse -Force
            $ExportedFiles += "tools/calculator-lite/build/*"
            Write-Host "  [OK] Calculator Service executables" -ForegroundColor Green
        }
        catch {
            $CopyErrors += "Calculator executables: $_"
            Write-Host "  [FAIL] Calculator executables: $_" -ForegroundColor Red
        }
    }
    else {
        Write-Host "  [SKIP] Calculator Service not built (run: dotnet publish -c Release)" -ForegroundColor Yellow
    }
}

# Check for copy errors (EXIT_COPY_FAILURE = 20)
if ($CopyErrors.Count -gt 0) {
    Write-Host ""
    Write-Host "COPY ERRORS:" -ForegroundColor Red
    foreach ($err in $CopyErrors) {
        Write-Host "  - $err" -ForegroundColor Red
    }
    exit $EXIT_COPY_FAILURE
}

# === CI Mode: Validate only expected paths changed ===
if ($CI -and $AllowedPaths) {
    Write-Host ""
    Write-Host "Validating changes are in allowed paths..." -ForegroundColor Yellow

    Push-Location $VWareUserPath
    try {
        $changedFiles = git status --porcelain 2>$null
        if ($changedFiles) {
            $allowedPrefixes = $AllowedPaths -split ','
            $unexpectedChanges = @()

            foreach ($line in $changedFiles -split "`n") {
                if ($line -match '^\s*[MADRCU\?]+\s+(.+)$') {
                    $filePath = $Matches[1].Trim().Trim('"')
                    $isAllowed = $false

                    foreach ($prefix in $allowedPrefixes) {
                        if ($filePath -like "$prefix*") {
                            $isAllowed = $true
                            break
                        }
                    }

                    if (-not $isAllowed) {
                        $unexpectedChanges += $filePath
                    }
                }
            }

            if ($unexpectedChanges.Count -gt 0) {
                Write-Host ""
                Write-Host "UNEXPECTED CHANGES DETECTED:" -ForegroundColor Red
                foreach ($f in $unexpectedChanges) {
                    Write-Host "  - $f" -ForegroundColor Red
                }
                Write-Host ""
                Write-Host "Allowed path prefixes: $AllowedPaths" -ForegroundColor Yellow
                exit $EXIT_VALIDATION_FAILURE
            }

            Write-Host "  [OK] All changes in allowed paths" -ForegroundColor Green
        }
        else {
            Write-Host "  [OK] No changes detected" -ForegroundColor Green
        }
    }
    finally {
        Pop-Location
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

    # Check for vware-ui.ps1 modifications (compare hash)
    if ((Test-Path $SourceVWareUI) -and (Test-Path $TargetVWareUI)) {
        $SourceHash = (Get-FileHash $SourceVWareUI -Algorithm SHA256).Hash
        $TargetHash = (Get-FileHash $TargetVWareUI -Algorithm SHA256).Hash

        if ($SourceHash -ne $TargetHash) {
            $Warnings += "vware-ui.ps1 in VWare-User differs from source! Was just overwritten."
        }
    }

    # Check for index.html modifications (compare hash)
    if ((Test-Path $SourceIndexHtml) -and (Test-Path $TargetIndexHtml)) {
        $SourceHash = (Get-FileHash $SourceIndexHtml -Algorithm SHA256).Hash
        $TargetHash = (Get-FileHash $TargetIndexHtml -Algorithm SHA256).Hash

        if ($SourceHash -ne $TargetHash) {
            $Warnings += "index.html in VWare-User differs from source! Was just overwritten."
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
exit $EXIT_SUCCESS
