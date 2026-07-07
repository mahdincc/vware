<#
.SYNOPSIS
    Unified diagnostics script for VWare tools.
    Runs health checks on Crawler and Calculator services, then packages results.

.DESCRIPTION
    This script:
    1. Runs VWare.Crawler.Service --health
    2. Runs VWare.Calculator.Service --health
    3. Collects diagnostic files from both tools
    4. Creates a timestamped ZIP archive for support

.PARAMETER OutputPath
    Optional path for the output ZIP file. Defaults to ./diagnostics/diagnostics-<timestamp>.zip

.PARAMETER SkipCrawler
    Skip Crawler diagnostics (if not installed)

.PARAMETER SkipCalculator
    Skip Calculator diagnostics (if not installed)

.EXAMPLE
    .\Scripts\diagnose.ps1

.EXAMPLE
    .\Scripts\diagnose.ps1 -OutputPath C:\temp\support-package.zip

.NOTES
    This script redacts sensitive information (tokens, credentials, full paths).
    Safe to share the output ZIP with support.
#>

param(
    [string]$OutputPath,
    [switch]$SkipCrawler,
    [switch]$SkipCalculator
)

$ErrorActionPreference = 'Continue'

# Determine script location and project root
$ScriptDir = $PSScriptRoot
$ProjectRoot = Split-Path $ScriptDir -Parent

# Tool paths (built executables)
$CrawlerExe = Join-Path $ProjectRoot "Client\VWare.Crawler.Service\bin\Release\net9.0\win-x64\VWare.Crawler.Service.exe"
$CrawlerExeDebug = Join-Path $ProjectRoot "Client\VWare.Crawler.Service\bin\Debug\net9.0\VWare.Crawler.Service.exe"
$CalculatorExe = Join-Path $ProjectRoot "Client\VWare.Calculator.Service\bin\Release\net9.0\win-x64\VWare.Calculator.Service.exe"
$CalculatorExeDebug = Join-Path $ProjectRoot "Client\VWare.Calculator.Service\bin\Debug\net9.0\VWare.Calculator.Service.exe"

# Create timestamp
$Timestamp = Get-Date -Format "yyyy-MM-dd_HHmmss"

# Create temp directory for collecting files
$TempDir = Join-Path ([System.IO.Path]::GetTempPath()) "vware-diagnostics-$Timestamp"
New-Item -ItemType Directory -Path $TempDir -Force | Out-Null

Write-Host "VWare Diagnostics Script" -ForegroundColor Cyan
Write-Host "========================" -ForegroundColor Cyan
Write-Host ""
Write-Host "Project Root: $ProjectRoot"
Write-Host "Temp Directory: $TempDir"
Write-Host ""

# Collect system info
$SystemInfo = @{
    timestamp = (Get-Date -Format "o")
    hostname = $env:COMPUTERNAME
    os = [System.Environment]::OSVersion.VersionString
    dotnet_version = (dotnet --version 2>$null) -replace "`r|`n", ""
    powershell_version = $PSVersionTable.PSVersion.ToString()
    username = "[REDACTED]"
    project_root = "[REDACTED]"
}

$SystemInfoJson = $SystemInfo | ConvertTo-Json -Depth 2
$SystemInfoJson | Set-Content (Join-Path $TempDir "system-info.json")
Write-Host "[OK] Collected system info" -ForegroundColor Green

# Function to find and run health check
function Invoke-HealthCheck {
    param(
        [string]$ExePath,
        [string]$ExePathDebug,
        [string]$ToolName,
        [string]$OutputSubDir
    )

    $OutputDir = Join-Path $TempDir $OutputSubDir
    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

    Write-Host ""
    Write-Host "Running $ToolName health check..." -ForegroundColor Yellow

    # Find executable
    $Exe = $null
    if (Test-Path $ExePath) {
        $Exe = $ExePath
    } elseif (Test-Path $ExePathDebug) {
        $Exe = $ExePathDebug
    }

    if (-not $Exe) {
        Write-Host "[SKIP] $ToolName executable not found" -ForegroundColor Yellow
        Write-Host "       Expected: $ExePath" -ForegroundColor Gray
        return $false
    }

    Write-Host "  Using: $Exe" -ForegroundColor Gray

    try {
        # Run health check
        $Output = & $Exe --health 2>&1
        $ExitCode = $LASTEXITCODE

        # Save raw output
        $Output | Out-File (Join-Path $OutputDir "health-output.txt") -Encoding utf8

        if ($ExitCode -eq 0) {
            Write-Host "[OK] $ToolName health check completed" -ForegroundColor Green

            # Copy generated diagnostic files
            $DiagnosticsDir = Join-Path (Split-Path $Exe -Parent) "diagnostics"
            if (Test-Path $DiagnosticsDir) {
                $DiagFiles = Get-ChildItem -Path $DiagnosticsDir -File
                foreach ($f in $DiagFiles) {
                    Copy-Item $f.FullName -Destination $OutputDir
                    Write-Host "  Copied: $($f.Name)" -ForegroundColor Gray
                }
            }

            return $true
        }
        else {
            Write-Host "[WARN] $ToolName health check failed (exit code: $ExitCode)" -ForegroundColor Yellow
            return $false
        }
    }
    catch {
        Write-Host "[ERROR] $ToolName health check failed: $_" -ForegroundColor Red
        return $false
    }
}

