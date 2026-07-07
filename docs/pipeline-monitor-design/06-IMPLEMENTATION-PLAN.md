# Implementation Plan - Pipeline Monitor

## 📋 Overview

این داکیومنت برنامه پیاده‌سازی سیستم مانیتورینگ هوشمند پایپلاین را شرح می‌دهد.

---

## 🗂️ Files to Create

### Core Files (5 files)
```
Client/VWare.Crawler.Service/Core/AI/PipelineMonitor/
├── IPipelineMonitor.cs           # Interface definition
├── PipelineMonitorService.cs     # Main implementation
├── PipelineMonitorBackgroundService.cs  # Background worker
├── PipelineMonitorModels.cs      # All DTOs and models
└── PipelineMonitorOptions.cs     # Configuration options
```

### Configuration (1 file)
```
Client/VWare.Crawler.Service/Configuration/
└── PipelineMonitorServiceExtensions.cs  # DI registration
```

### Controller (1 file)
```
Client/VWare.Crawler.Service/Controllers/
└── PipelineMonitorController.cs  # API endpoints
```

**Total: 7 files**

---

## 📅 Implementation Phases

### Phase 1: Core Infrastructure (Day 1)
**Goal:** ایجاد ساختار پایه و مدل‌ها

| Task | File | Priority |
|------|------|----------|
| ✅ Create Options class | `PipelineMonitorOptions.cs` | P0 |
| ✅ Create all models and enums | `PipelineMonitorModels.cs` | P0 |
| ✅ Create interface | `IPipelineMonitor.cs` | P0 |

**Deliverable:** کد کامپایل می‌شود، هیچ functionality ندارد

---

### Phase 2: Data Collection (Day 2)
**Goal:** پیاده‌سازی جمع‌آوری داده از منابع مختلف

| Task | Method in `PipelineMonitorService.cs` | Priority |
|------|--------------------------------------|----------|
| Read CrawlerRun from DB | `GetCrawlerRunsAsync()` | P0 |
| Read CalculatorRun from DB | `GetCalculatorRunsAsync()` | P0 |
| Read log files | `ReadRecentLogsAsync()` | P0 |
| Get database stats | `GetDatabaseStatsAsync()` | P1 |
| Parse log lines | `ParseLogLine()` | P0 |

**Deliverable:** سیستم می‌تواند داده‌ها را جمع‌آوری کند

---

### Phase 3: AI Integration (Day 3)
**Goal:** یکپارچه‌سازی با GapGPT API

| Task | Method | Priority |
|------|--------|----------|
| Build system prompt | `GetSystemPrompt()` | P0 |
| Build analysis prompt | `BuildAnalysisPrompt()` | P0 |
| Call GapGPT API | `AnalyzePipelineHealthAsync()` | P0 |
| Parse AI response | `ParseAiResponse()` | P0 |
| Map to domain models | `MapIssue()`, `MapMetrics()` | P0 |

**Deliverable:** تحلیل AI کار می‌کند

---

### Phase 4: Item Tracing (Day 4)
**Goal:** پیاده‌سازی ردیابی آیتم

| Task | Method | Priority |
|------|--------|----------|
| Find in CrawlerNormalizedItem | Part of `TraceItemThroughPipelineAsync()` | P0 |
| Find in SupplierOfferPrice | Part of `TraceItemThroughPipelineAsync()` | P0 |
| Find in SnappShopOfferSnapshot | Part of `TraceItemThroughPipelineAsync()` | P0 |
| Find in PriceUpdate | Part of `TraceItemThroughPipelineAsync()` | P0 |
| AI analysis for trace | `AnalyzeItemTraceAsync()` | P1 |

**Deliverable:** ردیابی آیتم کامل است

---

### Phase 5: Background Service & API (Day 5)
**Goal:** پیاده‌سازی Background Worker و API Controller

| Task | File | Priority |
|------|------|----------|
| Create background service | `PipelineMonitorBackgroundService.cs` | P0 |
| Create DI extensions | `PipelineMonitorServiceExtensions.cs` | P0 |
| Create API controller | `PipelineMonitorController.cs` | P0 |
| Add endpoints | All 6 endpoints | P0 |

**Deliverable:** سیستم آماده استفاده است

---

### Phase 6: Testing & Polish (Day 6)
**Goal:** تست و بهینه‌سازی

