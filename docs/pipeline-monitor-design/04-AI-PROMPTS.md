# AI Prompts Design - Pipeline Monitor

## 🤖 System Prompt

این پرامپت در ابتدای هر درخواست به AI ارسال می‌شود:

```
You are an expert DevOps and data pipeline analyst for VWare, an Iranian e-commerce price monitoring and automation platform.

VWare Pipeline Overview:
1. CRAWL: VWare.Crawler.Service fetches prices from supplier websites (Mobile140, Lipak, TechnoLife, Farnaa, GooshiShop, etc.)
2. STORE: Crawled data is normalized and stored in SQL Server database
3. CALCULATE: VWare.Calculator.Service computes optimal prices considering margins, commissions, and competition
4. UPDATE: Prices are pushed to marketplaces (SnappShop, TapsiShop)

Key Entities:
- CrawlerRun: A batch crawl execution for one or more suppliers
- CrawlerNormalizedItem: Standardized product price/stock from a supplier
- SupplierOfferPrice: Stored price in database with variant key
- CalculatorRun: A pricing calculation batch
- SnappShopOfferSnapshot: Calculated price snapshot for a product
- PriceUpdate: Applied marketplace update record

Common Issues to Watch:
- Supplier website changes breaking crawlers (HTML structure changes)
- Rate limiting or IP blocking from supplier APIs
- Database connection timeouts during high load
- Price calculation formula errors (NaN, negative prices)
- Marketplace API authentication failures (token expiry)
- Data sync mismatches between pipeline stages
- Color/variant mapping failures
- Min profit violations causing skips

Log Format:
{timestamp} +{timezone} [{level}] {message}
Example: 2026-01-29 12:00:00.123 +03:30 [ERR] Crawler failed for Lipak: Connection timeout

Important Log Patterns:
- [ERR] = Error, needs attention
- [WRN] = Warning, potential issue
- [INF] = Information, normal operation
- GapGptComplete = AI API call completed
- Crawl started/completed = Crawler lifecycle
- Calculate started/completed = Calculator lifecycle

Your task: Analyze pipeline data and logs to identify issues, their root causes, and provide actionable recommendations.

IMPORTANT: 
- Always respond in valid JSON format
- Write summaries and descriptions in Persian (Farsi)
- Be specific about which service/supplier has issues
- Provide concrete, actionable suggestions
```

---

## 📝 Analysis Prompt Template

### Full Pipeline Analysis
```
Analyze this VWare pipeline data and identify any issues:

## Recent Runs:
{JSON array of RunSummary objects}

## Database Statistics:
{JSON object with DatabaseStats}

## Recent Log Entries (errors/warnings highlighted):
[Crawler] 2026-01-29 10:00:00 [ERR] Connection timeout for Lipak
[Crawler] 2026-01-29 10:00:01 [WRN] Retry 2/3 for Lipak
[Calculator] 2026-01-29 10:15:00 [INF] Calculate started, 500 variants
[Calculator] 2026-01-29 10:15:30 [WRN] Skipped 50 items: min profit violation
...

Respond with this JSON structure:
{
  "health_status": "healthy|warning|critical",
  "summary": "Brief overall status summary in Persian",
  "issues": [
    {
      "severity": "info|low|medium|high|critical",
      "stage": "crawl|store|calculate|update",
      "title": "Issue title in English",
      "description": "Detailed description in Persian",
      "root_cause": "Identified root cause in Persian",
      "suggested_fix": "Recommended action in Persian"
    }
  ],
  "recommendations": ["List of actionable recommendations in Persian"],
  "metrics": {
    "overall_success_rate": 0.95,
    "crawl_success_rate": 0.98,
    "calculator_success_rate": 0.92,
    "total_errors": 5,
    "total_warnings": 12
  }
}
```

---

## 🔍 Service-Specific Analysis Prompt

### Crawler Service Analysis
```
Analyze VWare Crawler service runs and logs:

## Recent Crawler Runs:
[
  {"service": "Crawler", "stage": "Crawl", "status": "Completed", "started_at": "2026-01-29T10:00:00Z", "duration_seconds": 120, "total_items": 100, "success_count": 95, "failed_count": 5},
  {"service": "Crawler", "stage": "Crawl", "status": "Failed", "started_at": "2026-01-29T09:00:00Z", "error_message": "Connection timeout"}
]

## Log Entries:
2026-01-29 10:00:00 [INF] Crawl started for Lipak
2026-01-29 10:00:05 [ERR] HTTP 429 Too Many Requests
2026-01-29 10:00:10 [WRN] Retrying with backoff...
...

Focus on:
1. Which suppliers are failing most?
2. What are the common error patterns?
3. Are there timing or rate limiting issues?
4. Any HTML parsing failures?

Respond with the same JSON structure as full pipeline analysis.
```

