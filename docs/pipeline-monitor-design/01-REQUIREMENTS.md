# Requirements - Pipeline Monitor

## 🎯 Functional Requirements

### FR-1: Automatic Pipeline Health Analysis
- **FR-1.1**: سیستم باید هر X دقیقه (قابل تنظیم، پیش‌فرض 15) به صورت خودکار سلامت پایپلاین را بررسی کند
- **FR-1.2**: تحلیل باید شامل بررسی لاگ‌های همه سرویس‌ها باشد
- **FR-1.3**: نتیجه تحلیل باید شامل وضعیت کلی (Healthy/Warning/Critical) باشد

### FR-2: Log Analysis with AI
- **FR-2.1**: سیستم باید از GapGPT API برای تحلیل لاگ‌ها استفاده کند
- **FR-2.2**: AI باید بتواند الگوهای خطا را شناسایی کند
- **FR-2.3**: AI باید علت ریشه‌ای مشکلات را پیشنهاد دهد
- **FR-2.4**: AI باید راه‌حل‌های پیشنهادی ارائه دهد

### FR-3: Item Tracing
- **FR-3.1**: کاربر باید بتواند یک آیتم خاص را در کل پایپلاین ردیابی کند
- **FR-3.2**: ردیابی باید شامل تمام مراحل (Crawl → Store → Calculate → Update) باشد
- **FR-3.3**: در صورت شکست، نقطه دقیق شکست مشخص شود

### FR-4: Service-Specific Analysis
- **FR-4.1**: امکان تحلیل جداگانه هر سرویس (Crawler, Calculator, SnappShop)
- **FR-4.2**: نمونه‌برداری از N اجرای اخیر هر سرویس

### FR-5: Alerting
- **FR-5.1**: در صورت وضعیت Critical، هشدار فوری ارسال شود
- **FR-5.2**: امکان ارسال هشدار به تلگرام
- **FR-5.3**: هشدارها باید شامل خلاصه مشکل و پیشنهاد راه‌حل باشند

### FR-6: API Access
- **FR-6.1**: API endpoint برای دریافت وضعیت فعلی
- **FR-6.2**: API endpoint برای اجرای تحلیل دستی
- **FR-6.3**: API endpoint برای ردیابی آیتم

---

## ⚙️ Non-Functional Requirements

### NFR-1: Performance
- **NFR-1.1**: تحلیل نباید بیش از 30 ثانیه طول بکشد
- **NFR-1.2**: مصرف توکن AI باید بهینه باشد (استفاده از Haiku برای تحلیل‌های روتین)

### NFR-2: Reliability
- **NFR-2.1**: در صورت عدم دسترسی به GapGPT، سیستم باید به صورت graceful fail کند
- **NFR-2.2**: لاگ‌های خود مانیتور نباید با لاگ‌های اصلی تداخل داشته باشند

### NFR-3: Configurability
- **NFR-3.1**: همه پارامترها باید از طریق appsettings قابل تنظیم باشند
- **NFR-3.2**: امکان فعال/غیرفعال کردن مانیتور

### NFR-4: Security
- **NFR-4.1**: API key نباید در لاگ‌ها ذخیره شود
- **NFR-4.2**: داده‌های حساس در پرامپت AI ماسک شوند

---

## 📊 Data Sources

### Source 1: Log Files
```
Location: logs/crawler-service-YYYYMMDD.log
Format: {timestamp} +{timezone} [{level}] {message}
Example: 2026-01-29 12:00:00.123 +03:30 [INF] Crawl started for Lipak
```

### Source 2: Database Tables
| Table | Purpose |
|-------|---------|
| `CrawlerRun` | اطلاعات اجراهای کراولر |
| `CalculatorRun` | اطلاعات اجراهای Calculator |
| `CrawlerNormalizedItem` | آیتم‌های کراول شده |
| `SupplierOfferPrice` | قیمت‌های ذخیره شده |
| `SnappShopOfferSnapshot` | اسنپ‌شات‌های قیمت محاسبه شده |
| `PriceUpdate` | آپدیت‌های ارسال شده به مارکت‌پلیس |

### Source 3: Service Status
- آیا سرویس در حال اجراست؟
- آخرین اجرای موفق چه زمانی بود؟
- چند اجرای متوالی ناموفق داشتیم؟

---

## 🔍 Analysis Scenarios

### Scenario 1: Crawler Failure Detection
```
Input: 
  - 3 consecutive failed CrawlerRuns for "Lipak"
  - Log entries showing "Connection timeout"
  
Expected Output:
  - Health: Warning
  - Issue: "Lipak crawler failing consistently"
  - Root Cause: "Network connectivity or website blocking"
  - Suggestion: "Check Lipak website accessibility, verify IP not blocked"
```

### Scenario 2: Price Calculation Anomaly
```
Input:
  - CalculatorRun with 50% skip rate
  - Log entries showing "Min profit violation"
  
Expected Output:
  - Health: Warning  
  - Issue: "High skip rate in price calculations"
  - Root Cause: "Supplier prices too high for profit margin"
  - Suggestion: "Review min profit settings or supplier prices"
```

### Scenario 3: Item Trace - Success
```
Input: Item identifier "samsung-galaxy-s24-256gb-blue"

Expected Output:
  Steps:
    1. ✅ Crawl: Found at Lipak, Price=45,000,000
    2. ✅ Store: Saved to SupplierOfferPrice
    3. ✅ Calculate: Final price=48,500,000
    4. ✅ Update: Pushed to SnappShop
  Status: Completed Successfully
```

### Scenario 4: Item Trace - Failure
```
Input: Item identifier "xiaomi-14-pro-512gb"

Expected Output:
  Steps:
    1. ✅ Crawl: Found at TechnoLife, Price=52,000,000
    2. ✅ Store: Saved to SupplierOfferPrice
    3. ❌ Calculate: FAILED - "Color mapping not found"
    4. ⏭️ Update: Not reached
  Status: Failed at Calculate stage
  AI Analysis: "محصول به دلیل عدم تطابق رنگ در مرحله محاسبه متوقف شد..."
```
