# Data Models - Pipeline Monitor

## 📦 Configuration Models

### PipelineMonitorOptions
```csharp
public sealed class PipelineMonitorOptions
{
    public const string SectionName = "PipelineMonitor";
    
    public bool Enabled { get; set; } = true;
    public int IntervalMinutes { get; set; } = 15;
    public int SampleSize { get; set; } = 5;
    public int MaxLogLinesToAnalyze { get; set; } = 200;
    public LogPathsConfig LogPaths { get; set; } = new();
    public AlertThresholdsConfig AlertThresholds { get; set; } = new();
    public string AiModel { get; set; } = "claude-3-5-haiku-20241022";
    public bool SendTelegramAlerts { get; set; } = true;
    public bool PersistAnalysisResults { get; set; } = true;
}

public sealed class LogPathsConfig
{
    public string CrawlerServiceLogs { get; set; } = "logs";
    public string CalculatorServiceLogs { get; set; } = "../VWare.Calculator.Service/logs";
    public string SnappShopServiceLogs { get; set; } = "../VWare.SnappShop.Service/logs";
    public string TapsiShopServiceLogs { get; set; } = "../Viravin.TapsiShop.Service/logs";
}

public sealed class AlertThresholdsConfig
{
    public double MaxFailureRate { get; set; } = 0.1;
    public int MaxCrawlerDurationMinutes { get; set; } = 30;
    public int MaxCalculatorDurationMinutes { get; set; } = 15;
    public int MinItemsPerRun { get; set; } = 10;
    public int MaxConsecutiveFailures { get; set; } = 3;
}
```

---

## 📊 Enums

### PipelineStage
```csharp
public enum PipelineStage
{
    Crawl,              // کراول از سایت تأمین‌کننده
    StoreToDatabase,    // ذخیره در دیتابیس
    Calculate,          // محاسبه قیمت نهایی
    UpdateMarketplace   // آپدیت در مارکت‌پلیس
}
```

### PipelineRunStatus
```csharp
public enum PipelineRunStatus
{
    Pending,
    Running,
    Completed,
    CompletedWithWarnings,
    Failed,
    TimedOut
}
```

### PipelineHealthStatus
```csharp
public enum PipelineHealthStatus
{
    Healthy,    // همه چیز عادی
    Warning,    // مشکلات جزئی
    Critical,   // نیاز به توجه فوری
    Unknown     // اطلاعات کافی نیست
}
```

### IssueSeverity
```csharp
public enum IssueSeverity
{
    Info,       // اطلاع‌رسانی
    Low,        // کم‌اهمیت
    Medium,     // متوسط
    High,       // مهم
    Critical    // بحرانی
}
```

### ItemStepStatus
```csharp
public enum ItemStepStatus
{
    NotReached,  // هنوز به این مرحله نرسیده
    Processing,  // در حال پردازش
    Completed,   // موفق
    Failed,      // ناموفق
    Skipped      // رد شده (مثلاً به دلیل min profit)
}
```

---

## 📋 Analysis Models

### PipelineAnalysisResult
```csharp
public sealed record PipelineAnalysisResult
{
    public required string AnalysisId { get; init; }
    public required DateTime AnalyzedAtUtc { get; init; }
    public required PipelineHealthStatus OverallHealth { get; init; }
    public required string Summary { get; init; }  // خلاصه به فارسی
    public List<PipelineIssue> Issues { get; init; } = [];
    public List<string> Recommendations { get; init; } = [];
    public PipelineMetrics Metrics { get; init; } = new();
    public string? RawAiResponse { get; init; }
    public int TokensUsed { get; init; }
    public long AnalysisDurationMs { get; init; }
}
```

### PipelineIssue
```csharp
public sealed record PipelineIssue
{
    public required string IssueId { get; init; }
    public required IssueSeverity Severity { get; init; }
    public required PipelineStage AffectedStage { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public string? RootCause { get; init; }
    public List<string> AffectedItems { get; init; } = [];
    public string? SuggestedFix { get; init; }
}
```

### PipelineMetrics
```csharp
public sealed record PipelineMetrics
{
    public double OverallSuccessRate { get; init; }
    public double CrawlSuccessRate { get; init; }
    public double CalculatorSuccessRate { get; init; }
    public double UpdateSuccessRate { get; init; }
    public int TotalItemsProcessed { get; init; }
    public int TotalErrors { get; init; }
    public int TotalWarnings { get; init; }
    public TimeSpan AverageCrawlDuration { get; init; }
    public TimeSpan AverageCalculatorDuration { get; init; }
    public Dictionary<string, int> ErrorsByType { get; init; } = [];
    public Dictionary<string, int> WarningsByType { get; init; } = [];
}
```

