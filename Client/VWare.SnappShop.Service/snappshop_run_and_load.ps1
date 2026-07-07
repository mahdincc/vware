# --- run+load orchestration with rotation + health markers ---

Write-Host "STOPPED: This script has been disabled."
return

# Always work from this folder
Set-Location -Path $PSScriptRoot

# Settings (adjust if needed)
$shop      = "q7eWZN"
$sqlInst   = "localhost"
$dbName    = "VWareDB"
$keepDays  = 14

# Paths
$root      = $PSScriptRoot
$outDir    = Join-Path $root "snappshop_out"
$logsDir   = Join-Path $root "logs"
$healthDir = Join-Path $root "health"
New-Item -ItemType Directory -Force -Path $healthDir | Out-Null

# Health markers
$okFile    = Join-Path $healthDir "last_success.txt"
$errFile   = Join-Path $healthDir "last_error.txt"

function Rotate-OldFiles {
  param([string]$dir,[int]$days=14)
  if (-not (Test-Path $dir)) { return }
  Get-ChildItem -Path $dir -File -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$days) } |
    ForEach-Object { Remove-Item -Force -ErrorAction SilentlyContinue -Path $_.FullName }
}

# Rotate old stuff
Rotate-OldFiles -dir $logsDir -days $keepDays
Rotate-OldFiles -dir $outDir  -days $keepDays

# Guard: token present
if ([string]::IsNullOrWhiteSpace($env:SNAPPSHOP_TOKEN)) {
  throw "SNAPPSHOP_TOKEN is empty in current session/user scope."
}

Write-Host "== Crawling =="

$start = Get-Date
try {
  # 1) Crawl a small batch
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\snappshop_crawl.ps1" `
    -ShopCode $shop -StartPage 1 -MaxPages 10 -BaseDelayMs 600 | Write-Host

  # 2) Pick newest CSV
  $csv = Get-ChildItem (Join-Path $outDir "products_clean_${shop}_*.csv") |
          Sort-Object LastWriteTime -Desc | Select-Object -First 1
  if (-not $csv) { throw "No products_clean CSV found in $outDir." }
  Write-Host ("Newest CSV: {0}" -f $csv.FullName)

  # 3) Load to DB
  Write-Host "== Loading to DB =="
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\snappshop_load_to_db.ps1" `
    -CsvPath $csv.FullName -ShopCode $shop -SqlInstance $sqlInst -Database $dbName | Write-Host

  # mark healthy
  $msg = "[OK] {0}  duration={1}s" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), ([int]((Get-Date)-$start).TotalSeconds)
  $msg | Set-Content -Path $okFile -Encoding UTF8
  if (Test-Path $errFile) { Remove-Item $errFile -Force -ErrorAction SilentlyContinue }
  exit 0
}
catch {
  $err = "[ERR] {0}  {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $_.Exception.Message
  $err | Set-Content -Path $errFile -Encoding UTF8
  Write-Error $err
  exit 1
}
