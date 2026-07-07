/*
QA query pack for VWareCrawlerDB

Parameters (set as needed):
  @RunId        - run id from OptionsJson.runId (matches crawler logs)
  @FromUtc/@ToUtc
  @Shop         - integer enum value for Domains.Enums.Shop
  @Environment  - OptionsJson.environment
  @Source       - CrawlerRuns.Source (Live/Fixtures/Seeds)
*/
DECLARE @RunId NVARCHAR(64) = NULL;
DECLARE @FromUtc DATETIME2 = DATEADD(day, -7, SYSUTCDATETIME());
DECLARE @ToUtc DATETIME2 = SYSUTCDATETIME();
DECLARE @Shop INT = NULL;
DECLARE @Environment NVARCHAR(32) = NULL;
DECLARE @Source NVARCHAR(32) = NULL;

IF OBJECT_ID('tempdb..#Runs') IS NOT NULL DROP TABLE #Runs;

SELECT r.*,
       JSON_VALUE(r.OptionsJson, '$.runId') AS RunId,
       JSON_VALUE(r.OptionsJson, '$.environment') AS Environment,
       JSON_VALUE(r.OptionsJson, '$.correlationId') AS CorrelationId,
       JSON_VALUE(r.OptionsJson, '$.isSmokeRun') AS IsSmokeRun
INTO #Runs
FROM CrawlerRuns r
WHERE (@FromUtc IS NULL OR r.StartedAtUtc >= @FromUtc)
  AND (@ToUtc IS NULL OR r.StartedAtUtc < @ToUtc)
  AND (@Shop IS NULL OR r.Shop = @Shop)
  AND (@Source IS NULL OR r.Source = @Source)
  AND (@RunId IS NULL OR JSON_VALUE(r.OptionsJson, '$.runId') = @RunId)
  AND (@Environment IS NULL OR JSON_VALUE(r.OptionsJson, '$.environment') = @Environment);

-- 1) Latest runs summary
SELECT TOP (50)
    RunId,
    Id AS RunDbId,
    Source,
    Shop,
    Status,
    StartedAtUtc,
    CompletedAtUtc,
    TotalPages,
    SuccessCount,
    FailureCount
FROM #Runs
ORDER BY StartedAtUtc DESC;

-- 2) Success/failure rates per shop + source
SELECT
    Shop,
    Source,
    COUNT(*) AS RunCount,
    SUM(TotalPages) AS TotalPages,
    SUM(SuccessCount) AS SuccessCount,
    SUM(FailureCount) AS FailureCount,
    CAST(SUM(SuccessCount) AS decimal(18, 4)) / NULLIF(SUM(TotalPages), 0) AS SuccessRate
FROM #Runs
GROUP BY Shop, Source
ORDER BY SuccessRate DESC;

-- 3) Per-shop failure reasons (CrawlerPages)
SELECT
    r.Shop,
    r.Source,
    CASE
        WHEN p.ErrorType = 1 THEN 'Network'
        WHEN p.ErrorType = 2 THEN 'Http'
        WHEN p.ErrorType = 3 THEN 'Parse'
        WHEN p.ErrorType = 4 THEN 'Blocked'
        WHEN p.ErrorType = 5 THEN 'Timeout'
        WHEN p.ErrorType = 6 THEN 'Unknown'
        ELSE 'None'
    END AS ErrorTypeLabel,
    p.HttpStatusCode,
    COUNT(*) AS FailureCount
FROM CrawlerPages p
JOIN #Runs r ON r.Id = p.CrawlerRunId
WHERE p.ErrorType <> 0
GROUP BY r.Shop, r.Source, p.ErrorType, p.HttpStatusCode
ORDER BY FailureCount DESC;

-- 4) Duplicate normalized items (should be empty because of unique index)
SELECT
    i.SourceShop,
    i.SourceUrl,
    i.VariantKey,
    COUNT(*) AS DuplicateCount
