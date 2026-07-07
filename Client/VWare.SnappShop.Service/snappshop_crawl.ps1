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
  [int]$BaseDelayMs = 600,

  # OPTIONAL: pass token explicitly; else use env var
  [Parameter(Mandatory=$false)]
  [string]$Token
)
Write-Host "STOPPED: این اسکریپت موقتاً غیرفعال شده."
return

# --- Resolve script root (Scheduler-safe) ---
$__root = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($__root)) { $__root = Split-Path -Parent $MyInvocation.MyCommand.Path }
if ([string]::IsNullOrWhiteSpace($__root)) { $__root = "D:\Games\V_Ware\codex\VWare\Client\VWare.SnappShop.Service" }
Set-Location -Path $__root

# --- Output folders ---
$null = New-Item -ItemType Directory -Force -Path ".\logs"          | Out-Null
$null = New-Item -ItemType Directory -Force -Path ".\exports"       | Out-Null
$null = New-Item -ItemType Directory -Force -Path ".\snappshop_out" | Out-Null

# --- housekeeping: rotate old outputs (AFTER root is known) ---
function Rotate-OldFiles {
  param([string]$dir, [int]$days=14)
  if (-not (Test-Path $dir)) { return }
  Get-ChildItem -Path $dir -File -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$days) } |
    ForEach-Object { Remove-Item -Path $_.FullName -Force -ErrorAction SilentlyContinue }
}
$keepDays = 14
Rotate-OldFiles -dir (Join-Path $__root "logs")          -days $keepDays
Rotate-OldFiles -dir (Join-Path $__root "snappshop_out") -days $keepDays

# --- Config ---
$BASE_URL = "http://localhost:1360"
$UA       = "REPLACE_WITH_UNIQUE_CODE"

# Token precedence: CLI -Token > env:SNAPPSHOP_TOKEN
$TOKEN = if (-not [string]::IsNullOrWhiteSpace($Token)) { $Token } else { $env:SNAPPSHOP_TOKEN }
if ([string]::IsNullOrWhiteSpace($TOKEN)) { throw "SNAPPSHOP_TOKEN is empty. Set env var or pass -Token." }

# Guard for ShopCode
if ([string]::IsNullOrWhiteSpace($ShopCode)) { throw "ShopCode is empty. Pass -ShopCode q7eWZN or set a default." }

# --- Files (timestamped) ---
$ts     = Get-Date -Format "yyyyMMdd_HHmmss"
$outDir = ".\snappshop_out"
$rawJL  = Join-Path $outDir "pages_${ShopCode}_$ts.jsonl"
$log    = Join-Path $outDir "run_${ShopCode}_$ts.log"

Start-Transcript -Path (Join-Path ".\logs" "crawl_$ts.log") -Append | Out-Null
"[{0}] Start crawl base={1} shop={2} startPage={3} maxPages={4}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $BASE_URL, $ShopCode, $StartPage, $MaxPages | Add-Content $log
"[INFO] token.len={0}, ua={1}" -f $TOKEN.Length, $UA | Add-Content $log

$headers = @{
  Authorization = "Bearer $TOKEN"
  "User-Agent"  = $UA
  Accept        = "application/json"
}

# --- Helpers ---