| Task | Priority |
|------|----------|
| Manual testing of all endpoints | P0 |
| Test with real logs | P0 |
| Error handling improvements | P1 |
| Logging improvements | P1 |
| Documentation update | P2 |

**Deliverable:** سیستم production-ready است

---

## 🏗️ Class Diagram

```
┌─────────────────────────────────────────────────────────────┐
│                    IPipelineMonitor                         │
├─────────────────────────────────────────────────────────────┤
│ + IsConfigured: bool                                        │
│ + AnalyzePipelineHealthAsync(): Task<PipelineAnalysisResult>│
│ + AnalyzeServiceRunsAsync(): Task<PipelineAnalysisResult>   │
│ + TraceItemThroughPipelineAsync(): Task<ItemTraceResult>    │
│ + GetRecentAnalysesAsync(): Task<IReadOnlyList<...>>        │
│ + GetCurrentStatusAsync(): Task<PipelineStatusSummary>      │
└─────────────────────────────────────────────────────────────┘
                              △
                              │ implements
                              │
┌─────────────────────────────────────────────────────────────┐
│                  PipelineMonitorService                     │
├─────────────────────────────────────────────────────────────┤
│ - _gapGpt: IGapGptClient                                    │
│ - _serviceProvider: IServiceProvider                        │
│ - _options: PipelineMonitorOptions                          │
│ - _logger: ILogger                                          │
├─────────────────────────────────────────────────────────────┤
│ # CollectPipelineDataAsync(): Task<PipelineAnalysisRequest> │
│ # GetCrawlerRunsAsync(): Task<List<RunSummary>>             │
│ # GetCalculatorRunsAsync(): Task<List<RunSummary>>          │
│ # ReadRecentLogsAsync(): Task<List<LogEntry>>               │
│ # GetDatabaseStatsAsync(): Task<DatabaseStats>              │
│ # BuildAnalysisPrompt(): string                             │
│ # GetSystemPrompt(): string                                 │
│ # ParseAiResponse(): AiAnalysisResponse                     │
│ # MapIssue(): PipelineIssue                                 │
│ # MapMetrics(): PipelineMetrics                             │
└─────────────────────────────────────────────────────────────┘
                              │
                              │ uses
                              ▼
┌─────────────────────────────────────────────────────────────┐
│                    IGapGptClient                            │
├─────────────────────────────────────────────────────────────┤
│ + SendChatAsync(): Task<string>                             │
│ + SendChatWithSystemAsync(): Task<string>                   │
│ + SendChatWithMetadataAsync(): Task<GapGptResult>           │
└─────────────────────────────────────────────────────────────┘
```

---

## 📊 Data Flow

```
┌──────────────────────────────────────────────────────────────────────┐
│                           Data Sources                               │
├───────────────┬───────────────┬──────────────────┬──────────────────┤
│   Log Files   │  CrawlerRun   │  CalculatorRun   │   Other Tables   │
│   (*.log)     │    (DB)       │      (DB)        │      (DB)        │
└───────┬───────┴───────┬───────┴────────┬─────────┴────────┬─────────┘
        │               │                │                  │
        ▼               ▼                ▼                  ▼
┌──────────────────────────────────────────────────────────────────────┐
│                    PipelineMonitorService                            │
│  ┌────────────────────────────────────────────────────────────────┐  │
│  │              CollectPipelineDataAsync()                        │  │
│  │  • ReadRecentLogsAsync() - Parse log files                     │  │
│  │  • GetCrawlerRunsAsync() - Query CrawlerRun table              │  │
│  │  • GetCalculatorRunsAsync() - Query CalculatorRun table        │  │
│  │  • GetDatabaseStatsAsync() - Aggregate stats                   │  │
│  └────────────────────────────────────────────────────────────────┘  │
│                              │                                        │
│                              ▼                                        │
│  ┌────────────────────────────────────────────────────────────────┐  │
│  │                PipelineAnalysisRequest                         │  │
│  │  { runs: [...], logs: [...], database_stats: {...} }           │  │
│  └────────────────────────────────────────────────────────────────┘  │
│                              │                                        │
│                              ▼                                        │
│  ┌────────────────────────────────────────────────────────────────┐  │
│  │              BuildAnalysisPrompt()                             │  │
│  │  Convert data to prompt text for AI                            │  │
│  └────────────────────────────────────────────────────────────────┘  │
│                              │                                        │
│                              ▼                                        │
│  ┌────────────────────────────────────────────────────────────────┐  │
│  │                  GapGPT API Call                               │  │
│  │  SendChatWithSystemAsync(systemPrompt, analysisPrompt)         │  │
│  └────────────────────────────────────────────────────────────────┘  │
│                              │                                        │
│                              ▼                                        │
│  ┌────────────────────────────────────────────────────────────────┐  │
│  │              ParseAiResponse()                                 │  │
│  │  JSON → AiAnalysisResponse → PipelineAnalysisResult            │  │
│  └────────────────────────────────────────────────────────────────┘  │
└──────────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌──────────────────────────────────────────────────────────────────────┐
│                        Output                                        │
├──────────────────────────────────────────────────────────────────────┤
│  PipelineAnalysisResult:                                             │
│  • OverallHealth: Healthy | Warning | Critical                       │
│  • Summary: "پایپلاین در وضعیت هشدار..."                              │
│  • Issues: [{severity, stage, title, description, suggested_fix}]    │
│  • Recommendations: ["بررسی سایت Lipak", "افزایش retry"]              │
│  • Metrics: {success_rates, error_counts, ...}                       │
└──────────────────────────────────────────────────────────────────────┘
```