FROM CrawlerNormalizedItems i
JOIN #Runs r ON r.Id = i.CrawlerRunId
GROUP BY i.SourceShop, i.SourceUrl, i.VariantKey
HAVING COUNT(*) > 1;

-- 5) Missing keys (VariantKey, SourceUrl, ExternalId/SKU)
SELECT TOP (100)
    i.*
FROM CrawlerNormalizedItems i
JOIN #Runs r ON r.Id = i.CrawlerRunId
WHERE i.SourceUrl IS NULL
   OR LTRIM(RTRIM(i.SourceUrl)) = ''
   OR i.VariantKey IS NULL
   OR LTRIM(RTRIM(i.VariantKey)) = ''
   OR i.ExternalId IS NULL
   OR LTRIM(RTRIM(i.ExternalId)) = ''
ORDER BY i.CapturedAtUtc DESC;

-- 6) Duplicates by UrlHash (computed) per run
SELECT
    p.CrawlerRunId,
    p.SourceShop,
    CONVERT(varchar(40), HASHBYTES('SHA1', p.SourceUrl), 2) AS UrlHash,
    COUNT(*) AS UrlHashCount
FROM CrawlerPages p
JOIN #Runs r ON r.Id = p.CrawlerRunId
GROUP BY p.CrawlerRunId, p.SourceShop, CONVERT(varchar(40), HASHBYTES('SHA1', p.SourceUrl), 2)
HAVING COUNT(*) > 1
ORDER BY UrlHashCount DESC;

-- 7) Suspicious prices (zero/negative or > 5x median per shop)
WITH Items AS (
    SELECT
        i.SourceShop,
        i.SourceUrl,
        i.VariantKey,
        i.Price,
        i.Currency,
        i.CapturedAtUtc
    FROM CrawlerNormalizedItems i
    JOIN #Runs r ON r.Id = i.CrawlerRunId
    WHERE i.Price IS NOT NULL
),
Stats AS (
    SELECT DISTINCT
        SourceShop,
        PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY Price) OVER (PARTITION BY SourceShop) AS MedianPrice
    FROM Items
)
SELECT
    i.SourceShop,
    i.SourceUrl,
    i.VariantKey,
    i.Price,
    i.Currency,
    s.MedianPrice
FROM Items i
JOIN Stats s ON s.SourceShop = i.SourceShop
WHERE i.Price <= 0
   OR i.Price > s.MedianPrice * 5
ORDER BY i.Price DESC;

-- 8) Run duration metrics
SELECT
    RunId,
    Id AS RunDbId,
    Source,
    Shop,
    StartedAtUtc,
    CompletedAtUtc,
    DATEDIFF(MILLISECOND, StartedAtUtc, CompletedAtUtc) AS RunDurationMs,
    TotalPages,
    SuccessCount,
    FailureCount
FROM #Runs
WHERE CompletedAtUtc IS NOT NULL
ORDER BY RunDurationMs DESC;

-- 9) Retry approximation per URL (multiple captured pages per run/url)
SELECT
    p.CrawlerRunId,
    p.SourceShop,
    p.SourceUrl,
    COUNT(*) - 1 AS RetryCount
FROM CrawlerPages p
JOIN #Runs r ON r.Id = p.CrawlerRunId
GROUP BY p.CrawlerRunId, p.SourceShop, p.SourceUrl
HAVING COUNT(*) > 1
ORDER BY RetryCount DESC;

-- 10) Integrity checks: summary counters vs rows
SELECT
    r.RunId,
    r.Id AS RunDbId,
    r.TotalPages,
    r.SuccessCount,
    r.FailureCount,
    COUNT(p.Id) AS PageRows,
    (r.SuccessCount + r.FailureCount) AS CountedTotal
FROM #Runs r
LEFT JOIN CrawlerPages p ON p.CrawlerRunId = r.Id
GROUP BY r.RunId, r.Id, r.TotalPages, r.SuccessCount, r.FailureCount
HAVING r.TotalPages <> COUNT(p.Id)
    OR r.TotalPages <> (r.SuccessCount + r.FailureCount)
ORDER BY r.TotalPages DESC;
