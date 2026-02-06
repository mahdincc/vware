# VWare AI Pipeline Monitor

## مانیتورینگ هوشمند پایپلاین با استفاده از GapGPT

سیستم مانیتورینگ هوشمند VWare با استفاده از API هوش مصنوعی GapGPT، لاگ‌ها و اجراهای سرویس‌ها را به صورت خودکار تحلیل می‌کند و مشکلات احتمالی را شناسایی می‌کند.

## معماری

```
┌─────────────────────────────────────────────────────────────────┐
│                    VWare Pipeline                               │
├─────────────────────────────────────────────────────────────────┤
│  ┌──────────┐    ┌──────────┐    ┌──────────┐    ┌──────────┐   │
│  │  Crawl   │───▶│  Store   │───▶│Calculate │───▶│  Update  │   │
│  │ Service  │    │   to DB  │    │ Service  │    │Marketplace│   │
│  └──────────┘    └──────────┘    └──────────┘    └──────────┘   │
│       │               │               │               │         │
│       └───────────────┼───────────────┼───────────────┘         │
│                       ▼                                          │
│              ┌────────────────┐                                  │
│              │Pipeline Monitor│◀──── Logs + DB Stats            │
│              │   (GapGPT AI)  │                                  │
│              └────────────────┘                                  │
│                       │                                          │
│                       ▼                                          │
│         ┌─────────────────────────┐                             │
│         │ Analysis Results        │                             │
│         │ • Health Status         │                             │
│         │ • Issues & Root Causes  │                             │
│         │ • Recommendations       │                             │
│         │ • Metrics               │                             │
│         └─────────────────────────┘                             │
└─────────────────────────────────────────────────────────────────┘
```

## قابلیت‌ها

### 1. تحلیل خودکار سلامت پایپلاین
- بررسی دوره‌ای (هر 15 دقیقه) همه سرویس‌ها
- شناسایی خودکار مشکلات با استفاده از AI
- تولید گزارش‌های قابل فهم به زبان فارسی

### 2. ردیابی آیتم در پایپلاین (Item Trace)
- پیگیری یک محصول خاص در تمام مراحل
- شناسایی نقطه شکست در صورت وجود مشکل
- تحلیل AI برای هر ردیابی

### 3. تحلیل سرویس‌های خاص
- بررسی عمیق یک سرویس مشخص
- نمونه‌برداری از اجراهای اخیر
- تحلیل لاگ‌های مرتبط

### 4. هشدارهای هوشمند
- تشخیص وضعیت Critical و Warning
- ارسال اعلان به تلگرام (قابل فعال‌سازی)
- پیشنهاد راه‌حل برای هر مشکل

## پیکربندی

### appsettings.json

```json
{
  "PipelineMonitor": {
    "Enabled": true,
    "IntervalMinutes": 15,
    "SampleSize": 5,
    "MaxLogLinesToAnalyze": 200,
    "LogPaths": {
      "CrawlerServiceLogs": "logs",
      "CalculatorServiceLogs": "../VWare.Calculator.Service/logs",
      "SnappShopServiceLogs": "../VWare.SnappShop.Service/logs",
      "TapsiShopServiceLogs": "../Viravin.TapsiShop.Service/logs"
    },
    "AlertThresholds": {
      "MaxFailureRate": 0.1,
      "MaxCrawlerDurationMinutes": 30,
      "MaxCalculatorDurationMinutes": 15,
      "MinItemsPerRun": 10,
      "MaxConsecutiveFailures": 3
    },
    "AiModel": "claude-3-5-haiku-20241022",
    "SendTelegramAlerts": true,
    "PersistAnalysisResults": true
  }
}
```

### ثبت سرویس در Program.cs

```csharp
using VWare.Crawler.Service.Configuration;

// Add Pipeline Monitor
services.AddPipelineMonitor(configuration);
```

## API Endpoints

### GET /api/pipelinemonitor/status
دریافت وضعیت فعلی پایپلاین

