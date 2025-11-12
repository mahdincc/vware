<# VWareHealth.ps1
   Self-test for: DB connectivity, table existence, config, token, SnappShop API reachability
   Modes: Seller API (vendors/v1/...) and Automation API (/automation/v1/...)
   Outputs: PASS/FAIL lines + a report in C:\Logs\

   Examples:
     .\scripts\VWareHealth.ps1
     .\scripts\VWareHealth.ps1 -ConnString "Server=localhost;Database=VWareDB;User ID=sa;Password=A1234a1@1;TrustServerCertificate=True;"
     .\scripts\VWareHealth.ps1 -ApiMode seller -TokenOverride "eyJ0eXAiOiJKV1QiLCJhbGciOiJSUzI1NiJ9.eyJhdWQiOiIxMDQiLCJqdGkiOiI0NTM2MmFiZGExMjkzN2I1NWI2ODAxZjI3NjM5NGJhNzFkMDljZDBlMTY4ODQwYmNmMDM0ZWE1YzMwNjFhNzdjNzM2M2Y3NzMzMWZiMjg3MCIsImlhdCI6MTc2MjQ0MTQ5MC41Nzk0ODcsIm5iZiI6MTc2MjQ0MTQ5MC41Nzk0ODksImV4cCI6MTc5Mzk3NzQ5MC41NzA2MDIsInN1YiI6IjU1NyIsInNjb3BlcyI6W119.P4EBprz22dTG8yV8AenAEyULs6wocMIjXV8__t7Ah1KWyMlskpRkDh2lXsYPd2VyaU-lk02ycd48QTDf9xc5Y9yBjnQKRd6BD5ljceHdbE1Q4ILmfCEPZ7TQk8EPpJuhkg-4oOx3-5QUy-SGGUYv6vpf5Q9osMcFwTtYhCjTV8BS6hVKPJP0COFqoh6rHAnO8S_SRegkIJlxudZP66oegcce3q6PcNLN_K39lUGprPlQNS2BOAW5PmunCeDF9IMLOaY3ZxvNrwoNT0khSFIxE5sWLrNDzM2kyW-N0f4WU9fQSIqkdCJrr1o_rBtRBrivVLbgpsgwQF29g0pvPzILqmN9HAMlrws1bH2Dx8PTH7s-llLTAubsysfau8_X8BwECrZlDKsqqgcjM-ejHpi-wuFqr7NwOy-uT3XAnb4DD2_ovMW0ijali8hG44O4Z5nH3FSkWVmgdDmoxEr3LPrYC18L4ly1UOtOiMIHmQRubfy-knvOEuP9hlwlPkTHBDXioiuVPARVuroDgjlDBGBPPa5GpywlLtKSsfnyLVvyAO-NL70Evu_XLBULp7X_ruTOC7Re5919RS-pvZ2WhYjN2R2LgObiIHhe8p8o8st2Q0HAcPAg5JtNlUBhojnLTzidjNNqkDo0jeEU9wj8zA0Skoz-te0R88RQAQDZzqfxl3E" -VendorOverride "q7eWZN"
     .\scripts\VWareHealth.ps1 -ApiMode automation -UniqueCode "SNV_qYeWZN0rfp9tqZwWD" -TokenOverride "eyJ0eXAiOiJKV1QiLCJhbGciOiJSUzI1NiJ9.eyJhdWQiOiIxMDQiLCJqdGkiOiI0NTM2MmFiZGExMjkzN2I1NWI2ODAxZjI3NjM5NGJhNzFkMDljZDBlMTY4ODQwYmNmMDM0ZWE1YzMwNjFhNzdjNzM2M2Y3NzMzMWZiMjg3MCIsImlhdCI6MTc2MjQ0MTQ5MC41Nzk0ODcsIm5iZiI6MTc2MjQ0MTQ5MC41Nzk0ODksImV4cCI6MTc5Mzk3NzQ5MC41NzA2MDIsInN1YiI6IjU1NyIsInNjb3BlcyI6W119.P4EBprz22dTG8yV8AenAEyULs6wocMIjXV8__t7Ah1KWyMlskpRkDh2lXsYPd2VyaU-lk02ycd48QTDf9xc5Y9yBjnQKRd6BD5ljceHdbE1Q4ILmfCEPZ7TQk8EPpJuhkg-4oOx3-5QUy-SGGUYv6vpf5Q9osMcFwTtYhCjTV8BS6hVKPJP0COFqoh6rHAnO8S_SRegkIJlxudZP66oegcce3q6PcNLN_K39lUGprPlQNS2BOAW5PmunCeDF9IMLOaY3ZxvNrwoNT0khSFIxE5sWLrNDzM2kyW-N0f4WU9fQSIqkdCJrr1o_rBtRBrivVLbgpsgwQF29g0pvPzILqmN9HAMlrws1bH2Dx8PTH7s-llLTAubsysfau8_X8BwECrZlDKsqqgcjM-ejHpi-wuFqr7NwOy-uT3XAnb4DD2_ovMW0ijali8hG44O4Z5nH3FSkWVmgdDmoxEr3LPrYC18L4ly1UOtOiMIHmQRubfy-knvOEuP9hlwlPkTHBDXioiuVPARVuroDgjlDBGBPPa5GpywlLtKSsfnyLVvyAO-NL70Evu_XLBULp7X_ruTOC7Re5919RS-pvZ2WhYjN2R2LgObiIHhe8p8o8st2Q0HAcPAg5JtNlUBhojnLTzidjNNqkDo0jeEU9wj8zA0Skoz-te0R88RQAQDZzqfxl3E"
