param(
  [Parameter(Mandatory=$false)]
  [ValidateNotNullOrEmpty()]
  [string]$ShopCode = "q7eWZN",

  [Parameter(Mandatory=$false)]
  [ValidateRange(1, 100000)]
  [int]$StartPage = 1,

  [Parameter(Mandatory=$false)]
  [ValidateRange(1, 100000)]
  [int]$MaxPages  = 2000,

  [Parameter(Mandatory=$false)]
  [ValidateRange(100, 60000)]
  [int]$BaseDelayMs = 600
)

# --- Resolve script root (Scheduler-safe) ---
$__root = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($__root)) {
  $__root = Split-Path -Parent $MyInvocation.MyCommand.Path
}
if ([string]::IsNullOrWhiteSpace($__root)) {
  $__root = "D:\Games\V Ware\codex\VWare\Client\VWare.SnappShop.Service"
}
Set-Location -Path $__root

# --- Output folders ---
$null = New-Item -ItemType Directory -Force -Path ".\logs"    | Out-Null
$null = New-Item -ItemType Directory -Force -Path ".\exports" | Out-Null
$null = New-Item -ItemType Directory -Force -Path ".\snappshop_out" | Out-Null


# --- Config ---
$BASE_URL = "http://localhost:1360"
$UA       = "SNV_q7eWZN52fp6tqZ3wVD"

# Token precedence: environment variable only (no hard-coded fallback)
$TOKEN = $env:eyJ0eXAiOiJKV1QiLCJhbGciOiJSUzI1NiJ9.eyJhdWQiOiIxMDQiLCJqdGkiOiI0NTM2MmFiZGExMjkzN2I1NWI2ODAxZjI3NjM5NGJhNzFkMDljZDBlMTY4ODQwYmNmMDM0ZWE1YzMwNjFhNzdjNzM2M2Y3NzMzMWZiMjg3MCIsImlhdCI6MTc2MjQ0MTQ5MC41Nzk0ODcsIm5iZiI6MTc2MjQ0MTQ5MC41Nzk0ODksImV4cCI6MTc5Mzk3NzQ5MC41NzA2MDIsInN1YiI6IjU1NyIsInNjb3BlcyI6W119.P4EBprz22dTG8yV8AenAEyULs6wocMIjXV8__t7Ah1KWyMlskpRkDh2lXsYPd2VyaU-lk02ycd48QTDf9xc5Y9yBjnQKRd6BD5ljceHdbE1Q4ILmfCEPZ7TQk8EPpJuhkg-4oOx3-5QUy-SGGUYv6vpf5Q9osMcFwTtYhCjTV8BS6hVKPJP0COFqoh6rHAnO8S_SRegkIJlxudZP66oegcce3q6PcNLN_K39lUGprPlQNS2BOAW5PmunCeDF9IMLOaY3ZxvNrwoNT0khSFIxE5sWLrNDzM2kyW-N0f4WU9fQSIqkdCJrr1o_rBtRBrivVLbgpsgwQF29g0pvPzILqmN9HAMlrws1bH2Dx8PTH7s-llLTAubsysfau8_X8BwECrZlDKsqqgcjM-ejHpi-wuFqr7NwOy-uT3XAnb4DD2_ovMW0ijali8hG44O4Z5nH3FSkWVmgdDmoxEr3LPrYC18L4ly1UOtOiMIHmQRubfy-knvOEuP9hlwlPkTHBDXioiuVPARVuroDgjlDBGBPPa5GpywlLtKSsfnyLVvyAO-NL70Evu_XLBULp7X_ruTOC7Re5919RS-pvZ2WhYjN2R2LgObiIHhe8p8o8st2Q0HAcPAg5JtNlUBhojnLTzidjNNqkDo0jeEU9wj8zA0Skoz-te0R88RQAQDZzqfxl3E
if ([string]::IsNullOrWhiteSpace($TOKEN)) {
  throw "SNAPPSHOP_TOKEN is empty. Set it before running."
}



# Guard for ShopCode (this is what caused your 422)
if ([string]::IsNullOrWhiteSpace($ShopCode)) {
  throw "ShopCode is empty. Pass -ShopCode q7eWZN or set a default."
}

# --- Files (timestamped) ---
$ts     = Get-Date -Format "yyyyMMdd_HHmmss"
$outDir = ".\snappshop_out"
$rawJL  = Join-Path $outDir "pages_${ShopCode}_$ts.jsonl"
$log    = Join-Path $outDir "run_${ShopCode}_$ts.log"

Start-Transcript -Path (Join-Path ".\logs" "crawl_$ts.log") -Append | Out-Null
"[{0}] Start crawl base={1} shop={2} startPage={3} maxPages={4}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $BASE_URL, $ShopCode, $StartPage, $MaxPages | Add-Content $log
if ($TOKEN) { "[INFO] token.len={0}, ua={1}" -f $TOKEN.Length, $UA | Add-Content $log } else { "[WARN] No token present" | Add-Content $log }

$headers = @{
  Authorization = if ($TOKEN) { "Bearer $TOKEN" } else { "" }
  "User-Agent"  = $UA
  Accept        = "application/json"
} | Where-Object { $_.Value -ne "" }  # strip empty Authorization

