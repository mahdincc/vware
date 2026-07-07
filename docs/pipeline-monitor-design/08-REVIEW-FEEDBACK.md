# Review Feedback & Required Changes

## 📋 خلاصه بازخورد Claude CLI

تاریخ بررسی: 2026-01-30

---

## 🔴 مشکلات بحرانی (باید رفع شوند)

### 1. مرحله FindLink در پایپلاین نیست
**مشکل:** پایپلاین اصلی VWare شامل 5 مرحله است نه 4:
```
FindLink → Crawl → Store → Calculate → Update
```

**راه‌حل:** آپدیت PipelineStage enum:
```csharp
public enum PipelineStage
{
    FindLink,           // یافتن لینک محصول از ایندکس‌ها
    Crawl,              // کراول از سایت تأمین‌کننده
    StoreToDatabase,    // ذخیره در دیتابیس
    Calculate,          // محاسبه قیمت نهایی
    UpdateMarketplace   // آپدیت در مارکت‌پلیس
}
```

### 2. مدل‌های تعریف نشده
**مشکل:** این مدل‌ها در 02-DATA-MODELS.md وجود ندارند:
- RunSummary
- LogEntry  
- DatabaseStats
- AiIssue
- AiMetrics

**راه‌حل:** همه در فایل 07-CODE-TEMPLATES.md تعریف شده‌اند ولی باید به 02-DATA-MODELS.md هم اضافه شوند.

### 3. DbContext Lifetime Issue
**مشکل:** PipelineMonitorService به عنوان Singleton ثبت شده اما DbContext معمولاً Scoped است.

**راه‌حل:**
```csharp
public class PipelineMonitorService : IPipelineMonitor
{
    private readonly IServiceScopeFactory _scopeFactory;  // NOT IServiceProvider
    
    public async Task<...> AnalyzePipelineHealthAsync(...)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        // ...
    }
}
```

### 4. Persistence برای Analysis History
**مشکل:** `PersistAnalysisResults = true` اما هیچ مکانیزم ذخیره‌سازی تعریف نشده.

**راه‌حل:** دو گزینه:
- **گزینه A:** جدول جدید `PipelineAnalysisHistory` در DB
- **گزینه B:** فایل JSON در `logs/pipeline-analysis/` (ساده‌تر)

---

## 🟡 مشکلات مهم (باید رفع شوند)

### 5. JSON Parsing Failure Handling
**مشکل:** AI ممکن است JSON نامعتبر برگرداند.

**راه‌حل:**
```csharp
private AiAnalysisResponse ParseAiResponse(string response)
{
    try
    {
        return JsonSerializer.Deserialize<AiAnalysisResponse>(response);
    }
    catch (JsonException)
    {
        // Try to extract JSON from markdown code block
        var jsonMatch = Regex.Match(response, @"```json\s*([\s\S]*?)\s*```");
        if (jsonMatch.Success)
            return JsonSerializer.Deserialize<AiAnalysisResponse>(jsonMatch.Groups[1].Value);
        
        // Fallback: return unknown with raw text
        return new AiAnalysisResponse
        {
            HealthStatus = "unknown",
            Summary = $"AI response could not be parsed: {response.Substring(0, 200)}..."
        };
    }
}
```

### 6. File Locking برای خواندن لاگ
**مشکل:** سرویس‌ها در حال نوشتن لاگ هستند و Monitor همزمان می‌خواند.

**راه‌حل:**
```csharp
using var stream = new FileStream(
    logPath, 
    FileMode.Open, 
    FileAccess.Read, 
    FileShare.ReadWrite  // IMPORTANT!
);
```

### 7. Timeout برای NFR-1.1 (30 ثانیه)
**مشکل:** GapGPT timeout پیش‌فرض 120 ثانیه است.

**راه‌حل:**
```csharp
using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
cts.CancelAfter(TimeSpan.FromSeconds(30));

var result = await _gapGpt.SendChatWithSystemAsync(..., cts.Token);
```

### 8. Concurrent Analysis Protection
**مشکل:** دو درخواست POST /analyze همزمان ممکن است race condition ایجاد کند.