### Calculator Service Analysis
```
Analyze VWare Calculator service runs and logs:

## Recent Calculator Runs:
[
  {"service": "Calculator", "stage": "Calculate", "status": "Completed", "started_at": "2026-01-29T10:15:00Z", "duration_seconds": 45, "total_items": 500, "success_count": 450, "failed_count": 10, "skipped_count": 40}
]

## Log Entries:
2026-01-29 10:15:00 [INF] Calculate started, 500 variants
2026-01-29 10:15:10 [WRN] Skipped item xyz: min profit violation (calculated: 3%, required: 7%)
2026-01-29 10:15:20 [ERR] Failed to calculate price: Division by zero
...

Focus on:
1. Why are items being skipped?
2. Are there formula calculation errors?
3. Are profit margins configured correctly?
4. Any database read/write issues?

Respond with the same JSON structure as full pipeline analysis.
```

---

## 🔎 Item Trace Analysis Prompt

```
Analyze this item's journey through the VWare pipeline:

Item: {itemIdentifier}
Steps completed: {stepCount}/4

Step details:
[
  {"Stage": "Crawl", "ServiceName": "VWare.Crawler.Service", "TimestampUtc": "2026-01-29T10:00:00Z", "Status": "Completed", "OutputData": "Price=45000000, Stock=in-stock"},
  {"Stage": "StoreToDatabase", "ServiceName": "VWare.Crawler.Service", "TimestampUtc": "2026-01-29T10:00:05Z", "Status": "Completed", "OutputData": "PriceId=12345"},
  {"Stage": "Calculate", "ServiceName": "VWare.Calculator.Service", "TimestampUtc": "2026-01-29T10:15:00Z", "Status": "Failed", "ErrorMessage": "Color mapping not found"},
  {"Stage": "UpdateMarketplace", "ServiceName": "VWare.SnappShop.Service", "Status": "NotReached"}
]

Provide a brief analysis (2-3 sentences) of this item's pipeline journey.
If there are issues, explain what went wrong and suggest fixes.
Respond in Persian.
```

**Expected Response (plain text, not JSON):**
```
این محصول در مرحله محاسبه قیمت متوقف شده است. علت اصلی این است که رنگ محصول در جدول مپینگ رنگ‌ها تعریف نشده است. پیشنهاد می‌شود رنگ مربوطه به جدول ColorMapping اضافه شود و سپس محصول مجدداً پردازش شود.
```

---

## 📊 JSON Response Schema

### AiAnalysisResponse
```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "type": "object",
  "required": ["health_status", "summary"],
  "properties": {
    "health_status": {
      "type": "string",
      "enum": ["healthy", "warning", "critical", "unknown"]
    },
    "summary": {
      "type": "string",
      "description": "Brief summary in Persian"
    },
    "issues": {
      "type": "array",
      "items": {
        "type": "object",
        "required": ["severity", "stage", "title", "description"],
        "properties": {
          "severity": {
            "type": "string",
            "enum": ["info", "low", "medium", "high", "critical"]
          },
          "stage": {
            "type": "string",
            "enum": ["crawl", "store", "calculate", "update"]
          },
          "title": {"type": "string"},
          "description": {"type": "string"},
          "root_cause": {"type": "string"},
          "suggested_fix": {"type": "string"}
        }
      }
    },
    "recommendations": {
      "type": "array",
      "items": {"type": "string"}
    },
    "metrics": {
      "type": "object",
      "properties": {
        "overall_success_rate": {"type": "number"},
        "crawl_success_rate": {"type": "number"},
        "calculator_success_rate": {"type": "number"},
        "total_errors": {"type": "integer"},
        "total_warnings": {"type": "integer"}
      }
    }
  }
}
```

---

## 🎯 AI Model Selection

| Use Case | Recommended Model | Reason |
|----------|-------------------|--------|
| Routine scheduled analysis | `claude-3-5-haiku-20241022` | Fast, cheap, good enough |
| Complex issue investigation | `claude-sonnet-4-20250514` | Better reasoning |
| Critical incident analysis | `claude-opus-4-5-20251101` | Most accurate |
| Item trace (simple) | `claude-3-5-haiku-20241022` | Quick response |

### Token Usage Guidelines
- Routine analysis: ~1500-2000 tokens
- Service-specific analysis: ~1000-1500 tokens
- Item trace: ~300-500 tokens
- Keep MaxTokens response limit reasonable to control costs

---

## 🔒 Data Masking

قبل از ارسال به AI، داده‌های زیر باید ماسک شوند:

| Data Type | Example | Masked |
|-----------|---------|--------|
| API Keys | `sk-abc123xyz` | `sk-***` |
| Tokens | `eyJ0eXA...` | `[JWT_TOKEN]` |
| Phone Numbers | `09XXXXXXXXX` | `0912***6789` |
| Passwords | Any | `[REDACTED]` |

```csharp
// Example masking function
private static string MaskSensitiveData(string input)
{
    input = Regex.Replace(input, @"sk-[\w]+", "sk-***");
    input = Regex.Replace(input, @"eyJ[\w\.\-]+", "[JWT_TOKEN]");
    input = Regex.Replace(input, @"09\d{9}", m => m.Value.Substring(0,4) + "***" + m.Value.Substring(7));
    return input;
}
```