#>

param(
  [ValidateSet('seller','automation')]
  [string]$ApiMode      = 'seller',

  # Optional quick overrides (otherwise read from appsettings*.json)
  [string]$ConnString,
  [string]$VendorOverride,
  [string]$TokenOverride,
  [string]$BaseUrlOverride,
  [string]$UniqueCode,          # required for automation mode (User-Agent)

  # Repo/config paths (auto-detected if omitted)
  [string]$RepoRoot,
  [string]$ConfigPath,
  [string]$ConfigPathDev
)

# -------- Resolve default paths (no pipes in param defaults) --------
try { $thisScript = $PSCommandPath } catch { $thisScript = $MyInvocation.MyCommand.Path }
$scriptDir  = Split-Path -Parent $thisScript
$repoParent = Split-Path -Parent $scriptDir   # ...\VWare\scripts -> ...\VWare
if (-not $RepoRoot)      { $RepoRoot      = $repoParent }
if (-not $ConfigPath)    { $ConfigPath    = Join-Path $RepoRoot 'Test\TestSnappShopAdmin\appsettings.json' }
if (-not $ConfigPathDev) { $ConfigPathDev = Join-Path $RepoRoot 'Test\TestSnappShopAdmin\appsettings.Development.json' }

# --------------------------- Helpers ---------------------------
function Write-Result {
  param([bool]$ok, [string]$msg)
  if ($ok) { Write-Host "[PASS]" -ForegroundColor Green -NoNewline } else { Write-Host "[FAIL]" -ForegroundColor Red -NoNewline }
  Write-Host " $msg"
}

function Load-Json {
  param([string]$path)
  if (-not (Test-Path -LiteralPath $path)) { return $null }
  try { Get-Content -Raw -LiteralPath $path | ConvertFrom-Json } catch { $null }
}

function Get-SnappShopConfig {
  $base = Load-Json $ConfigPath
  $dev  = Load-Json $ConfigPathDev

  $cfg = @{}
  if ($base -and $base.SnappShop) { $cfg = $base.SnappShop | ConvertTo-Json -Depth 10 | ConvertFrom-Json }
  if ($dev  -and $dev.SnappShop)  {
    $dev.SnappShop.PSObject.Properties | ForEach-Object {
      $cfg | Add-Member -NotePropertyName $_.Name -NotePropertyValue $_.Value -Force
    }
  }
  return $cfg
}

