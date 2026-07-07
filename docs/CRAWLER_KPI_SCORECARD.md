# Crawler KPI Scorecard Template

> Per-run scorecard showing what a healthy crawl run looks like.
> Use this template to audit each crawl run against KPI targets.

---

## Run Metadata

| Field | Value |
|-------|-------|
| **Run ID** | `{RunId}` |
| **Correlation ID** | `{CorrelationId}` |
| **Timestamp** | `{StartedAtUtc}` |
| **Duration** | `{TotalDuration}` |
| **Source** | `{Source}` (Live / Fixtures / Seeds) |
| **Shops Attempted** | `{ShopCount}` |
| **Total Attempts** | `{TotalAttempts}` |
| **Avg Time Per Shop** | `{AvgTimePerShop}` |

---

## KPI C1: SnappShop ID Matching

| Metric | Value | Status |
|--------|-------|--------|
| Eligible RDM Rows | `{EligibleRows}` | |
| Matched Variants | `{MatchedVariants}` | |
| Unmatched Variants | `{UnmatchedVariants}` | |
| **Match Rate** | `{MatchRate}%` | {C1_Status} |

### Traffic Light
- **Green** (>= 95%): All variants resolving correctly
- **Yellow** (85-94%): Some variants failing — investigate unmatched rows
- **Red** (< 85%): Significant matching failures — check RDM sheet data quality

### Unmatched Breakdown (if any)
| SnappShopId | Shop | Reason |
|-------------|------|--------|
| _example_ | _Lipak_ | _Link column empty_ |

---

## KPI C2: Technical Error Rate

| Metric | Value | Status |
|--------|-------|--------|
| Total URLs Attempted | `{TotalUrlsAttempted}` | |
| Successful Crawls | `{SuccessfulCrawls}` | |
| Failed Crawls | `{FailedCrawls}` | |
| **Error Rate** | `{ErrorRate}%` | {C2_Status} |

### Traffic Light
- **Green** (<= 1%): Minimal errors, pipeline healthy
- **Yellow** (1-5%): Elevated errors — check specific shops
- **Red** (> 5%): Significant failures — immediate investigation required

### Error Breakdown by Type

| Error Type | Count | % of Total |
|------------|-------|------------|
| HTTP (4xx) | `{HttpClientErrors}` | |
| HTTP (5xx) | `{HttpServerErrors}` | |
| HTTP (429 Rate Limit) | `{Http429}` | |
| Timeout | `{TimeoutErrors}` | |
| Parse Failed | `{ParseErrors}` | |
| Network | `{NetworkErrors}` | |
| Blocked | `{BlockedErrors}` | |
| LLM | `{LlmErrors}` | |

### Top Failing Shops

| Shop | Attempts | Failures | Error Rate |
|------|----------|----------|------------|
| _example_ | _50_ | _3_ | _6%_ |

---

## KPI C3: Data Persistence

| Metric | Value | Status |
|--------|-------|--------|
| Items Crawled | `{ItemsCrawled}` | |
| Items Persisted to DB | `{ItemsPersisted}` | |
| **Persistence Rate** | `{PersistenceRate}%` | {C3_Status} |

### Traffic Light
- **Green** (>= 99%): All data captured
- **Yellow** (95-98%): Minor data loss — check DB connectivity
- **Red** (< 95%): Significant data loss — investigate DB errors

### Schema Coverage

| Schema | Count | Status |
|--------|-------|--------|
| CrawlerPages | `{PagesCount}` | |
| CrawlerNormalizedItems | `{NormalizedItemsCount}` | |

---

## KPI C4: QA Sheet Export

| Metric | Value | Status |
|--------|-------|--------|
| QA Rows Expected | `{QaRowsExpected}` | |
| QA Rows Written | `{QaRowsWritten}` | |
| QA Rows Failed | `{QaRowsFailed}` | |
| QA Rows Spilled | `{QaRowsSpilled}` | |
| **QA Accuracy** | `{QaAccuracy}%` | {C4_Status} |

### Traffic Light
- **Green** (>= 99%): Full QA coverage
- **Yellow** (95-98%): Some rows missing — check Google Sheets quota
- **Red** (< 95%): Significant QA gaps — investigate exporter errors

### Export Stats

| Metric | Value |
|--------|-------|
| Batches Sent | `{BatchesSent}` |
| Avg Batch Size | `{AvgBatchSize}` |
| Last Batch Latency | `{LastBatchLatencyMs}` ms |
| Consecutive Failures | `{ConsecutiveFailures}` |

---

## Overall Run Health

| KPI | Metric | Value | Target | Status |
|-----|--------|-------|--------|--------|
| C1 | Match Rate | `{MatchRate}%` | >= 95% | {C1_Status} |
| C2 | Error Rate | `{ErrorRate}%` | <= 1% | {C2_Status} |
| C3 | Persistence Rate | `{PersistenceRate}%` | >= 99% | {C3_Status} |
| C4 | QA Accuracy | `{QaAccuracy}%` | >= 99% | {C4_Status} |

### Status Legend
- `GREEN` — KPI meets or exceeds target
- `YELLOW` — KPI is within acceptable tolerance but below target
- `RED` — KPI is below acceptable threshold, action required

---

## Color Match Statistics

| Match Type | Count |
|------------|-------|
| Canonical | `{MatchedByCanonical}` |
| Alias | `{MatchedByAlias}` |
| Contains | `{MatchedByContains}` |
| Token Overlap | `{MatchedByTokenOverlap}` |
| Fallback | `{MatchedByFallback}` |

---

## Timing Breakdown

| Shop | Attempts | Duration | Avg Per Attempt |
|------|----------|----------|-----------------|
| _example_ | _25_ | _45s_ | _1.8s_ |

---

## Notes

_Add any observations, anomalies, or action items from this run._

---

## How to Generate This Scorecard

The `CrawlRunKpiSnapshot` is automatically computed at the end of each crawl run by `KpiEvaluator` and persisted to the `CrawlRunKpiSnapshots` database table. The snapshot contains all numeric values needed to populate this template.

To query historical scorecards:
```sql
SELECT *
FROM CrawlRunKpiSnapshots
WHERE Timestamp >= DATEADD(day, -7, GETUTCDATE())
ORDER BY Timestamp DESC;
```
