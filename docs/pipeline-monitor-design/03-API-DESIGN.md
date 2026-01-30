# API Design - Pipeline Monitor

## 🌐 Base URL
```
/api/pipelinemonitor
```

---

## 📡 Endpoints

### 1. GET /status
دریافت وضعیت فعلی پایپلاین (بدون نیاز به AI)

**Request:**
```http
GET /api/pipelinemonitor/status
```

**Response: 200 OK**
```json
{
  "overallHealth": "Healthy",
  "checkedAtUtc": "2026-01-29T12:00:00Z",
  "services": {
    "Crawler": {
      "serviceName": "VWare.Crawler.Service",
      "isRunning": false,
      "health": "Healthy",
      "lastRunAt": "2026-01-29T11:45:00Z",
      "nextScheduledRunAt": "2026-01-29T12:00:00Z",
      "recentSuccessCount": 8,
      "recentFailureCount": 1,
      "lastError": null
    },
    "Calculator": {
      "serviceName": "VWare.Calculator.Service",
      "isRunning": true,
      "health": "Healthy",
      "lastRunAt": "2026-01-29T11:55:00Z",
      "nextScheduledRunAt": null,
      "recentSuccessCount": 10,
      "recentFailureCount": 0,
      "lastError": null
    }
  },
  "activeRuns": 1,
  "pendingItems": 0,
  "lastSuccessfulRun": "2026-01-29T11:55:00Z",
  "activeAlerts": []
}
```

---

### 2. POST /analyze
اجرای تحلیل کامل سلامت پایپلاین با AI

**Request:**
```http
POST /api/pipelinemonitor/analyze
```

**Response: 200 OK**
```json
{
  "analysisId": "a1b2c3d4",
  "analyzedAtUtc": "2026-01-29T12:00:00Z",
  "overallHealth": "Warning",
  "summary": "پایپلاین در وضعیت هشدار است. کراولر Lipak در ۳ اجرای اخیر با مشکل مواجه شده و نرخ موفقیت کراول به ۸۵٪ کاهش یافته است.",
  "issues": [
    {
      "issueId": "e5f6g7h8",
      "severity": "High",
      "affectedStage": "Crawl",
      "title": "Lipak Crawler Connection Failures",
      "description": "کراولر Lipak در ۳ ساعت گذشته ۳ بار با خطای Connection timeout مواجه شده است.",
      "rootCause": "احتمالاً تغییر در ساختار سایت یا بلاک شدن IP",
      "affectedItems": ["lipak-run-123", "lipak-run-124", "lipak-run-125"],
      "suggestedFix": "1. بررسی دسترسی به سایت Lipak\n2. بررسی تغییرات HTML\n3. در صورت نیاز، بروزرسانی سلکتورها"
    }
  ],
  "recommendations": [
    "بررسی فوری دسترسی به سایت Lipak",
    "افزایش تعداد retry برای درخواست‌های ناموفق",
    "فعال‌سازی proxy برای کراولر Lipak"
  ],
  "metrics": {
    "overallSuccessRate": 0.92,
    "crawlSuccessRate": 0.85,
    "calculatorSuccessRate": 0.98,
    "updateSuccessRate": 0.95,
    "totalItemsProcessed": 1250,
    "totalErrors": 15,
    "totalWarnings": 28,
    "averageCrawlDuration": "00:02:30",
    "averageCalculatorDuration": "00:00:45",
    "errorsByType": {
      "ConnectionTimeout": 5,
      "ParseError": 3,
      "AuthenticationFailed": 2
    },
    "warningsByType": {
      "MinProfitViolation": 20,
      "StockMismatch": 8
    }
  },
  "tokensUsed": 1856,
  "analysisDurationMs": 8234
}
```

**Response: 503 Service Unavailable**
```json
{
  "error": "Pipeline Monitor is not configured. Check GapGPT settings."
}
```

---

### 3. POST /analyze/{serviceName}
تحلیل یک سرویس خاص

**Request:**
```http
POST /api/pipelinemonitor/analyze/crawler?sampleSize=10
```

**Path Parameters:**
| Parameter | Type | Description |
|-----------|------|-------------|
| serviceName | string | `crawler` یا `calculator` |

**Query Parameters:**
| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| sampleSize | int | 5 | تعداد اجراهای اخیر برای بررسی |

**Response: 200 OK**
```json
{
  "analysisId": "c3d4e5f6",
  "analyzedAtUtc": "2026-01-29T12:00:00Z",
  "overallHealth": "Healthy",
  "summary": "سرویس کراولر در وضعیت سالم است. ۵ اجرای اخیر همگی موفق بوده‌اند.",
  "issues": [],
  "recommendations": [],
  "metrics": {
    "overallSuccessRate": 1.0,
    "crawlSuccessRate": 1.0,
    "totalItemsProcessed": 500,
    "totalErrors": 0
  },
  "tokensUsed": 1024,
  "analysisDurationMs": 4567
}
```

**Response: 400 Bad Request**
```json
{
  "error": "Invalid service. Must be one of: crawler, calculator"
}
```

---

### 4. GET /trace/{itemIdentifier}
ردیابی یک آیتم در کل پایپلاین

**Request:**
```http
GET /api/pipelinemonitor/trace/samsung-galaxy-s24-256gb-blue
```

**Path Parameters:**
| Parameter | Type | Description |
|-----------|------|-------------|
| itemIdentifier | string | VariantKey، NormalizedHash، یا بخشی از URL |