# --- Helpers ---
function Invoke-WithBackoff {
  param([Parameter(Mandatory)][string]$Url)
  $try=0; $maxTry=7; $delay=$BaseDelayMs
  while ($true) {
    try {
      $resp = Invoke-RestMethod -Uri $Url -Headers $headers -Method GET -TimeoutSec 60
      if ($resp.ok -and $resp.statusCode -eq 200) { return $resp }
      $status = $resp.statusCode
    } catch {
      $status = -1
      $resp = $null
    }
    if ($status -eq 429 -and $try -lt $maxTry) {
      $sleepMs = [Math]::Min(45000, [int]($delay * [Math]::Pow(1.8, $try)) + (Get-Random -Min 120 -Max 600))
      Start-Sleep -Milliseconds $sleepMs
      $try++; continue
    }
    throw "Fetch failed ($Url) status=$status"
  }
}

function Flatten-Items {
  param($payload, [int]$page)
  try { $json = $payload.body | ConvertFrom-Json } catch { return @() }
  if (-not $json.data) { return @() }
  $rows = @()
  foreach ($it in $json.data) {
    $dt = $null; try { $dt = Get-Date $it.created_at } catch { $dt = $null }
    $rows += [pscustomobject]@{
      page                  = $page
      id                    = $it.id
      sku                   = $it.sku
      product_number        = $it.product_number
      parent_product_number = $it.parent_product_number
      active                = [bool]$it.active
      stock                 = [int]($it.stock -as [int])
      warehouse_stock       = [int]($it.warehouse_stock -as [int])
      price                 = [double]($it.price -as [double])
      buy_box               = [double]($it.buy_box -as [double])
      title                 = $it.title
      title_en              = $it.title_en
      created_at            = $it.created_at
      created_at_dt         = $dt
    }
  }
  return $rows
}

# --- Crawl ---
$all  = @()
$page = [math]::Max(1, $StartPage)

while ($page -le $MaxPages) {
  # Build URL safely to avoid the '/=1' glitch
  $url = "$BASE_URL/api/snappshop/products/$ShopCode?page=$page"
  "[DEBUG] GET $url" | Add-Content $log

  try {
    $r = Invoke-WithBackoff -Url $url
  } catch {
    "[ERR] $($_.Exception.Message)" | Add-Content $log
    break
  }

  # keep raw one-line payload
  $r | ConvertTo-Json -Depth 40 -Compress | Add-Content -Path $rawJL -Encoding UTF8

  # flatten
  $items = @()
  try { $items = Flatten-Items -payload $r -page $page } catch { $items = @() }

  "[INFO] page=$page  items=$($items.Count)" | Add-Content $log
  $all += $items

  # throttle & naive stop
  Start-Sleep -Milliseconds ($BaseDelayMs + (Get-Random -Min 120 -Max 420))
  if ($items.Count -lt 20) { break }
  $page++
}

"[INFO] total_items=$($all.Count)" | Add-Content $log

# --- Clean / Dedupe ---
$active = $all | Where-Object { $_.active }
$dedup = $active |
  Group-Object product_number |
  ForEach-Object {
    $_.Group |
      Sort-Object @{e={ $_.created_at_dt }; desc=$true},
                   @{e={ $_.buy_box       }; desc=$true} |
      Select-Object -First 1
  }
$clean = $dedup | Sort-Object parent_product_number, product_number

# --- Exports ---
$csvMain   = Join-Path $outDir "products_clean_${ShopCode}_$ts.csv"
$csvMissBB = Join-Path $outDir "missing_buybox_${ShopCode}_$ts.csv"
$csvOutl   = Join-Path $outDir "price_over_bb_${ShopCode}_$ts.csv"
$csvDead   = Join-Path $outDir "dead_parents_${ShopCode}_$ts.csv"

$clean |
  Select-Object product_number,sku,title,title_en,active,stock,warehouse_stock,price,buy_box,created_at_dt,created_at,id,page,parent_product_number |
  Export-Csv -NoTypeInformation -Encoding UTF8 -Path $csvMain

$missingBB     = $clean | Where-Object { -not $_.buy_box -or $_.buy_box -le 0 }
$priceOutliers = $clean | Where-Object { $_.price -gt 0 -and $_.buy_box -gt 0 -and ($_.price -gt ($_.buy_box * 1.15)) }
$deadParents   = $active |
  Group-Object parent_product_number |
  Where-Object { ($_.Group | Where-Object { $_.stock -gt 0 -or $_.warehouse_stock -gt 0 }).Count -eq 0 } |
  ForEach-Object {
    $g = $_.Group
    [pscustomobject]@{
      parent_product_number = $_.Name
      variants              = $g.Count
      any_price             = ($g | Where-Object { $_.price   -gt 0 }).Count
      any_buy_box           = ($g | Where-Object { $_.buy_box -gt 0 }).Count
      sample_sku            = ($g | Select-Object -First 1).sku
      sample_title          = ($g | Select-Object -First 1).title
      newest_created_at     = ($g | Sort-Object created_at_dt -Descending | Select-Object -First 1).created_at_dt
    }
  } | Sort-Object newest_created_at -Descending

$missingBB     | Export-Csv -NoTypeInformation -Encoding UTF8 -Path $csvMissBB
$priceOutliers | Export-Csv -NoTypeInformation -Encoding UTF8 -Path $csvOutl
$deadParents   | Export-Csv -NoTypeInformation -Encoding UTF8 -Path $csvDead

"`n=== SUMMARY ===" | Add-Content $log
"CSV main      : $csvMain (rows=$($clean.Count))" | Add-Content $log
"Missing BB    : $($missingBB.Count) -> $csvMissBB" | Add-Content $log
"Price>BuyBox  : $($priceOutliers.Count) -> $csvOutl" | Add-Content $log
"Dead parents  : $($deadParents.Count) -> $csvDead" | Add-Content $log

"Done. Output folder: $outDir"
Stop-Transcript | Out-Null