# Run Crawler health check
$CrawlerSuccess = $false
if (-not $SkipCrawler) {
    $CrawlerSuccess = Invoke-HealthCheck -ExePath $CrawlerExe -ExePathDebug $CrawlerExeDebug -ToolName "Crawler" -OutputSubDir "crawler"
}

# Run Calculator health check
$CalculatorSuccess = $false
if (-not $SkipCalculator) {
    $CalculatorSuccess = Invoke-HealthCheck -ExePath $CalculatorExe -ExePathDebug $CalculatorExeDebug -ToolName "Calculator" -OutputSubDir "calculator"
}

# Collect git info (if available)
Write-Host ""
Write-Host "Collecting repository info..." -ForegroundColor Yellow
Push-Location $ProjectRoot
try {
    $GitInfo = @{
        branch = (git rev-parse --abbrev-ref HEAD 2>$null) -replace "`r|`n", ""
        commit = (git rev-parse --short HEAD 2>$null) -replace "`r|`n", ""
        status = (git status --porcelain 2>$null) -join "`n"
        remote = "[REDACTED]"
    }

    if ($GitInfo.branch) {
        $GitInfo | ConvertTo-Json -Depth 2 | Set-Content (Join-Path $TempDir "git-info.json")
        Write-Host "[OK] Collected git info (branch: $($GitInfo.branch), commit: $($GitInfo.commit))" -ForegroundColor Green
    }
}
catch {
    Write-Host "[SKIP] Could not collect git info" -ForegroundColor Yellow
}
finally {
    Pop-Location
}

# Create summary file
$Summary = @"
VWare Diagnostics Report
========================
Generated: $Timestamp

System:
  OS: $($SystemInfo.os)
  .NET: $($SystemInfo.dotnet_version)
  PowerShell: $($SystemInfo.powershell_version)

Health Check Results:
  Crawler: $(if ($SkipCrawler) { 'Skipped' } elseif ($CrawlerSuccess) { 'OK' } else { 'Failed/Not Found' })
  Calculator: $(if ($SkipCalculator) { 'Skipped' } elseif ($CalculatorSuccess) { 'OK' } else { 'Failed/Not Found' })

Files Included:
"@

# List all collected files
$AllFiles = Get-ChildItem -Path $TempDir -Recurse -File
foreach ($f in $AllFiles) {
    $RelPath = $f.FullName.Substring($TempDir.Length + 1)
    $Summary += "`n  - $RelPath"
}

$Summary | Set-Content (Join-Path $TempDir "SUMMARY.txt")

# Determine output path
if (-not $OutputPath) {
    $OutputDir = Join-Path $ProjectRoot "diagnostics"
    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
    $OutputPath = Join-Path $OutputDir "diagnostics-$Timestamp.zip"
}

# Create ZIP archive
Write-Host ""
Write-Host "Creating diagnostic archive..." -ForegroundColor Yellow

try {
    Compress-Archive -Path "$TempDir\*" -DestinationPath $OutputPath -Force
    Write-Host ""
    Write-Host "[SUCCESS] Diagnostics package created:" -ForegroundColor Green
    Write-Host "  $OutputPath" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "This file is safe to share with support (secrets are redacted)." -ForegroundColor Gray
}
catch {
    Write-Host "[ERROR] Failed to create ZIP archive: $_" -ForegroundColor Red
    Write-Host "Diagnostic files are available at: $TempDir" -ForegroundColor Yellow
}

# Cleanup temp directory
try {
    Remove-Item -Path $TempDir -Recurse -Force -ErrorAction SilentlyContinue
}
catch {
    # Ignore cleanup errors
}

# Return path
return $OutputPath