function Get-ConnectionString {
  param([string]$ConnStringParam)
  if (-not [string]::IsNullOrWhiteSpace($ConnStringParam)) { return $ConnStringParam }

  $base = Load-Json $ConfigPath
  $dev  = Load-Json $ConfigPathDev
  $cn = $null
  if ($base -and $base.ConnectionStrings -and $base.ConnectionStrings.LocalDb) { $cn = $base.ConnectionStrings.LocalDb }
  if ($dev  -and $dev.ConnectionStrings  -and $dev.ConnectionStrings.LocalDb) { $cn = $dev.ConnectionStrings.LocalDb }
  if ([string]::IsNullOrWhiteSpace($cn)) {
    # fallback
    $cn = "Server=.;User ID=sa;Password=A1234a1@1;Database=VWareDB;MultipleActiveResultSets=true;TrustServerCertificate=True;"
  }
  return $cn
}

function Test-Db {
  param([string]$ConnStr)

  Add-Type -AssemblyName System.Data
  $ok = $false; $msg = ""
  $conn = $null
  try {
    $conn = New-Object System.Data.SqlClient.SqlConnection $ConnStr
    $conn.Open()

    # simple ping
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = "SELECT GETDATE()"
    $null = $cmd.ExecuteScalar()
    Write-Result $true "DB connection OK"
    $ok = $true

    # table exists?
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = "SELECT CASE WHEN EXISTS (SELECT 1 FROM sys.tables WHERE name='SnappShopProducts' AND schema_id = SCHEMA_ID('dbo')) THEN 1 ELSE 0 END"
    $exists = [int]$cmd.ExecuteScalar()
    if ($exists -eq 1) {
      Write-Result $true  "Table [dbo].[SnappShopProducts] exists"
    } else {
      Write-Result $false "Table [dbo].[SnappShopProducts] NOT found"
    }
  }
  catch {
    Write-Result $false "DB error: $($_.Exception.Message)"
    $msg = $_.Exception.Message
  }
  finally {
    if ($conn) { $conn.Dispose() }
  }
  return @{ Pass = $ok; Msg = $msg }
}

function Add-SellerHeaders {
  param([hashtable]$h, [string]$vendor)
  $h["x-client-type"]         = "seller"
  $h["User-Agent"]            = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/133.0.0.0 Safari/537.36"
  $h["referer"]               = "https://seller.snappshop.ir/"
  $h["origin"]                = "https://seller.snappshop.ir"
  $h["x-origin"]              = "https://seller.snappshop.ir"
  $h["snappshop-seller-code"] = $vendor         # shop code, e.g. q7eWZN
  $h["priority"]              = "u=1, i"
  return $h
}

function Add-AutomationHeaders {
  param([hashtable]$h, [string]$uniqueCode)
  # Automation API needs your *unique code* in User-Agent – without it you'll get 401.
  $h["User-Agent"]            = $uniqueCode
  $h["accept"]                = "application/json, text/plain, */*"
  $h["origin"]                = "https://seller.snappshop.ir"
  $h["referer"]               = "https://seller.snappshop.ir/"
  return $h
}

