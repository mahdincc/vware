# VWare AI Pipeline Monitor - Design Documents

## 📋 خلاصه پروژه

سیستم مانیتورینگ هوشمند VWare با استفاده از GapGPT API برای تحلیل خودکار لاگ‌ها، شناسایی مشکلات، و ردیابی آیتم‌ها در کل پایپلاین.

## 🏗️ معماری پایپلاین VWare

```
┌──────────┐    ┌──────────┐    ┌──────────┐    ┌──────────┐    ┌──────────┐
│ FindLink │───▶│  Crawl   │───▶│  Store   │───▶│Calculate │───▶│  Update  │
│ یافتن لینک│    │  کراول   │    │ ذخیره DB │    │  محاسبه  │    │ مارکت‌پلیس│
└──────────┘    └──────────┘    └──────────┘    └──────────┘    └──────────┘
```

## 📁 فایل‌های طراحی

| # | فایل | توضیحات |
|---|------|---------|
| 00 | [README.md](./00-README.md) | این فایل - خلاصه پروژه |
| 01 | [REQUIREMENTS.md](./01-REQUIREMENTS.md) | نیازمندی‌های سیستم |
| 02 | [DATA-MODELS.md](./02-DATA-MODELS.md) | مدل‌های داده و Enum‌ها |
| 03 | [API-DESIGN.md](./03-API-DESIGN.md) | طراحی API endpoints |
| 04 | [AI-PROMPTS.md](./04-AI-PROMPTS.md) | پرامپت‌های AI برای GapGPT |
| 05 | [CONFIGURATION.md](./05-CONFIGURATION.md) | تنظیمات appsettings |
| 06 | [IMPLEMENTATION-PLAN.md](./06-IMPLEMENTATION-PLAN.md) | برنامه پیاده‌سازی |
| 07 | [CODE-TEMPLATES.md](./07-CODE-TEMPLATES.md) | کدهای آماده |
| 08 | [REVIEW-FEEDBACK.md](./08-REVIEW-FEEDBACK.md) | بازخورد بررسی و تغییرات |

## 🎯 قابلیت‌های کلیدی

1. **تحلیل خودکار پایپلاین** - هر 15 دقیقه با AI
2. **ردیابی آیتم** - پیگیری محصول در 5 مرحله
3. **شناسایی مشکلات** - با علت ریشه‌ای و پیشنهاد راه‌حل
4. **API کامل** - برای داشبورد و monitoring

## 📦 فایل‌های کد (7 فایل)

```
Client/VWare.Crawler.Service/
├── Configuration/
│   └── PipelineMonitorServiceExtensions.cs
├── Controllers/
│   └── PipelineMonitorController.cs
└── Core/AI/PipelineMonitor/
    ├── IPipelineMonitor.cs
    ├── PipelineMonitorService.cs
    ├── PipelineMonitorBackgroundService.cs
    ├── PipelineMonitorModels.cs
    └── PipelineMonitorOptions.cs
```

## ✅ وضعیت

- [x] طراحی اولیه
- [x] بررسی توسط Claude CLI
- [x] رفع نواقص بر اساس بازخورد
- [x] پیاده‌سازی (تکمیل: 2026-01-30)
- [x] تست (Phase 5: Testing & Polish)
- [ ] استقرار

**Implementation Complete:** 2026-01-30
All 7 code files implemented, registered in Program.cs, configured in appsettings.json.
See [09-FINAL-SUMMARY.md](./09-FINAL-SUMMARY.md) for full details.

## 🚀 شروع سریع

Pipeline Monitor is already registered and configured. To use:

```bash
# Test endpoints
curl http://localhost:8080/api/pipelinemonitor/ready
curl http://localhost:8080/api/pipelinemonitor/status
curl -X POST http://localhost:8080/api/pipelinemonitor/analyze
```
