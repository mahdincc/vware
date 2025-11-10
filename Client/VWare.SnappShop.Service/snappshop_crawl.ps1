# --- Resolve script root even if invoked by Task Scheduler or dot-run ---
# Prefer $PSScriptRoot (set when a script file is running).
# Fall back to the script path, then finally to an explicit folder.
$__possibleRoot = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($__possibleRoot)) {
  $__possibleRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
}
if ([string]::IsNullOrWhiteSpace($__possibleRoot)) {
  # LAST RESORT: hardcode your service folder
  $__possibleRoot = "D:\Games\V Ware\codex\VWare\Client\VWare.SnappShop.Service"
}

Set-Location -Path $__possibleRoot

# Ensure output folders exist
New-Item -ItemType Directory -Force -Path ".\logs"     | Out-Null
New-Item -ItemType Directory -Force -Path ".\exports"  | Out-Null

# Timestamped output file paths
$ts       = Get-Date -Format "yyyyMMdd_HHmm"
$rawJsonl = Join-Path $__possibleRoot "exports\snappshop_pages_$ts.jsonl"
$metaCsv  = Join-Path $__possibleRoot "exports\snappshop_pages_meta_$ts.csv"
$cleanCsv = Join-Path $__possibleRoot "exports\snappshop_products_clean_$ts.csv"

# Start a log per run
Start-Transcript -Path (Join-Path $__possibleRoot "logs\crawl_$ts.log") -Append | Out-Null


# ---------- CONFIG ----------
$BASE_URL = "http://localhost:1360"
$SHOP     = "q7eWZN"
$TOKEN    = "eyJ0eXAiOiJKV1QiLCJhbGciOiJSUzI1NiJ9.eyJhdWQiOiIxMDQiLCJqdGkiOiI0NTM2MmFiZGExMjkzN2I1NWI2ODAxZjI3NjM5NGJhNzFkMDljZDBlMTY4ODQwYmNmMDM0ZWE1YzMwNjFhNzdjNzM2M2Y3NzMzMWZiMjg3MCIsImlhdCI6MTc2MjQ0MTQ5MC41Nzk0ODcsIm5iZiI6MTc2MjQ0MTQ5MC41Nzk0ODksImV4cCI6MTc5Mzk3NzQ5MC41NzA2MDIsInN1YiI6IjU1NyIsInNjb3BlcyI6W119.P4EBprz22dTG8yV8AenAEyULs6wocMIjXV8__t7Ah1KWyMlskpRkDh2lXsYPd2VyaU-lk02ycd48QTDf9xc5Y9yBjnQKRd6BD5ljceHdbE1Q4ILmfCEPZ7TQk8EPpJuhkg-4oOx3-5QUy-SGGUYv6vpf5Q9osMcFwTtYhCjTV8BS6hVKPJP0COFqoh6rHAnO8S_SRegkIJlxudZP66oegcce3q6PcNLN_K39lUGprPlQNS2BOAW5PmunCeDF9IMLOaY3ZxvNrwoNT0khSFIxE5sWLrNDzM2kyW-N0f4WU9fQSIqkdCJrr1o_rBtRBrivVLbgpsgwQF29g0pvPzILqmN9HAMlrws1bH2Dx8PTH7s-llLTAubsysfau8_X8BwECrZlDKsqqgcjM-ejHpi-wuFqr7NwOy-uT3XAnb4DD2_ovMW0ijali8hG44O4Z5nH3FSkWVmgdDmoxEr3LPrYC18L4ly1UOtOiMIHmQRubfy-knvOEuP9hlwlPkTHBDXioiuVPARVuroDgjlDBGBPPa5GpywlLtKSsfnyLVvyAO-NL70Evu_XLBULp7X_ruTOC7Re5919RS-pvZ2WhYjN2R2LgObiIHhe8p8o8st2Q0HAcPAg5JtNlUBhojnLTzidjNNqkDo0jeEU9wj8zA0Skoz-te0R88RQAQDZzqfxl3E"             # <- paste your token
$UA       = "SNV_q7eWZN52fp6tqZ3wVD"

$OUT_DIR  = ".\snappshop_out"
$MAXPAGES = 2000
$BASE_MS  = 600

# ---------- INIT ----------
$null = New-Item -ItemType Directory -Path $OUT_DIR -Force
$ts    = Get-Date -Format "yyyyMMdd_HHmmss"
$rawJL = Join-Path $OUT_DIR "pages_$($SHOP)_$ts.jsonl"
$log   = Join-Path $OUT_DIR "run_$($SHOP)_$ts.log"

$headers = @{
  Authorization = "Bearer $TOKEN"
  "User-Agent"  = $UA
  Accept        = "application/json"
}

# ---------- HELPERS ----------
function Invoke-WithBackoff {
  param([string]$Url)
  $try = 0; $maxTry = 7; $delay = $BASE_MS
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

# ---------- CRAWL ----------
$all = @()
$page = 1
while ($page -le $MAXPAGES) {
  $url = "$BASE_URL/api/snappshop/products/$SHOP?page=$page"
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
  Start-Sleep -Milliseconds ($BASE_MS + (Get-Random -Min 120 -Max 420))
  if ($items.Count -lt 20) { break }
  $page++
}

"[INFO] total_items=$($all.Count)" | Add-Content $log

# ---------- CLEAN / DEDUPE ----------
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

# ---------- EXPORTS ----------
$csvMain   = Join-Path $OUT_DIR "products_clean_$($SHOP)_$ts.csv"
$csvMissBB = Join-Path $OUT_DIR "missing_buybox_$($SHOP)_$ts.csv"
$csvOutl   = Join-Path $OUT_DIR "price_over_bb_$($SHOP)_$ts.csv"
$csvDead   = Join-Path $OUT_DIR "dead_parents_$($SHOP)_$ts.csv"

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

"`n=== SUMMARY ==="            | Add-Content $log
"CSV main      : $csvMain"     | Add-Content $log
"Missing BB    : $($missingBB.Count)  -> $csvMissBB" | Add-Content $log
"Price>BuyBox  : $($priceOutliers.Count) -> $csvOutl" | Add-Content $log
"Dead parents  : $($deadParents.Count)   -> $csvDead" | Add-Content $log

"Done. Output folder: $OUT_DIR"
