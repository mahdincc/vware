# Configuration - Pipeline Monitor

## 📝 appsettings.json Section

این بخش باید به فایل `appsettings.json` سرویس Crawler اضافه شود:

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

---

## ⚙️ Configuration Options Explained

### Basic Settings

| Option | Type | Default | Description |
|--------|------|---------|-------------|
| `Enabled` | bool | `true` | فعال/غیرفعال کردن کل سیستم مانیتورینگ |
| `IntervalMinutes` | int | `15` | فاصله زمانی بین هر تحلیل خودکار (دقیقه) |
| `SampleSize` | int | `5` | تعداد اجراهای اخیر برای نمونه‌برداری |
| `MaxLogLinesToAnalyze` | int | `200` | حداکثر خطوط لاگ برای تحلیل |

### Log Paths

| Option | Default | Description |
|--------|---------|-------------|
| `CrawlerServiceLogs` | `logs` | مسیر لاگ‌های Crawler (نسبی یا مطلق) |
| `CalculatorServiceLogs` | `../VWare.Calculator.Service/logs` | مسیر لاگ‌های Calculator |
| `SnappShopServiceLogs` | `../VWare.SnappShop.Service/logs` | مسیر لاگ‌های SnappShop |
| `TapsiShopServiceLogs` | `../Viravin.TapsiShop.Service/logs` | مسیر لاگ‌های TapsiShop |

### Alert Thresholds

| Option | Type | Default | Description |
|--------|------|---------|-------------|
| `MaxFailureRate` | double | `0.1` | حداکثر نرخ شکست قابل قبول (10%) |
| `MaxCrawlerDurationMinutes` | int | `30` | حداکثر زمان قابل قبول برای یک اجرای کراولر |
| `MaxCalculatorDurationMinutes` | int | `15` | حداکثر زمان قابل قبول برای یک اجرای Calculator |
| `MinItemsPerRun` | int | `10` | حداقل آیتم‌های مورد انتظار در هر اجرا |
| `MaxConsecutiveFailures` | int | `3` | حداکثر شکست‌های متوالی قبل از Critical |

### AI Settings

| Option | Type | Default | Description |
|--------|------|---------|-------------|
| `AiModel` | string | `claude-3-5-haiku-20241022` | مدل AI برای تحلیل |
| `SendTelegramAlerts` | bool | `true` | ارسال هشدار به تلگرام |
| `PersistAnalysisResults` | bool | `true` | ذخیره نتایج تحلیل در دیتابیس |

---

## 🔧 Environment-Specific Configurations

### Development
```json
{
  "PipelineMonitor": {
    "Enabled": true,
    "IntervalMinutes": 60,
    "SampleSize": 3,
    "MaxLogLinesToAnalyze": 100,
    "AiModel": "claude-3-5-haiku-20241022",
    "SendTelegramAlerts": false,
    "PersistAnalysisResults": false
  }
}
```

### Production
```json
{
  "PipelineMonitor": {
    "Enabled": true,
    "IntervalMinutes": 15,
    "SampleSize": 5,
    "MaxLogLinesToAnalyze": 200,
    "AiModel": "claude-3-5-haiku-20241022",
    "SendTelegramAlerts": true,
    "PersistAnalysisResults": true,
    "AlertThresholds": {
      "MaxFailureRate": 0.05,
      "MaxConsecutiveFailures": 2
    }
  }
}
```

---

## 📦 Required Dependencies

### NuGet Packages
```xml
<!-- Already exists in project -->
<PackageReference Include="Microsoft.Extensions.Hosting" Version="8.0.0" />
<PackageReference Include="Microsoft.Extensions.Options" Version="8.0.0" />
<PackageReference Include="Microsoft.EntityFrameworkCore" Version="8.0.0" />
<PackageReference Include="Serilog" Version="3.1.1" />
```

### GapGPT Dependency
این سیستم به GapGPT Client وابسته است که باید قبلاً در پروژه تنظیم شده باشد:

```json
{
  "GapGpt": {
    "Enabled": true,
    "PrimaryBaseUrl": "https://api.gapgpt.app/v1",
    "FallbackBaseUrl": "https://api.gapapi.com/v1",
    "ApiKey": "",  // از Environment Variable استفاده شود
    "Model": "claude-sonnet-4-20250514",
    "MaxTokens": 2048,
    "Temperature": 0.3,
    "TimeoutSeconds": 120
  }
}
```

---

## 🔌 DI Registration

### در Program.cs یا Startup.cs:
```csharp
using VWare.Crawler.Service.Configuration;

// ... other services

// Add Pipeline Monitor
services.AddPipelineMonitor(configuration);
```

### Extension Method:
```csharp
public static class PipelineMonitorServiceExtensions
{
    public static IServiceCollection AddPipelineMonitor(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Bind configuration
        services.Configure<PipelineMonitorOptions>(
            configuration.GetSection(PipelineMonitorOptions.SectionName));

        // Register the monitor service
        services.AddSingleton<IPipelineMonitor, PipelineMonitorService>();

        // Register background service for periodic analysis
        services.AddHostedService<PipelineMonitorBackgroundService>();

        return services;
    }
}
```

---

## 🌍 Environment Variables

| Variable | Description | Example |
|----------|-------------|---------|
| `GAPGPT_API_KEY` | کلید API برای GapGPT | `sk-xxx...` |
| `PIPELINEMONITOR_ENABLED` | Override برای فعال‌سازی | `true` / `false` |
| `PIPELINEMONITOR_INTERVAL` | Override برای interval | `10` |

### استفاده از Environment Variables:
```csharp
public string GetEffectiveApiKey()
{
    var envKey = Environment.GetEnvironmentVariable("GAPGPT_API_KEY");
    return !string.IsNullOrEmpty(envKey) ? envKey : ApiKey;
}
```

---

## 📊 Available AI Models

| Model ID | Name | Cost | Best For |
|----------|------|------|----------|
| `claude-3-5-haiku-20241022` | Claude Haiku 3.5 | $ | تحلیل‌های روتین، پاسخ سریع |
| `claude-sonnet-4-20250514` | Claude Sonnet 4 | $$ | تحلیل‌های پیچیده، کدنویسی |
| `claude-opus-4-5-20251101` | Claude Opus 4.5 | $$$ | تحلیل‌های بحرانی، دقت بالا |
| `gpt-4o` | GPT-4o | $$ | جایگزین OpenAI |

### Model Selection Strategy:
```csharp
// In PipelineMonitorService
var model = analysisType switch
{
    AnalysisType.Routine => "claude-3-5-haiku-20241022",
    AnalysisType.Investigation => "claude-sonnet-4-20250514",
    AnalysisType.Critical => "claude-opus-4-5-20251101",
    _ => _options.AiModel
};
```