---

## ✅ Checklist

### Phase 1: Core Infrastructure
- [x] `PipelineMonitorOptions.cs` created
- [x] `PipelineMonitorModels.cs` created (all enums and records)
- [x] `IPipelineMonitor.cs` created
- [x] Code compiles

### Phase 2: Data Collection & Main Service
- [x] `GetCrawlerRunsAsync()` implemented
- [x] `GetCalculatorRunsAsync()` implemented
- [x] `ReadRecentLogsAsync()` implemented
- [x] `ParseLogLine()` implemented (GeneratedRegex)
- [x] `GetDatabaseStatsAsync()` implemented
- [x] IServiceScopeFactory for scoped DbContext access
- [x] SemaphoreSlim for concurrent analysis protection
- [x] CancellationTokenSource with 30s timeout (NFR-1.1)
- [x] JSON file persistence for analysis history
- [x] MaskSensitiveData with GeneratedRegex (API keys, JWT, phone, connection strings)

### Phase 3: AI Integration
- [x] `GetSystemPrompt()` implemented (5-stage pipeline, key entities, common issues)
- [x] `BuildAnalysisPrompt()` implemented (with sensitive data masking)
- [x] `AnalyzePipelineHealthAsync()` implemented
- [x] `ParseAiResponse()` implemented (with markdown code block fallback)
- [x] Mapping functions implemented (MapIssue, MapMetrics with all fields)

### Phase 4: Item Tracing
- [x] `TraceItemThroughPipelineAsync()` implemented
- [x] All 5 stages traced correctly (FindLink added per review feedback)
- [x] `AnalyzeItemTraceAsync()` implemented (Persian output, masked prompt)
- [x] RelatedEntityId set to Guid for all stages

**Implementation note:** Stage 5 (UpdateMarketplace) uses SnappShopOfferSnapshot.UpdateApplied flag instead of a separate PriceUpdate entity, which does not have the needed fields.

### Phase 5: Background Service & API
- [x] `PipelineMonitorBackgroundService.cs` created
- [x] `PipelineMonitorServiceExtensions.cs` created
- [x] `PipelineMonitorController.cs` created
- [x] All 6 endpoints working
- [x] DI registration working
- [x] Registered in Program.cs
- [x] Configuration in appsettings.json

### Phase 6: Testing & Polish
- [x] Error handling verified (try-catch on GetCurrentStatusAsync, timeout handling)
- [x] Logging verified (correlation IDs, duration, structured logging)
- [x] XML documentation complete (IPipelineMonitor, Controller)
- [x] Sensitive data masking applied to all AI prompts
- [x] Build: 0 errors
- [ ] Unit tests (separate task)
- [ ] Integration test with live GapGPT (requires running service)

---

## 🚀 Quick Start After Implementation

```bash
# 1. Add config to appsettings.json (see 05-CONFIGURATION.md)

# 2. Register in Program.cs
services.AddPipelineMonitor(configuration);

# 3. Run the service
dotnet run

# 4. Test endpoints
curl http://localhost:8080/api/pipelinemonitor/ready
curl http://localhost:8080/api/pipelinemonitor/status
curl -X POST http://localhost:8080/api/pipelinemonitor/analyze
```
