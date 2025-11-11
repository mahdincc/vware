param(
  [Parameter(Mandatory)]
  [string]$CsvPath,

  [Parameter(Mandatory)]
  [string]$ShopCode,

  [Parameter(Mandatory=$false)]
  [string]$SqlInstance = "localhost",

  [Parameter(Mandatory=$false)]
  [string]$Database = "VWareDB"
)

Write-Host "Loading $CsvPath for shop $ShopCode ..."

# ---------- Read CSV ----------
try {
  $csv = Import-Csv -Path $CsvPath
} catch {
  Write-Error "Failed to read CSV: $($_.Exception.Message)"; exit 1
}
if (-not $csv -or $csv.Count -eq 0) {
  Write-Warning "CSV is empty. Aborting."
  exit 1
}

$batchId = [guid]::NewGuid()
$now     = Get-Date

# ---------- Build DataTable that matches [stg].[SnappShopProducts_Load] ----------
$dt = New-Object System.Data.DataTable
$schema = @(
  @{Name='BatchId';             Type=[Guid]}
  @{Name='ShopCode';            Type=[string]}
  @{Name='ProductNumber';       Type=[string]}
  @{Name='ParentProductNumber'; Type=[string]}
  @{Name='SKU';                 Type=[string]}
  @{Name='Title';               Type=[string]}
  @{Name='TitleEn';             Type=[string]}
  @{Name='Active';              Type=[bool]}
  @{Name='Stock';               Type=[int]}
  @{Name='WarehouseStock';      Type=[int]}
  @{Name='Price';               Type=[decimal]}
  @{Name='BuyBox';              Type=[decimal]}
  @{Name='CreatedAtRaw';        Type=[string]}
  @{Name='CreatedAtParsed';     Type=[DateTime]}
  @{Name='SourcePage';          Type=[int]}
  @{Name='LoadTs';              Type=[DateTime]}
)
foreach ($c in $schema) {
  $null = $dt.Columns.Add((New-Object System.Data.DataColumn $($c.Name), $c.Type))
}

foreach ($r in $csv) {
  $row = $dt.NewRow()
  $row.BatchId             = $batchId
  $row.ShopCode            = $ShopCode
  $row.ProductNumber       = $r.product_number
  $row.ParentProductNumber = $r.parent_product_number
  $row.SKU                 = $r.sku
  $row.Title               = $r.title
  $row.TitleEn             = $r.title_en
  $row.Active              = ($r.active -eq 'True' -or $r.active -eq '1')
  $row.Stock               = [int]$r.stock
  $row.WarehouseStock      = [int]$r.warehouse_stock
  $row.Price               = if ($r.price   -ne '') { [decimal]$r.price }   else { 0 }
  $row.BuyBox              = if ($r.buy_box -ne '') { [decimal]$r.buy_box } else { 0 }
  $row.CreatedAtRaw        = $r.created_at

  if ([string]::IsNullOrWhiteSpace($r.created_at_dt)) {
    $row.CreatedAtParsed = [DBNull]::Value
  } else {
    try {
      $row.CreatedAtParsed = [datetime]$r.created_at_dt
    } catch {
      $fmt = @("yyyy-MM-dd HH:mm:ss","yyyy-MM-ddTHH:mm:ss","yyyy/MM/dd HH:mm:ss","MM/dd/yyyy HH:mm:ss")
      try {
        $row.CreatedAtParsed = [datetime]::ParseExact($r.created_at_dt, $fmt, $null, [System.Globalization.DateTimeStyles]::AssumeLocal)
      } catch {
        $row.CreatedAtParsed = [DBNull]::Value
      }
    }
  }

  $row.SourcePage = [int]$r.page
  $row.LoadTs     = $now
  $null = $dt.Rows.Add($row)
}

# ---------- Bulk copy ----------
$cs = "Server=$SqlInstance;Database=$Database;Integrated Security=True;TrustServerCertificate=True"
$bulk = New-Object Data.SqlClient.SqlBulkCopy($cs)
$bulk.DestinationTableName = "[stg].[SnappShopProducts_Load]"

# Explicit 1:1 mappings (column names match)
foreach ($c in $dt.Columns.ColumnName) { $null = $bulk.ColumnMappings.Add($c, $c) }

# Optional: show destination columns to catch mismatches fast
$cn = New-Object Data.SqlClient.SqlConnection $cs
$cn.Open()
$cmd = $cn.CreateCommand()
$cmd.CommandText = "SELECT name FROM sys.columns WHERE object_id = OBJECT_ID('stg.SnappShopProducts_Load') ORDER BY column_id;"
$rdr = $cmd.ExecuteReader()
$destCols = New-Object System.Collections.Generic.List[string]
while ($rdr.Read()) { $destCols.Add($rdr.GetString(0)) }
$rdr.Close()
$cn.Close()

Write-Host "Destination columns: $($destCols -join ', ')"
Write-Host "DataTable columns   : $($dt.Columns.ColumnName -join ', ')"

try {
  $bulk.WriteToServer($dt)
  Write-Host "Inserted $($dt.Rows.Count) rows to staging for batch $batchId"
} finally {
  $bulk.Close()
}

# ---------- Upsert call ----------
$procCandidates = @(
  "stg.usp_SnappshopProducts_Upsert",
  "stg.SnappShop_UpsertBatch"
)

$invoked = $false
foreach ($p in $procCandidates) {
  $q = "IF OBJECT_ID(N'$p', N'P') IS NOT NULL EXEC $p @BatchId = N'$batchId', @ShopCode = N'$ShopCode';"
  try {
    Invoke-Sqlcmd -ServerInstance $SqlInstance -Database $Database -Query $q -ErrorAction Stop | Out-Null
    Write-Host "Called: $p"
    $invoked = $true
    break
  } catch { }
}

if (-not $invoked) {
  Write-Warning "No known upsert proc found. Staging is loaded; create one of: $($procCandidates -join ', ')"
} else {
  Write-Host "Upsert complete for $ShopCode"
}