function Test-ConfigAndToken {
  param([string]$ApiModeParam)

  $cfg = Get-SnappShopConfig
  if (-not $cfg) {
    Write-Result $false "Config: SnappShop section not found in appsettings"
    return @{ Pass = $false; Vendor = $null; Token = $null; BaseUrl = $null; Unique = $null }
  }

  $shop   = $cfg.ShopCode
  $vendorGuess = if (-not [string]::IsNullOrWhiteSpace($cfg.VendorId)) { $cfg.VendorId } elseif (-not [string]::IsNullOrWhiteSpace($shop)) { $shop } else { $null }
  $token  = if ($TokenOverride) { $TokenOverride } else { $cfg.Token }
  $base   = if ($BaseUrlOverride) { $BaseUrlOverride.TrimEnd('/') } elseif (-not [string]::IsNullOrWhiteSpace($cfg.BaseUrl)) { $cfg.BaseUrl.TrimEnd('/') } else { "https://apix.snappshop.ir" }
  $unique = if ($UniqueCode) { $UniqueCode } else { $cfg.UniqueCode }  # add this key to appsettings if you use automation

  $vendor = if ($VendorOverride) { $VendorOverride } else { $vendorGuess }

  if ($ApiModeParam -eq 'seller') {
    if ([string]::IsNullOrWhiteSpace($vendor)) { Write-Result $false "Config: VendorId/ShopCode missing" } else { Write-Result $true "Config (Seller): vendor=$vendor" }
  } else {
    if ([string]::IsNullOrWhiteSpace($unique)) { Write-Result $false "Config (Automation): UniqueCode missing" } else { Write-Result $true "Config (Automation): UniqueCode present" }
  }

  if ([string]::IsNullOrWhiteSpace($token))  { Write-Result $false "Config: Token missing" } else { Write-Result $true "Config: token present" }

  $pass = $true
  if ($ApiModeParam -eq 'seller')     { $pass = $pass -and (-not [string]::IsNullOrWhiteSpace($vendor)) }
  if ($ApiModeParam -eq 'automation') { $pass = $pass -and (-not [string]::IsNullOrWhiteSpace($unique)) }
  $pass = $pass -and (-not [string]::IsNullOrWhiteSpace($token))

  return @{ Pass = $pass; Vendor=$vendor; Token=$token; BaseUrl=$base; Unique=$unique; Shop=$shop }
}

function Test-ApiSeller {
  param([string]$BaseUrl, [string]$Vendor, [string]$Token)

  $url = "$BaseUrl/vendors/v1/$Vendor/inventory/products?page=1"
  $headers = @{ Authorization = "Bearer $Token" }
  $headers = Add-SellerHeaders -h $headers -vendor $Vendor

  try {
    $resp = Invoke-WebRequest -Method GET -Uri $url -Headers $headers -TimeoutSec 20 -ErrorAction Stop
    $json = $resp.Content | ConvertFrom-Json
    if ($json -and $json.meta -and $json.status -eq $true) {
      Write-Result $true "API (Seller): product list reachable"
      $total = 0
      if ($json.meta.pagination -and $json.meta.pagination.total_items) { $total = [int]$json.meta.pagination.total_items }
      return @{ Pass=$true; Total=$total; Http=$resp.StatusCode }
    } else {
      Write-Result $false "API (Seller): unexpected response"
      return @{ Pass=$false; Http=$resp.StatusCode; Body=$resp.Content }
    }
  } catch {
    $err = $_.Exception
    $code = if ($err.Response) { [int]$err.Response.StatusCode } else { "-" }
    $body = try { (New-Object IO.StreamReader($err.Response.GetResponseStream())).ReadToEnd() } catch { "" }
    Write-Result $false "API (Seller) error: HTTP $code"
    if ($body) { Write-Host "       Body: $body" }
    return @{ Pass=$false; Http=$code; Body=$body }
  }
}

