param(
  [Parameter(Mandatory)]
  [string]$CsvPath,

  [Parameter(Mandatory)]
  [string]$ShopCode,

  [Parameter(Mandatory=$false)]
  [string]$SqlInstance = "localhost",

  [Parameter(Mandatory=$false)]
  [string]$Database = "VWare"
)

# --- Stage: import CSV ---
Write-Host "Loading $CsvPath for shop $ShopCode ..."
$batchId = [guid]::NewGuid()

# Prepare SQL bulk import connection
$csv = Import-Csv -Path $CsvPath
if ($csv.Count -eq 0) {
  Write-Warning "CSV is empty, aborting."
  exit
}

# Create table-valued parameter for faster load
$dt = New-Object System.Data.DataTable
$cols = @(
  'BatchId','ShopCode','ProductNumber','ParentProductNumber','SKU','Title','TitleEn','Active',
  'Stock','WarehouseStock','Price','BuyBox','CreatedAtRaw','CreatedAtParsed','SourcePage'
)
foreach ($c in $cols) { $null = $dt.Columns.Add($c) }

foreach ($r in $csv) {
  $row = $dt.NewRow()
  $row.BatchId = $batchId
  $row.ShopCode = $ShopCode
  $row.ProductNumber = $r.product_number
  $row.ParentProductNumber = $r.parent_product_number
  $row.SKU = $r.sku
  $row.Title = $r.title
  $row.TitleEn = $r.title_en
  $row.Active = if ($r.active -eq 'True') { 1 } else { 0 }
  $row.Stock = $r.stock
  $row.WarehouseStock = $r.warehouse_stock
  $row.Price = $r.price
  $row.BuyBox = $r.buy_box
  $row.CreatedAtRaw = $r.created_at
  $row.CreatedAtParsed = $r.created_at_dt
  $row.SourcePage = $r.page
  $dt.Rows.Add($row)
}

# Bulk copy into staging
$cs = "Server=$SqlInstance;Database=$Database;Integrated Security=True;TrustServerCertificate=True"
$bulk = New-Object Data.SqlClient.SqlBulkCopy($cs)
$bulk.DestinationTableName = "stg.SnappshopProducts_Load"
$bulk.WriteToServer($dt)
Write-Host "Inserted $($dt.Rows.Count) rows to staging for batch $batchId"

# --- Merge into final table ---
$query = "EXEC stg.usp_SnappshopProducts_Upsert @BatchId = '$batchId', @ShopCode = '$ShopCode';"
Invoke-Sqlcmd -ServerInstance $SqlInstance -Database $Database -Query $query -TrustServerCertificate
Write-Host "Upsert complete for $ShopCode"