function Invoke-WithBackoff {
  param(
    [Parameter(Mandatory)][string]$Url
  )

  $try    = 0
  $maxTry = 7
  $delay  = $BaseDelayMs

  while ($true) {
    $status = $null
    try {
      # استفاده از Invoke-WebRequest برای کنترل دقیق status code
      $resp = Invoke-WebRequest -Uri $Url -Headers $headers -Method GET -TimeoutSec 60
      $status = [int]$resp.StatusCode

      if ($status -eq 429 -and $try -lt $maxTry) {
        $sleepMs = [Math]::Min(45000, [int]($delay * [Math]::Pow(1.8, $try)) + (Get-Random -Min 120 -Max 600))
        "[WARN] 429 at $Url, sleeping ${sleepMs}ms (try=$try)" | Add-Content $log
        Start-Sleep -Milliseconds $sleepMs
        $try++
        continue
      }

      if ($status -lt 200 -or $status -ge 300) {
        throw "HTTP $status"
      }

      if ([string]::IsNullOrWhiteSpace($resp.Content)) {
        return $null
      }

      # تبدیل JSON به object
      return $resp.Content | ConvertFrom-Json
    }
    catch {
      $ex = $_.Exception

      # اگر Response داریم، status واقعی را از آن دربیاور
      if ($null -eq $status -and $ex -and $ex.Response) {
        try { $status = [int]$ex.Response.StatusCode } catch { $status = -1 }
      }
      if ($null -eq $status) { $status = -1 }

      # اگر ۴۲۹ و هنوز تلاش باقی مانده، دوباره امتحان کن
      if ($status -eq 429 -and $try -lt $maxTry) {
        $sleepMs = [Math]::Min(45000, [int]($delay * [Math]::Pow(1.8, $try)) + (Get-Random -Min 120 -Max 600))
        "[WARN] 429 (exception) at $Url, sleeping ${sleepMs}ms (try=$try)" | Add-Content $log
        Start-Sleep -Milliseconds $sleepMs
        $try++
        continue
      }

      # لاگ واضح و بعد throw
      $msg = "Fetch failed ($Url) status=$status message=$($ex.Message)"
      "[ERR] $msg" | Add-Content $log
      throw [System.Exception]::new($msg, $ex)
    }
  }
}

function Flatten-Items {
  param($payload, [int]$page)

  # اگر payload از نوع wrapper با property body بود، JSON داخلی را parse کن
  $json = $null
  if ($payload -and ($payload | Get-Member -Name body -MemberType NoteProperty -ErrorAction SilentlyContinue)) {
    try { $json = $payload.body | ConvertFrom-Json } catch { $json = $null }
  } else {
    $json = $payload
  }

  if (-not $json -or -not $json.data) { return @() }

  $rows = @()
  foreach ($it in $json.data) {
    $dt = $null
    try { $dt = Get-Date $it.created_at } catch { $dt = $null }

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

# --- CRAWL ---
$all  = @()
$page = [math]::Max(1, $StartPage)

$base = if ([string]::IsNullOrWhiteSpace($BASE_URL)) { "http://localhost:1360" } else { $BASE_URL }
$base = $base.TrimEnd('/')

while ($page -le $MaxPages) {
  $esc = [Uri]::EscapeDataString($ShopCode)
  $url = ("{0}/api/snappshop/products/{1}?page={2}" -f $base, $esc, $page)
  "[DEBUG] GET $url" | Add-Content $log

  try {
    $r = Invoke-WithBackoff -Url $url
  } catch {
    # اینجا الان پیام کامل (با status واقعی و متن خطا) لاگ شده
    break
  }

  # keep raw one-line payload if available
  try { $r | ConvertTo-Json -Depth 40 -Compress | Add-Content -Path $rawJL -Encoding UTF8 } catch {}

  $items = @()
  try { $items = Flatten-Items -payload $r -page $page } catch { $items = @() }

  "[INFO] page=$page  items=$($items.Count)" | Add-Content $log
  $all += $items

  Start-Sleep -Milliseconds ($BaseDelayMs + (Get-Random -Min 120 -Max 420))
  if ($items.Count -lt 20) { break }
  $page++
}

"[INFO] total_items=$($all.Count)" | Add-Content $log

# --- Clean / Dedupe ---
# قبلاً فقط روی active=true فیلتر می‌کردیم و چون Snappshop برای اغلب آیتم‌ها active=false می‌فرستد،
# عملاً همه‌ی ردیف‌ها حذف می‌شد.
# برای تحلیل و قیمت‌گذاری، فعلاً همه‌ی ردیف‌ها را نگه می‌داریم.
$active = $all  # اگر بعداً نیاز شد می‌توانیم شرط هوشمندانه‌تری اضافه کنیم (مثلاً بر اساس stock/price)

$dedup = $active |
  Group-Object product_number |
  ForEach-Object {
    $_.Group |
      Sort-Object @{ e = { $_.created_at_dt }; Descending = $true },
                   @{ e = { $_.buy_box       }; Descending = $true } |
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