function Test-ApiAutomation {
  param([string]$BaseUrl, [string]$Token, [string]$UniqueCode)

  $autoBase = "$BaseUrl/automation/v1"
  # Step 1: read vendors to get automation vendor_id
  $h1 = @{ Authorization = "Bearer $Token" }
  $h1 = Add-AutomationHeaders -h $h1 -uniqueCode $UniqueCode

  try {
    $vendorsUrl = "$autoBase/vendors"
    $resp1 = Invoke-WebRequest -Method GET -Uri $vendorsUrl -Headers $h1 -TimeoutSec 20 -ErrorAction Stop
    $vendors = $resp1.Content | ConvertFrom-Json
    if (-not $vendors -or -not $vendors.data -or $vendors.data.Count -eq 0) {
      Write-Result $false "API (Automation): no vendors returned"
      return @{ Pass=$false; Http=$resp1.StatusCode; Body=$resp1.Content }
    }
    $vendorId = $vendors.data[0].id
    Write-Result $true "API (Automation): vendors reachable (id=$vendorId)"

    # Step 2: correct endpoint -> /products (NOT /items)
    $listUrl = "$autoBase/vendors/$vendorId/products?page=1"
    $resp2 = Invoke-WebRequest -Method GET -Uri $listUrl -Headers $h1 -TimeoutSec 20 -ErrorAction Stop
    $json2 = $resp2.Content | ConvertFrom-Json
    if ($json2 -and $json2.status -eq $true) {
      $total = 0
      if ($json2.meta -and $json2.meta.pagination -and $json2.meta.pagination.total) {
        $total = [int]$json2.meta.pagination.total
      }
      Write-Result $true "API (Automation): products reachable (total=$total)"
      return @{ Pass=$true; Http=$resp2.StatusCode; Total=$total }
    } else {
      Write-Result $false "API (Automation): unexpected response"
      return @{ Pass=$false; Http=$resp2.StatusCode; Body=$resp2.Content }
    }
  } catch {
    $err = $_.Exception
    $code = if ($err.Response) { [int]$err.Response.StatusCode } else { "-" }
    $body = try { (New-Object IO.StreamReader($err.Response.GetResponseStream())).ReadToEnd() } catch { "" }
    Write-Result $false "API (Automation) error: HTTP $code"
    if ($body) { Write-Host "       Body: $body" }
    return @{ Pass=$false; Http=$code; Body=$body }
  }
}

# --------------------------- Run tests ---------------------------
$results = New-Object System.Collections.Generic.List[psobject]

Write-Host "=== VWare Health Check ===`n"

# DB
$cn = Get-ConnectionString -ConnStringParam $ConnString
$results.Add([pscustomobject]@{ Area="DB";     Detail="Connection";    Result=(Test-Db -ConnStr $cn) })

# Config & Token
$ct = Test-ConfigAndToken -ApiModeParam $ApiMode
$results.Add([pscustomobject]@{ Area="Config"; Detail="Inputs";        Result=$ct })

# API
if ($ct.Pass) {
  if ($ApiMode -eq 'seller') {
    $api = Test-ApiSeller -BaseUrl $ct.BaseUrl -Vendor $ct.Vendor -Token $ct.Token
    $results.Add([pscustomobject]@{ Area="API";  Detail="Seller ProductList"; Result=$api })
  } else {
    $api = Test-ApiAutomation -BaseUrl $ct.BaseUrl -Token $ct.Token -UniqueCode $ct.Unique
    $results.Add([pscustomobject]@{ Area="API";  Detail="Automation Products";   Result=$api })
  }
}

# Summary
$passCount = ($results | Where-Object { $_.Result.Pass }).Count
$failCount = ($results | Where-Object { -not $_.Result.Pass }).Count

Write-Host "`n=== Summary ==="
Write-Host ("Passed: {0}  |  Failed: {1}" -f $passCount, $failCount)

# Save report
$logDir = "C:\Logs"
if (-not (Test-Path $logDir)) { New-Item -ItemType Directory -Path $logDir | Out-Null }
$report = Join-Path $logDir ("VWareHealth-{0}.txt" -f (Get-Date -Format "yyyyMMdd-HHmmss"))

$lines = @()
$lines += "VWare Health Report - $(Get-Date)"
$lines += "RepoRoot: $RepoRoot"
$lines += "Config: $ConfigPath"
$lines += "Config(Dev): $ConfigPathDev"
$lines += "ApiMode: $ApiMode"
$lines += ""
foreach ($r in $results) {
  $ok = if ($r.Result.Pass) { "PASS" } else { "FAIL" }
  $extra = ($r.Result | ConvertTo-Json -Depth 5)
  $lines += ("[{0}] {1} - {2} -> {3}" -f $ok, $r.Area, $r.Detail, $extra)
}
$lines += ""
$lines += ("Summary: Passed={0} Failed={1}" -f $passCount, $failCount)

$lines | Out-File -Encoding UTF8 -LiteralPath $report
Write-Host ("`nReport saved to: {0}" -f $report)