**Response: 200 OK - Success Case**
```json
{
  "itemIdentifier": "samsung-galaxy-s24-256gb-blue",
  "tracedAtUtc": "2026-01-29T12:00:00Z",
  "steps": [
    {
      "stage": "Crawl",
      "serviceName": "VWare.Crawler.Service",
      "timestampUtc": "2026-01-29T10:00:00Z",
      "status": "Completed",
      "inputData": "https://lipak.com/product/samsung-galaxy-s24",
      "outputData": "Price=45000000, Stock=in-stock",
      "errorMessage": null,
      "duration": "00:00:02.500"
    },
    {
      "stage": "StoreToDatabase",
      "serviceName": "VWare.Crawler.Service",
      "timestampUtc": "2026-01-29T10:00:05Z",
      "status": "Completed",
      "inputData": null,
      "outputData": "PriceId=12345, FinalPrice=45000000",
      "errorMessage": null,
      "duration": "00:00:00.150"
    },
    {
      "stage": "Calculate",
      "serviceName": "VWare.Calculator.Service",
      "timestampUtc": "2026-01-29T10:15:00Z",
      "status": "Completed",
      "inputData": null,
      "outputData": "SnapshotId=67890, CalculatedPrice=48500000",
      "errorMessage": null,
      "duration": "00:00:00.350"
    },
    {
      "stage": "UpdateMarketplace",
      "serviceName": "VWare.SnappShop.Service",
      "timestampUtc": "2026-01-29T10:15:30Z",
      "status": "Completed",
      "inputData": null,
      "outputData": "UpdateId=11111, Status=Applied",
      "errorMessage": null,
      "duration": "00:00:01.200"
    }
  ],
  "completedSuccessfully": true,
  "failurePoint": null,
  "failureReason": null,
  "aiAnalysis": "این محصول با موفقیت از تمام مراحل پایپلاین عبور کرده است. از کراول در ساعت ۱۰:۰۰ تا آپدیت در SnappShop در ساعت ۱۰:۱۵ مجموعاً ۱۵ دقیقه و ۳۰ ثانیه زمان برده است که در محدوده عادی است."
}
```

**Response: 200 OK - Failure Case**
```json
{
  "itemIdentifier": "xiaomi-14-pro-512gb",
  "tracedAtUtc": "2026-01-29T12:00:00Z",
  "steps": [
    {
      "stage": "Crawl",
      "serviceName": "VWare.Crawler.Service",
      "timestampUtc": "2026-01-29T09:00:00Z",
      "status": "Completed",
      "outputData": "Price=52000000, Stock=in-stock"
    },
    {
      "stage": "StoreToDatabase",
      "serviceName": "VWare.Crawler.Service",
      "timestampUtc": "2026-01-29T09:00:05Z",
      "status": "Completed",
      "outputData": "PriceId=12346"
    },
    {
      "stage": "Calculate",
      "serviceName": "VWare.Calculator.Service",
      "timestampUtc": "2026-01-29T09:15:00Z",
      "status": "Failed",
      "errorMessage": "Color mapping not found for 'Titanium Black'"
    },
    {
      "stage": "UpdateMarketplace",
      "serviceName": "VWare.SnappShop.Service",
      "timestampUtc": null,
      "status": "NotReached"
    }
  ],
  "completedSuccessfully": false,
  "failurePoint": "Calculate",
  "failureReason": "Color mapping not found for 'Titanium Black'",
  "aiAnalysis": "این محصول در مرحله محاسبه قیمت متوقف شده است. علت: رنگ 'Titanium Black' در جدول مپینگ رنگ‌ها وجود ندارد. پیشنهاد: اضافه کردن این رنگ به جدول ColorMapping در Google Sheet یا دیتابیس."
}
```

---

### 5. GET /history
دریافت تاریخچه تحلیل‌های اخیر

**Request:**
```http
GET /api/pipelinemonitor/history?count=10
```

**Query Parameters:**
| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| count | int | 10 | تعداد تحلیل‌های اخیر |

**Response: 200 OK**
```json
[
  {
    "analysisId": "a1b2c3d4",
    "analyzedAtUtc": "2026-01-29T12:00:00Z",
    "overallHealth": "Warning",
    "summary": "پایپلاین در وضعیت هشدار...",
    "issues": [...],
    "analysisDurationMs": 8234
  },
  {
    "analysisId": "b2c3d4e5",
    "analyzedAtUtc": "2026-01-29T11:45:00Z",
    "overallHealth": "Healthy",
    "summary": "پایپلاین سالم است...",
    "issues": [],
    "analysisDurationMs": 6123
  }
]
```

---

### 6. GET /ready
بررسی آماده بودن سیستم

**Request:**
```http
GET /api/pipelinemonitor/ready
```

**Response: 200 OK**
```json
{
  "isConfigured": true,
  "message": "Pipeline Monitor is ready"
}
```

**Response: 200 OK (Not Configured)**
```json
{
  "isConfigured": false,
  "message": "Pipeline Monitor is not configured. Ensure GapGPT is enabled and API key is set."
}
```

---

## 🔐 Error Responses

### 503 Service Unavailable
```json
{
  "error": "Pipeline Monitor is not configured. Check GapGPT settings."
}
```

### 400 Bad Request
```json
{
  "error": "Invalid service. Must be one of: crawler, calculator"
}
```

### 500 Internal Server Error
```json
{
  "error": "Analysis failed: Connection timeout to GapGPT API",
  "analysisId": "failed-xyz123"
}
```

---

## 📊 Response Codes Summary

| Endpoint | Success | Errors |
|----------|---------|--------|
| GET /status | 200 | - |
| POST /analyze | 200 | 503 |
| POST /analyze/{service} | 200 | 400, 503 |
| GET /trace/{item} | 200 | 503 |
| GET /history | 200 | - |
| GET /ready | 200 | - |