---

## 🔍 Item Trace Models

### ItemTraceResult
```csharp
public sealed record ItemTraceResult
{
    public required string ItemIdentifier { get; init; }
    public required DateTime TracedAtUtc { get; init; }
    public List<ItemTraceStep> Steps { get; init; } = [];
    public bool CompletedSuccessfully { get; init; }
    public string? FailurePoint { get; init; }
    public string? FailureReason { get; init; }
    public string AiAnalysis { get; init; } = "";  // تحلیل AI به فارسی
}
```

### ItemTraceStep
```csharp
public sealed record ItemTraceStep
{
    public required PipelineStage Stage { get; init; }
    public required string ServiceName { get; init; }
    public required DateTime TimestampUtc { get; init; }
    public required ItemStepStatus Status { get; init; }
    public string? InputData { get; init; }
    public string? OutputData { get; init; }
    public string? ErrorMessage { get; init; }
    public TimeSpan? Duration { get; init; }
}
```

---

## 📡 Status Models

### PipelineStatusSummary
```csharp
public sealed record PipelineStatusSummary
{
    public required PipelineHealthStatus OverallHealth { get; init; }
    public required DateTime CheckedAtUtc { get; init; }
    public Dictionary<string, ServiceStatus> Services { get; init; } = [];
    public int ActiveRuns { get; init; }
    public int PendingItems { get; init; }
    public DateTime? LastSuccessfulRun { get; init; }
    public List<string> ActiveAlerts { get; init; } = [];
}
```

### ServiceStatus
```csharp
public sealed record ServiceStatus
{
    public required string ServiceName { get; init; }
    public required bool IsRunning { get; init; }
    public required PipelineHealthStatus Health { get; init; }
    public DateTime? LastRunAt { get; init; }
    public DateTime? NextScheduledRunAt { get; init; }
    public int RecentSuccessCount { get; init; }
    public int RecentFailureCount { get; init; }
    public string? LastError { get; init; }
}
```

---

## 🤖 AI Request/Response Models

### PipelineAnalysisRequest (to AI)
```csharp
public sealed record PipelineAnalysisRequest
{
    [JsonPropertyName("runs")]
    public List<RunSummary> Runs { get; init; } = [];
    
    [JsonPropertyName("logs")]
    public List<LogEntry> Logs { get; init; } = [];
    
    [JsonPropertyName("database_stats")]
    public DatabaseStats? DatabaseStats { get; init; }
}
```

### AiAnalysisResponse (from AI)
```csharp
public sealed record AiAnalysisResponse
{
    [JsonPropertyName("health_status")]
    public string HealthStatus { get; init; } = "unknown";
    
    [JsonPropertyName("summary")]
    public string Summary { get; init; } = "";
    
    [JsonPropertyName("issues")]
    public List<AiIssue> Issues { get; init; } = [];
    
    [JsonPropertyName("recommendations")]
    public List<string> Recommendations { get; init; } = [];
    
    [JsonPropertyName("metrics")]
    public AiMetrics? Metrics { get; init; }
}
```

---

## 🗄️ Database Tables Used

| Table | Fields Used | Purpose |
|-------|-------------|---------|
| `CrawlerRun` | Id, Status, StartedAtUtc, CompletedAtUtc, TotalPages, SuccessCount, FailureCount | وضعیت اجراهای کراولر |
| `CalculatorRun` | Id, Status, StartedAtUtc, CompletedAtUtc, TotalVariants, SuccessCount, FailedCount, SkippedCount, ErrorMessage | وضعیت اجراهای Calculator |
| `CrawlerNormalizedItem` | VariantKey, NormalizedHash, SourceUrl, Price, StockStatus, CreatedAt | ردیابی آیتم در مرحله Crawl |
| `SupplierOfferPrice` | Id, SourceUrl, FinalPrice, CreatedAt | ردیابی آیتم در مرحله Store |
| `SnappShopOfferSnapshot` | Id, SnappShopProductId, CalculatedPrice, CreatedAt | ردیابی آیتم در مرحله Calculate |
| `PriceUpdate` | Id, SnappShopProductId, Status, ErrorMessage, CreatedAt | ردیابی آیتم در مرحله Update |
