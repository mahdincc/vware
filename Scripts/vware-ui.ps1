<#
.SYNOPSIS
    VWare UI Helper - Command runner for VWare tools and services.

.DESCRIPTION
    This script provides a command-line interface for common VWare operations.
    It's designed to work with the VWare Help Desk UI, generating commands
    that can be copy/pasted or executed directly.

    RULE: This script lives in the main VWare monorepo (source of truth).
          It is exported to VWare-User via export-user-tools.ps1.

.PARAMETER Command
    The command to execute: status, start, stop, restart, run-health, run-diagnose, run-tool

.PARAMETER Service
    Service name for start/stop/restart commands (crawler, calculator)

.PARAMETER Tool
    Tool name for run-tool command (crawler-lite, calculator-lite)

.PARAMETER Args
    Additional arguments to pass to the tool

.PARAMETER DryRun
    Show commands without executing them

.EXAMPLE
    .\vware-ui.ps1 status

.EXAMPLE
    .\vware-ui.ps1 run-health -Service crawler

.EXAMPLE
    .\vware-ui.ps1 run-tool -Tool crawler-lite -Args "--help"

.NOTES
    Exit Codes:
      0  - Success
      1  - Invalid command
      2  - Service/tool not found
      3  - Execution error
#>

param(
    [Parameter(Position = 0)]
    [ValidateSet("status", "start", "stop", "restart", "run-health", "run-diagnose", "run-tool", "help")]
    [string]$Command = "help",

    [Parameter()]
    [ValidateSet("crawler", "calculator", "all")]
    [string]$Service = "all",

    [Parameter()]
    [ValidateSet("crawler-lite", "calculator-lite")]
    [string]$Tool,

    [Parameter()]
    [string]$Args = "",

    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

# Exit codes
$EXIT_SUCCESS = 0
$EXIT_INVALID_COMMAND = 1
$EXIT_NOT_FOUND = 2
$EXIT_EXECUTION_ERROR = 3

# Detect paths
$ScriptDir = $PSScriptRoot
$VWareRoot = Split-Path $ScriptDir -Parent

# Check if we're in VWare-User context
$IsVWareUser = Test-Path (Join-Path $VWareRoot "tools")
if ($IsVWareUser) {
    $CrawlerLitePath = Join-Path $VWareRoot "tools\crawler-lite"
    $CalculatorLitePath = Join-Path $VWareRoot "tools\calculator-lite"
} else {
    # Main VWare repo paths
    $CrawlerServicePath = Join-Path $VWareRoot "Client\VWare.Crawler.Service"
    $CalculatorServicePath = Join-Path $VWareRoot "Client\VWare.Calculator.Service"
}

$DiagnoseScript = Join-Path $ScriptDir "diagnose.ps1"

function Write-Header {
    param([string]$Title)
    Write-Host ""
    Write-Host "============================================" -ForegroundColor Cyan
    Write-Host "  $Title" -ForegroundColor Cyan
    Write-Host "============================================" -ForegroundColor Cyan
    Write-Host ""
}

function Write-Command {
    param([string]$Cmd, [string]$Description)
    Write-Host "[CMD] " -ForegroundColor Yellow -NoNewline
    Write-Host $Description -ForegroundColor White
    Write-Host "      $Cmd" -ForegroundColor Gray
    Write-Host ""
}

function Show-Help {
    Write-Header "VWare UI Helper"
    Write-Host "Usage: .\vware-ui.ps1 <command> [options]" -ForegroundColor White
    Write-Host ""
    Write-Host "Commands:" -ForegroundColor Yellow
    Write-Host "  status              Show status of VWare services"
    Write-Host "  start <service>     Start a service (crawler, calculator, all)"
    Write-Host "  stop <service>      Stop a service"
    Write-Host "  restart <service>   Restart a service"
    Write-Host "  run-health          Run health check for services"
    Write-Host "  run-diagnose        Run unified diagnostics script"
    Write-Host "  run-tool <tool>     Run a VWare-User tool"
    Write-Host "  help                Show this help message"
    Write-Host ""
    Write-Host "Options:" -ForegroundColor Yellow
    Write-Host "  -Service <name>     Service: crawler, calculator, all"
    Write-Host "  -Tool <name>        Tool: crawler-lite, calculator-lite"
    Write-Host "  -Args <string>      Additional arguments for the tool"
    Write-Host "  -DryRun             Show commands without executing"
    Write-Host ""
    Write-Host "Examples:" -ForegroundColor Yellow
    Write-Host "  .\vware-ui.ps1 status"
    Write-Host "  .\vware-ui.ps1 run-health -Service crawler"
    Write-Host "  .\vware-ui.ps1 run-tool -Tool crawler-lite -Args '--help'"
    Write-Host "  .\vware-ui.ps1 run-diagnose"
    Write-Host ""
}

function Get-ServiceStatus {
    Write-Header "VWare Service Status"

    $services = @()

    if ($IsVWareUser) {
        # VWare-User: Check for lite tool executables
        $crawlerExe = Get-ChildItem -Path $CrawlerLitePath -Filter "*.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
        $calcExe = Get-ChildItem -Path $CalculatorLitePath -Filter "*.exe" -ErrorAction SilentlyContinue | Select-Object -First 1

        $services += [PSCustomObject]@{
            Name = "Crawler Lite"
            Path = if ($crawlerExe) { $crawlerExe.FullName } else { "Not found" }
            Status = if ($crawlerExe) { "Available" } else { "Not installed" }
        }
        $services += [PSCustomObject]@{
            Name = "Calculator Lite"
            Path = if ($calcExe) { $calcExe.FullName } else { "Not found" }
            Status = if ($calcExe) { "Available" } else { "Not installed" }
        }
    } else {
        # Main VWare: Check for service projects
        $crawlerCsproj = Join-Path $CrawlerServicePath "VWare.Crawler.Service.csproj"
        $calcCsproj = Join-Path $CalculatorServicePath "VWare.Calculator.Service.csproj"

        $services += [PSCustomObject]@{
            Name = "Crawler Service"
            Path = $CrawlerServicePath
            Status = if (Test-Path $crawlerCsproj) { "Project found" } else { "Not found" }
        }
        $services += [PSCustomObject]@{
            Name = "Calculator Service"
            Path = $CalculatorServicePath
            Status = if (Test-Path $calcCsproj) { "Project found" } else { "Not found" }
        }
    }

    # Check for diagnose script
    $services += [PSCustomObject]@{
        Name = "Diagnose Script"
        Path = $DiagnoseScript
        Status = if (Test-Path $DiagnoseScript) { "Available" } else { "Not found" }
    }

    foreach ($svc in $services) {
        $statusColor = switch ($svc.Status) {
            "Available" { "Green" }
            "Project found" { "Green" }
            "Not found" { "Red" }
            "Not installed" { "Yellow" }
            default { "White" }
        }

        Write-Host "  $($svc.Name)" -ForegroundColor White -NoNewline
        Write-Host " - " -NoNewline
        Write-Host $svc.Status -ForegroundColor $statusColor
        Write-Host "    Path: $($svc.Path)" -ForegroundColor Gray
    }

    Write-Host ""
    Write-Host "Environment:" -ForegroundColor Yellow
    Write-Host "  Context: $(if ($IsVWareUser) { 'VWare-User' } else { 'VWare (main repo)' })"
    Write-Host "  Root: $VWareRoot"
    Write-Host "  OS: $([System.Environment]::OSVersion.VersionString)"
    Write-Host "  PowerShell: $($PSVersionTable.PSVersion)"
    Write-Host ""
}

function Invoke-HealthCheck {
    param([string]$Target)

    Write-Header "Health Check - $Target"

    $commands = @()

    if ($IsVWareUser) {
        if ($Target -eq "crawler" -or $Target -eq "all") {
            $exe = Get-ChildItem -Path $CrawlerLitePath -Filter "*.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($exe) {
                $commands += @{
                    Name = "Crawler Lite Health"
                    Cmd = "& `"$($exe.FullName)`" --health"
                    Path = $exe.FullName
                }
            } else {
                Write-Host "[WARN] Crawler Lite executable not found" -ForegroundColor Yellow
            }
        }
        if ($Target -eq "calculator" -or $Target -eq "all") {
            $exe = Get-ChildItem -Path $CalculatorLitePath -Filter "*.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($exe) {
                $commands += @{
                    Name = "Calculator Lite Health"
                    Cmd = "& `"$($exe.FullName)`" --health"
                    Path = $exe.FullName
                }
            } else {
                Write-Host "[WARN] Calculator Lite executable not found" -ForegroundColor Yellow
            }
        }
    } else {
        # Main VWare repo - use dotnet run
        if ($Target -eq "crawler" -or $Target -eq "all") {
            $csproj = Join-Path $CrawlerServicePath "VWare.Crawler.Service.csproj"
            if (Test-Path $csproj) {
                $commands += @{
                    Name = "Crawler Service Health"
                    Cmd = "dotnet run --project `"$csproj`" -- --health"
                    Path = $csproj
                }
            }
        }
        if ($Target -eq "calculator" -or $Target -eq "all") {
            $csproj = Join-Path $CalculatorServicePath "VWare.Calculator.Service.csproj"
            if (Test-Path $csproj) {
                $commands += @{
                    Name = "Calculator Service Health"
                    Cmd = "dotnet run --project `"$csproj`" -- --health"
                    Path = $csproj
                }
            }
        }
    }

    foreach ($cmd in $commands) {
        Write-Command -Cmd $cmd.Cmd -Description $cmd.Name

        if (-not $DryRun) {
            try {
                Write-Host "Executing..." -ForegroundColor Gray
                Invoke-Expression $cmd.Cmd
                Write-Host "[OK] $($cmd.Name) completed" -ForegroundColor Green
            } catch {
                Write-Host "[ERROR] $($cmd.Name) failed: $_" -ForegroundColor Red
            }
        }
    }

    Write-Host ""
    Write-Host "Health reports saved to: output/" -ForegroundColor Cyan
    Write-Host "Expected files:" -ForegroundColor Gray
    Write-Host "  - health-report.json"
    Write-Host "  - health-report.txt"
    Write-Host "  - logs-tail.txt"
    Write-Host "  - sample-failures.jsonl"
    Write-Host ""
}