**Response:**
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
      "recentSuccessCount": 8,
      "recentFailureCount": 1
    }
  }
}
```

### POST /api/pipelinemonitor/analyze
اجرای تحلیل کامل سلامت پایپلاین با AI

**Response:**
```json
{
  "analysisId": "a1b2c3d4",
  "analyzedAtUtc": "2026-01-29T12:00:00Z",
  "overallHealth": "Warning",
  "summary": "پایپلاین در وضعیت هشدار است. کراولر Lipak در ۳ اجرای اخیر با مشکل مواجه شده.",
  "issues": [
    {
      "issueId": "e5f6g7h8",
      "severity": "High",
      "affectedStage": "Crawl",
      "title": "Lipak Crawler Failures",
      "description": "کراولر Lipak در ۳ ساعت گذشته ۳ بار با خطا مواجه شده.",
      "rootCause": "احتمالاً تغییر در ساختار HTML سایت تأمین‌کننده",
      "suggestedFix": "بررسی و بروزرسانی سلکتورهای HTML کراولر Lipak"
    }
  ],
  "recommendations": [
    "بررسی سایت Lipak برای تغییرات احتمالی",
    "افزایش تعداد retry برای درخواست‌های ناموفق"
  ],
  "metrics": {
    "overallSuccessRate": 0.92,
    "crawlSuccessRate": 0.85,
    "calculatorSuccessRate": 0.98,
    "totalErrors": 5
  }
}
```

### POST /api/pipelinemonitor/analyze/{serviceName}
تحلیل یک سرویس خاص

- `serviceName`: `crawler` یا `calculator`
- Query param: `sampleSize` (پیش‌فرض: 5)

### GET /api/pipelinemonitor/trace/{itemIdentifier}
ردیابی یک آیتم در پایپلاین

**Response:**
```json
{
  "itemIdentifier": "samsung-galaxy-s24",
  "tracedAtUtc": "2026-01-29T12:00:00Z",
  "steps": [
    {
      "stage": "Crawl",
      "serviceName": "VWare.Crawler.Service",
      "timestampUtc": "2026-01-29T10:00:00Z",
      "status": "Completed",
      "outputData": "Price=45000000, Stock=in-stock"
    },
    {
      "stage": "StoreToDatabase",
      "serviceName": "VWare.Crawler.Service",
      "timestampUtc": "2026-01-29T10:00:05Z",
      "status": "Completed"
    }
  ],
  "completedSuccessfully": true,
  "aiAnalysis": "این آیتم با موفقیت از تمام مراحل پایپلاین عبور کرده است."
}
```

### GET /api/pipelinemonitor/ready
بررسی آماده بودن سیستم

## مدل‌های AI پشتیبانی شده

| مدل | توصیه استفاده | هزینه نسبی |
|-----|---------------|------------|
| `claude-3-5-haiku-20241022` | **پیش‌فرض** - مناسب برای تحلیل‌های روتین | $ |
| `claude-sonnet-4-20250514` | تحلیل‌های پیچیده | $$ |
| `claude-opus-4-5-20251101` | تحلیل‌های بسیار دقیق | $$$ |

## نمونه لاگ‌های تحلیل شده

سیستم انواع لاگ‌های زیر را تحلیل می‌کند:

```log
2026-01-29 12:00:00.123 +03:30 [ERR] Crawler failed for Lipak: Connection timeout
2026-01-29 12:00:01.456 +03:30 [WRN] Price calculation skipped: Min profit violation
2026-01-29 12:00:02.789 +03:30 [INF] GapGptComplete model=claude-3-5-haiku latencyMs=2345
2026-01-29 12:00:03.012 +03:30 [ERR] SnappShop API returned 401 Unauthorized
```

## فایل‌های پروژه

```
Client/VWare.Crawler.Service/
├── Configuration/
│   ├── PipelineMonitorServiceExtensions.cs  # DI registration
│   └── ...
├── Controllers/
│   ├── PipelineMonitorController.cs         # API endpoints
│   └── ...
├── Core/AI/PipelineMonitor/
│   ├── IPipelineMonitor.cs                  # Interface
│   ├── PipelineMonitorService.cs            # Main implementation
│   ├── PipelineMonitorBackgroundService.cs  # Background worker
│   ├── PipelineMonitorModels.cs             # DTOs and models
│   └── PipelineMonitorOptions.cs            # Configuration options
└── ...
```

## توسعه آینده

- [ ] ذخیره‌سازی نتایج تحلیل در دیتابیس
- [ ] یکپارچه‌سازی با TelegramBot برای اعلان‌ها
- [ ] داشبورد گرافیکی برای نمایش تحلیل‌ها
- [ ] تحلیل trend و پیش‌بینی مشکلات
- [ ] مقایسه با baseline و تشخیص anomaly