**راه‌حل:**
```csharp
private readonly SemaphoreSlim _analysisLock = new(1, 1);

public async Task<PipelineAnalysisResult> AnalyzePipelineHealthAsync(...)
{
    if (!await _analysisLock.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken))
        throw new InvalidOperationException("Analysis already in progress");
    
    try { /* ... */ }
    finally { _analysisLock.Release(); }
}
```

---

## 🟢 پیشنهادات بهبود (اختیاری)

### 9. Few-shot Examples در System Prompt
اضافه کردن یک مثال کامل input/output به system prompt برای بهبود کیفیت پاسخ AI.

### 10. Async Analysis با Polling
تغییر POST /analyze به:
- POST /analyze → 202 Accepted با analysisId
- GET /analyze/{analysisId} → نتیجه یا 202

### 11. Data Masking برای Connection String
```csharp
input = Regex.Replace(input, @"Server=[\w\.\-]+;.*?(;|$)", "[CONNECTION_STRING]");
```

### 12. Token Budget Management
محاسبه تقریبی token قبل از ارسال و truncation خودکار.

### 13. RelatedEntityId در ItemTraceStep
اضافه کردن `CrawlerRunId`, `CalculatorRunId`, `PriceUpdateId` برای لینک به رکوردهای DB.

### 14. Shop در ServiceStatus
وقتی کراولر per-shop اجرا می‌شود، باید فروشگاه مشخص باشد.

### 15. Pagination برای GET /trace
اضافه کردن `?lastN=10` یا `?from=&to=` برای محدود کردن نتایج.

---

## ✅ چک‌لیست قبل از پیاده‌سازی

- [x] PipelineStage را 5 مرحله‌ای کنید (اضافه کردن FindLink) — ✅ PipelineStage enum شامل FindLink, Crawl, StoreToDatabase, Calculate, UpdateMarketplace
- [x] همه مدل‌های ناقص را به DATA-MODELS.md اضافه کنید — ✅ All models in PipelineMonitorModels.cs
- [x] IServiceScopeFactory به جای IServiceProvider استفاده کنید — ✅ Constructor uses IServiceScopeFactory
- [x] مکانیزم persistence برای history تعریف کنید — ✅ JSON files in logs/pipeline-analysis/ with auto-cleanup (100 files)
- [x] JSON parsing با fallback پیاده‌سازی کنید — ✅ ParseAiResponse with markdown code block fallback
- [x] FileShare.ReadWrite برای خواندن لاگ استفاده کنید — ✅ ReadLastLinesAsync uses FileShare.ReadWrite
- [x] Timeout جداگانه برای AI calls اضافه کنید — ✅ CancellationTokenSource.CreateLinkedTokenSource with 30s timeout
- [x] SemaphoreSlim برای concurrent protection اضافه کنید — ✅ SemaphoreSlim(1,1) in AnalyzePipelineHealthAsync
- [ ] Few-shot example به system prompt اضافه کنید — Deferred: system prompt is comprehensive without examples; can be added if AI quality needs improvement

### پیشنهادات بهبود - وضعیت

| # | پیشنهاد | وضعیت |
|---|---------|-------|
| 9 | Few-shot examples | Deferred |
| 10 | Async Analysis با Polling | Deferred (current sync approach works for <30s timeout) |
| 11 | Data Masking برای Connection String | ✅ Implemented via GeneratedRegex |
| 12 | Token Budget Management | Deferred |
| 13 | RelatedEntityId در ItemTraceStep | ✅ Implemented (Guid type, set for all 5 stages) |
| 14 | Shop در ServiceStatus | ✅ CurrentShop field exists in ServiceStatus model |
| 15 | Pagination برای GET /trace | ✅ maxResults parameter added to TraceItem endpoint |

---

## 📊 نتیجه‌گیری

| دسته | تعداد | رفع شده |
|------|-------|---------|
| مشکلات بحرانی | 4 | 4 ✅ |
| مشکلات مهم | 4 | 4 ✅ |
| پیشنهادات بهبود | 7 | 4 ✅ (3 deferred) |

**وضعیت کلی:** همه مشکلات بحرانی و مهم رفع شدند. پیاده‌سازی کامل شد (2026-01-30).