function Invoke-Diagnose {
    Write-Header "Unified Diagnostics"

    if (-not (Test-Path $DiagnoseScript)) {
        Write-Host "[ERROR] Diagnose script not found: $DiagnoseScript" -ForegroundColor Red
        exit $EXIT_NOT_FOUND
    }

    $cmd = "& `"$DiagnoseScript`""
    Write-Command -Cmd $cmd -Description "Run unified diagnostics"

    if (-not $DryRun) {
        try {
            Write-Host "Executing..." -ForegroundColor Gray
            & $DiagnoseScript
            Write-Host "[OK] Diagnostics completed" -ForegroundColor Green
        } catch {
            Write-Host "[ERROR] Diagnostics failed: $_" -ForegroundColor Red
            exit $EXIT_EXECUTION_ERROR
        }
    }

    Write-Host ""
    Write-Host "Output location: output/diagnostics-*.zip" -ForegroundColor Cyan
    Write-Host ""
}

function Invoke-Tool {
    param([string]$ToolName, [string]$ToolArgs)

    Write-Header "Run Tool - $ToolName"

    if (-not $IsVWareUser) {
        Write-Host "[INFO] Running in main VWare repo context." -ForegroundColor Yellow
        Write-Host "       For lite tools, use VWare-User repository." -ForegroundColor Yellow
        Write-Host ""
    }

    $toolPath = switch ($ToolName) {
        "crawler-lite" { $CrawlerLitePath }
        "calculator-lite" { $CalculatorLitePath }
        default { $null }
    }

    if (-not $toolPath -or -not (Test-Path $toolPath)) {
        Write-Host "[ERROR] Tool path not found: $toolPath" -ForegroundColor Red
        exit $EXIT_NOT_FOUND
    }

    $exe = Get-ChildItem -Path $toolPath -Filter "*.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $exe) {
        Write-Host "[ERROR] No executable found in: $toolPath" -ForegroundColor Red
        exit $EXIT_NOT_FOUND
    }

    $cmd = "& `"$($exe.FullName)`" $ToolArgs"
    Write-Command -Cmd $cmd -Description "Run $ToolName"

    if (-not $DryRun) {
        try {
            Write-Host "Executing..." -ForegroundColor Gray
            Invoke-Expression $cmd
            Write-Host "[OK] Tool completed" -ForegroundColor Green
        } catch {
            Write-Host "[ERROR] Tool failed: $_" -ForegroundColor Red
            exit $EXIT_EXECUTION_ERROR
        }
    }
}

function Start-VWareService {
    param([string]$Target)

    Write-Header "Start Service - $Target"
    Write-Host "[INFO] Service management requires manual execution." -ForegroundColor Yellow
    Write-Host ""

    if ($IsVWareUser) {
        Write-Host "To start tools in VWare-User, run:" -ForegroundColor White
        if ($Target -eq "crawler" -or $Target -eq "all") {
            Write-Command -Cmd ".\VWare-Crawler-Lite.exe" -Description "Start Crawler Lite"
        }
        if ($Target -eq "calculator" -or $Target -eq "all") {
            Write-Command -Cmd ".\VWare-Calculator-Lite.exe" -Description "Start Calculator Lite"
        }
    } else {
        Write-Host "To start services in VWare repo, run:" -ForegroundColor White
        if ($Target -eq "crawler" -or $Target -eq "all") {
            Write-Command -Cmd "dotnet run --project Client/VWare.Crawler.Service" -Description "Start Crawler Service"
        }
        if ($Target -eq "calculator" -or $Target -eq "all") {
            Write-Command -Cmd "dotnet run --project Client/VWare.Calculator.Service" -Description "Start Calculator Service"
        }
    }
}

function Stop-VWareService {
    param([string]$Target)

    Write-Header "Stop Service - $Target"
    Write-Host "[INFO] To stop a running service, use Ctrl+C in its terminal window." -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Or find and kill the process:" -ForegroundColor White
    Write-Command -Cmd "Get-Process | Where-Object { `$_.ProcessName -like '*VWare*' } | Stop-Process" -Description "Stop all VWare processes"
}

function Restart-VWareService {
    param([string]$Target)

    Write-Header "Restart Service - $Target"
    Write-Host "[INFO] To restart a service:" -ForegroundColor Yellow
    Write-Host "  1. Stop the running process (Ctrl+C or kill process)"
    Write-Host "  2. Start the service again"
    Write-Host ""
    Start-VWareService -Target $Target
}

# Main execution
switch ($Command) {
    "help" { Show-Help }
    "status" { Get-ServiceStatus }
    "start" { Start-VWareService -Target $Service }
    "stop" { Stop-VWareService -Target $Service }
    "restart" { Restart-VWareService -Target $Service }
    "run-health" { Invoke-HealthCheck -Target $Service }
    "run-diagnose" { Invoke-Diagnose }
    "run-tool" {
        if (-not $Tool) {
            Write-Host "[ERROR] Tool name required. Use -Tool <name>" -ForegroundColor Red
            exit $EXIT_INVALID_COMMAND
        }
        Invoke-Tool -ToolName $Tool -ToolArgs $Args
    }
    default {
        Write-Host "[ERROR] Unknown command: $Command" -ForegroundColor Red
        Show-Help
        exit $EXIT_INVALID_COMMAND
    }
}

exit $EXIT_SUCCESS
