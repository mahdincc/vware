using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Application.Persistence;
using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Core.AI.GapGpt;

namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

/// <summary>
/// AI-powered Pipeline Monitor implementation.
/// سرویس مانیتورینگ هوشمند پایپلاین VWare
/// 
/// این سرویس با استفاده از GapGPT API لاگ‌ها و اجراهای سرویس‌ها را تحلیل می‌کند
/// و مشکلات احتمالی در پروسه کراول، ذخیره‌سازی، محاسبه و آپدیت را شناسایی می‌کند.
/// </summary>
public sealed partial class PipelineMonitorService : IPipelineMonitor
{
    private readonly IGapGptClient _gapGpt;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly PipelineMonitorOptions _options;
    private readonly ILogger<PipelineMonitorService> _logger;
    private readonly SemaphoreSlim _analysisLock = new(1, 1);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public PipelineMonitorService(
        IGapGptClient gapGpt,
        IServiceScopeFactory scopeFactory,
        IOptions<PipelineMonitorOptions> options,
        ILogger<PipelineMonitorService> logger)
    {
        _gapGpt = gapGpt;
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;

        if (_options.Enabled)
        {
            _logger.LogInformation(
                "PipelineMonitor initialized interval={Interval}min sampleSize={SampleSize}",
                _options.IntervalMinutes,
                _options.SampleSize);
        }
    }

    public bool IsConfigured => _options.Enabled && _gapGpt.IsConfigured;

    public async Task<PipelineAnalysisResult> AnalyzePipelineHealthAsync(
        CancellationToken cancellationToken = default)
    {
        // Concurrent protection - only one analysis at a time
        if (!await _analysisLock.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken))
        {
            return new PipelineAnalysisResult
            {
                AnalysisId = "locked",
                AnalyzedAtUtc = DateTime.UtcNow,
                OverallHealth = PipelineHealthStatus.Unknown,
                Summary = "تحلیل دیگری در حال اجراست. لطفاً چند ثانیه صبر کنید."
            };
        }

        try
        {
            var sw = Stopwatch.StartNew();
            var analysisId = Guid.NewGuid().ToString("N")[..8];

            _logger.LogInformation("Starting pipeline health analysis id={AnalysisId}", analysisId);

            // Timeout for NFR-1.1 (max 30 seconds)
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(_options.AnalysisTimeoutSeconds));

            try
            {
                // 1. Collect data from all sources
                var request = await CollectPipelineDataAsync(cts.Token);

                // 2. Build prompt and call AI
                var prompt = BuildAnalysisPrompt(request);
                var systemPrompt = GetSystemPrompt();

                var aiResponse = await _gapGpt.SendChatWithSystemAsync(
                    systemPrompt,
                    prompt,
                    model: _options.AiModel,
                    temperature: 0.2,
                    maxTokens: 2048,
                    jsonMode: true,
                    cancellationToken: cts.Token);

                // 3. Parse AI response with fallback
                var aiResult = ParseAiResponse(aiResponse);

                sw.Stop();

                var result = new PipelineAnalysisResult
                {
                    AnalysisId = analysisId,
                    AnalyzedAtUtc = DateTime.UtcNow,
                    OverallHealth = ParseHealthStatus(aiResult.HealthStatus),
                    Summary = aiResult.Summary,
                    Issues = aiResult.Issues.Select(MapIssue).ToList(),
                    Recommendations = aiResult.Recommendations,
                    Metrics = MapMetrics(aiResult.Metrics),
                    RawAiResponse = aiResponse,
                    AnalysisDurationMs = sw.ElapsedMilliseconds
                };

                _logger.LogInformation(
                    "Pipeline analysis complete id={AnalysisId} health={Health} issues={IssueCount} duration={Duration}ms",
                    analysisId, result.OverallHealth, result.Issues.Count, sw.ElapsedMilliseconds);

                // Persist if enabled
                if (_options.PersistAnalysisResults)
                    await PersistAnalysisResultAsync(result);

                return result;
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("Pipeline analysis timed out after {Timeout}s id={AnalysisId}",
                    _options.AnalysisTimeoutSeconds, analysisId);

                return new PipelineAnalysisResult
                {
                    AnalysisId = analysisId,
                    AnalyzedAtUtc = DateTime.UtcNow,
                    OverallHealth = PipelineHealthStatus.Unknown,
                    Summary = $"تحلیل به دلیل timeout ({_options.AnalysisTimeoutSeconds} ثانیه) متوقف شد.",
                    AnalysisDurationMs = sw.ElapsedMilliseconds
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Pipeline analysis failed id={AnalysisId}", analysisId);

                return new PipelineAnalysisResult
                {
                    AnalysisId = analysisId,
                    AnalyzedAtUtc = DateTime.UtcNow,
                    OverallHealth = PipelineHealthStatus.Unknown,
                    Summary = $"Analysis failed: {ex.Message}",
                    AnalysisDurationMs = sw.ElapsedMilliseconds
                };
            }
        }
        finally
        {
            _analysisLock.Release();
        }
    }

    public async Task<PipelineAnalysisResult> AnalyzeServiceRunsAsync(
        string serviceName,
        int sampleSize = 5,
        CancellationToken cancellationToken = default)
    {
        var analysisId = Guid.NewGuid().ToString("N")[..8];
        var sw = Stopwatch.StartNew();

        _logger.LogInformation(
            "Analyzing service runs id={AnalysisId} service={Service} sampleSize={Size}",
            analysisId, serviceName, sampleSize);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var runs = serviceName.ToLowerInvariant() switch
            {
                "crawler" => await GetCrawlerRunsAsync(dbContext, sampleSize, cancellationToken),
                "calculator" => await GetCalculatorRunsAsync(dbContext, sampleSize, cancellationToken),
                _ => throw new ArgumentException($"Unknown service: {serviceName}")
            };

            var logs = await ReadRecentLogsAsync(serviceName, cancellationToken);

            var request = new PipelineAnalysisRequest
            {
                Runs = runs,
                Logs = logs
            };

            var prompt = BuildServiceAnalysisPrompt(serviceName, request);
            var systemPrompt = GetSystemPrompt();

            var aiResponse = await _gapGpt.SendChatWithSystemAsync(
                systemPrompt,
                prompt,
                model: _options.AiModel,
                temperature: 0.2,
                maxTokens: 1536,
                jsonMode: true,
                cancellationToken: cancellationToken);

            var aiResult = ParseAiResponse(aiResponse);
            sw.Stop();

            var result = new PipelineAnalysisResult
            {
                AnalysisId = analysisId,
                AnalyzedAtUtc = DateTime.UtcNow,
                OverallHealth = ParseHealthStatus(aiResult.HealthStatus),
                Summary = aiResult.Summary,
                ServiceName = serviceName,
                Issues = aiResult.Issues.Select(MapIssue).ToList(),
                Recommendations = aiResult.Recommendations,
                Metrics = MapMetrics(aiResult.Metrics),
                RawAiResponse = aiResponse,
                AnalysisDurationMs = sw.ElapsedMilliseconds
            };

            if (_options.PersistAnalysisResults)
                await PersistAnalysisResultAsync(result);

            _logger.LogInformation(
                "Service analysis complete id={AnalysisId} service={Service} health={Health} issues={IssueCount} duration={Duration}ms",
                analysisId, serviceName, result.OverallHealth, result.Issues.Count, sw.ElapsedMilliseconds);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Service analysis failed id={AnalysisId} service={Service} duration={Duration}ms",
                analysisId, serviceName, sw.ElapsedMilliseconds);
            throw;
        }
    }

    public async Task<ItemTraceResult> TraceItemThroughPipelineAsync(
        string itemIdentifier,
        int maxResults = 10,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Tracing item through pipeline: {ItemId}", itemIdentifier);

        var steps = new List<ItemTraceStep>();
        var tracedAtUtc = DateTime.UtcNow;

        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        try
        {
            // ── Stage 1: FindLink ──
            // Search CrawlerPage for discovered URLs matching the identifier
            var crawlerPage = await dbContext.CrawlerPages
                .Where(p => p.SourceUrl.Contains(itemIdentifier))
                .OrderByDescending(p => p.CapturedAtUtc)
                .Take(maxResults)
                .FirstOrDefaultAsync(cancellationToken);

            if (crawlerPage != null)
            {
                steps.Add(new ItemTraceStep
                {
                    Stage = PipelineStage.FindLink,
                    ServiceName = "VWare.Crawler.Service",
                    TimestampUtc = crawlerPage.CapturedAtUtc,
                    Status = crawlerPage.ErrorType == CrawlErrorType.None
                        ? ItemStepStatus.Completed
                        : ItemStepStatus.Failed,
                    InputData = crawlerPage.SourceUrl,
                    OutputData = $"HttpStatus={crawlerPage.HttpStatusCode}, UrlKind={crawlerPage.UrlKind}",
                    ErrorMessage = crawlerPage.ErrorType != CrawlErrorType.None
                        ? $"[{crawlerPage.ErrorType}] {crawlerPage.ErrorMessage}"
                        : null,
                    RelatedEntityId = crawlerPage.CrawlerRunId
                });
            }

            // ── Stage 2: Crawl ──
            // Search CrawlerNormalizedItem by VariantKey, NormalizedHash, or SourceUrl
            var crawledItem = await dbContext.Set<CrawlerNormalizedItem>()
                .Where(x => x.VariantKey == itemIdentifier ||
                           x.NormalizedHash == itemIdentifier ||
                           x.SourceUrl.Contains(itemIdentifier))
                .OrderByDescending(x => x.CapturedAtUtc)
                .Take(maxResults)
                .FirstOrDefaultAsync(cancellationToken);

            if (crawledItem != null)
            {
                steps.Add(new ItemTraceStep
                {
                    Stage = PipelineStage.Crawl,
                    ServiceName = "VWare.Crawler.Service",
                    TimestampUtc = crawledItem.CapturedAtUtc,
                    Status = ItemStepStatus.Completed,
                    InputData = crawledItem.SourceUrl,
                    OutputData = $"VariantKey={crawledItem.VariantKey}, Price={crawledItem.Price}, Stock={crawledItem.StockStatus}",
                    Duration = crawlerPage != null
                        ? crawledItem.CapturedAtUtc - crawlerPage.CapturedAtUtc
                        : null,
                    RelatedEntityId = crawledItem.CrawlerRunId
                });
            }

            // ── Stage 3: StoreToDatabase ──
            // Search SupplierOfferPrice linked via SupplierUrl
            var supplierPrice = await dbContext.Set<SupplierOfferPrice>()
                .Where(x => x.SupplierUrl.Contains(itemIdentifier))
                .OrderByDescending(x => x.LastCrawledAtUtc)
                .Take(maxResults)
                .FirstOrDefaultAsync(cancellationToken);

            if (supplierPrice != null)
            {
                steps.Add(new ItemTraceStep
                {
                    Stage = PipelineStage.StoreToDatabase,
                    ServiceName = "VWare.Crawler.Service",
                    TimestampUtc = supplierPrice.LastCrawledAtUtc,
                    Status = ItemStepStatus.Completed,
                    OutputData = $"Supplier={supplierPrice.SupplierName}, Price={supplierPrice.Price}, Status={supplierPrice.Status}",
                    Duration = crawledItem != null
                        ? supplierPrice.LastCrawledAtUtc - crawledItem.CapturedAtUtc
                        : null,
                    RelatedEntityId = supplierPrice.Id
                });
            }

            // ── Stage 4: Calculate ──
            // Search SnappShopOfferSnapshot for calculated price
            var snapshot = await dbContext.Set<SnappShopOfferSnapshot>()
                .Where(x => (x.SnappShopProductId != null && x.SnappShopProductId == itemIdentifier) ||
                           (x.NormalizedVariantKey != null && x.NormalizedVariantKey == itemIdentifier) ||
                           (x.Sku != null && x.Sku == itemIdentifier))
                .OrderByDescending(x => x.CapturedAtUtc)
                .Take(maxResults)
                .FirstOrDefaultAsync(cancellationToken);

            if (snapshot != null)
            {
                steps.Add(new ItemTraceStep
                {
                    Stage = PipelineStage.Calculate,
                    ServiceName = "VWare.Calculator.Service",
                    TimestampUtc = snapshot.CapturedAtUtc,
                    Status = snapshot.CalculatedPrice.HasValue
                        ? ItemStepStatus.Completed
                        : ItemStepStatus.Failed,
                    InputData = $"BuyBoxPrice={snapshot.BuyBoxPrice}, BestSupplierPrice={snapshot.BestSupplierPrice}",
                    OutputData = $"CalculatedPrice={snapshot.CalculatedPrice}, Method={snapshot.PricingMethodUsed}",
                    ErrorMessage = !snapshot.CalculatedPrice.HasValue
                        ? "No calculated price produced"
                        : null,
                    RelatedEntityId = snapshot.CalculatorRunId
                });

                // ── Stage 5: UpdateMarketplace ──
                // Check SnappShopOfferSnapshot.UpdateApplied flag
                steps.Add(new ItemTraceStep
                {
                    Stage = PipelineStage.UpdateMarketplace,
                    ServiceName = "VWare.SnappShop.Service",
                    TimestampUtc = snapshot.CapturedAtUtc,
                    Status = snapshot.UpdateApplied
                        ? ItemStepStatus.Completed
                        : ItemStepStatus.Skipped,
                    InputData = $"CalculatedPrice={snapshot.CalculatedPrice}",
                    OutputData = $"UpdateApplied={snapshot.UpdateApplied}, WinBuyBox={snapshot.WinBuyBox}",
                    ErrorMessage = !snapshot.UpdateApplied ? snapshot.SkipReason : null,
                    RelatedEntityId = snapshot.Id
                });
            }

            // ── Determine completion status ──
            var completedSuccessfully = steps.Count == 5 &&
                                        steps.All(s => s.Status == ItemStepStatus.Completed);
            var failurePoint = steps.FirstOrDefault(s => s.Status == ItemStepStatus.Failed);
            var skippedPoint = failurePoint == null
                ? steps.FirstOrDefault(s => s.Status == ItemStepStatus.Skipped)
                : null;

            // ── AI analysis ──
            var aiAnalysis = await AnalyzeItemTraceAsync(itemIdentifier, steps, cancellationToken);

            return new ItemTraceResult
            {
                ItemIdentifier = itemIdentifier,
                TracedAtUtc = tracedAtUtc,
                Steps = steps,
                CompletedSuccessfully = completedSuccessfully,
                FailurePoint = failurePoint?.Stage.ToString() ?? skippedPoint?.Stage.ToString(),
                FailureReason = failurePoint?.ErrorMessage ?? skippedPoint?.ErrorMessage,
                AiAnalysis = aiAnalysis
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to trace item: {ItemId}", itemIdentifier);
            throw;
        }
    }

    public async Task<IReadOnlyList<PipelineAnalysisResult>> GetRecentAnalysesAsync(
        int count = 10,
        CancellationToken cancellationToken = default)
    {
        var results = new List<PipelineAnalysisResult>();

        try
        {
            var historyPath = _options.AnalysisHistoryPath;
            if (!Directory.Exists(historyPath))
                return results;

            var files = Directory.GetFiles(historyPath, "analysis-*.json")
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                .Take(count);

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var json = await File.ReadAllTextAsync(file, cancellationToken);
                    var result = JsonSerializer.Deserialize<PipelineAnalysisResult>(json, JsonOptions);
                    if (result != null)
                        results.Add(result);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to read analysis file: {File}", file);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load analysis history");
        }

        return results;
    }

    public async Task<PipelineStatusSummary> GetCurrentStatusAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var now = DateTime.UtcNow;
            var last24h = now.AddHours(-24);

            // Get recent crawler runs
            var recentCrawlerRuns = await dbContext.Set<CrawlerRun>()
                .Where(r => r.StartedAtUtc >= last24h)
                .OrderByDescending(r => r.StartedAtUtc)
                .Take(10)
                .ToListAsync(cancellationToken);

            // Get recent calculator runs
            var recentCalculatorRuns = await dbContext.Set<CalculatorRun>()
                .Where(r => r.StartedAtUtc >= last24h)
                .OrderByDescending(r => r.StartedAtUtc)
                .Take(10)
                .ToListAsync(cancellationToken);

            var crawlerHealth = DetermineServiceHealth(recentCrawlerRuns);
            var calculatorHealth = DetermineServiceHealth(recentCalculatorRuns);

            var overallHealth = (crawlerHealth, calculatorHealth) switch
            {
                (PipelineHealthStatus.Critical, _) => PipelineHealthStatus.Critical,
                (_, PipelineHealthStatus.Critical) => PipelineHealthStatus.Critical,
                (PipelineHealthStatus.Warning, _) => PipelineHealthStatus.Warning,
                (_, PipelineHealthStatus.Warning) => PipelineHealthStatus.Warning,
                _ => PipelineHealthStatus.Healthy
            };

            return new PipelineStatusSummary
            {
                OverallHealth = overallHealth,
                CheckedAtUtc = now,
                Services = new Dictionary<string, ServiceStatus>
                {
                    ["Crawler"] = new ServiceStatus
                    {
                        ServiceName = "VWare.Crawler.Service",
                        IsRunning = recentCrawlerRuns.Any(r => r.Status == CrawlerRunStatus.Running),
                        Health = crawlerHealth,
                        LastRunAt = recentCrawlerRuns.FirstOrDefault()?.StartedAtUtc,
                        RecentSuccessCount = recentCrawlerRuns.Count(r => r.Status == CrawlerRunStatus.Completed),
                        RecentFailureCount = recentCrawlerRuns.Count(r => r.Status == CrawlerRunStatus.Failed)
                    },
                    ["Calculator"] = new ServiceStatus
                    {
                        ServiceName = "VWare.Calculator.Service",
                        IsRunning = recentCalculatorRuns.Any(r => r.Status == CalculatorRunStatus.Running),
                        Health = calculatorHealth,
                        LastRunAt = recentCalculatorRuns.FirstOrDefault()?.StartedAtUtc,
                        RecentSuccessCount = recentCalculatorRuns.Count(r => r.Status == CalculatorRunStatus.Completed),
                        RecentFailureCount = recentCalculatorRuns.Count(r => r.Status == CalculatorRunStatus.Failed)
                    }
                },
                ActiveRuns = recentCrawlerRuns.Count(r => r.Status == CrawlerRunStatus.Running) +
                            recentCalculatorRuns.Count(r => r.Status == CalculatorRunStatus.Running),
                LastSuccessfulRun = recentCalculatorRuns
                    .Where(r => r.Status == CalculatorRunStatus.Completed)
                    .Select(r => r.CompletedAtUtc)
                    .FirstOrDefault()
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get current pipeline status");

            return new PipelineStatusSummary
            {
                OverallHealth = PipelineHealthStatus.Unknown,
                CheckedAtUtc = DateTime.UtcNow,
                ActiveAlerts = ["Failed to query pipeline status from database"]
            };
        }
    }

    #region Private Methods - Data Collection

    private async Task<PipelineAnalysisRequest> CollectPipelineDataAsync(
        CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var runs = new List<RunSummary>();

        // Collect crawler runs
        var crawlerRuns = await GetCrawlerRunsAsync(dbContext, _options.SampleSize, cancellationToken);
        runs.AddRange(crawlerRuns);

        // Collect calculator runs
        var calculatorRuns = await GetCalculatorRunsAsync(dbContext, _options.SampleSize, cancellationToken);
        runs.AddRange(calculatorRuns);

        // Collect logs
        var logs = new List<LogEntry>();
        logs.AddRange(await ReadRecentLogsAsync("crawler", cancellationToken));
        logs.AddRange(await ReadRecentLogsAsync("calculator", cancellationToken));

        // Get database stats
        var dbStats = await GetDatabaseStatsAsync(dbContext, cancellationToken);

        return new PipelineAnalysisRequest
        {
            Runs = runs,
            Logs = logs.OrderByDescending(l => l.Timestamp).Take(_options.MaxLogLinesToAnalyze).ToList(),
            DatabaseStats = dbStats
        };
    }

    private async Task<List<RunSummary>> GetCrawlerRunsAsync(
        ApplicationDbContext dbContext,
        int count,
        CancellationToken cancellationToken)
    {
        var runs = await dbContext.Set<CrawlerRun>()
            .OrderByDescending(r => r.StartedAtUtc)
            .Take(count)
            .ToListAsync(cancellationToken);

        return runs.Select(r => new RunSummary
        {
            Service = "Crawler",
            Stage = "Crawl",
            Status = r.Status.ToString(),
            StartedAt = r.StartedAtUtc.ToString("O"),
            DurationSeconds = r.CompletedAtUtc.HasValue 
                ? (r.CompletedAtUtc.Value - r.StartedAtUtc).TotalSeconds 
                : null,
            TotalItems = r.TotalPages,
            SuccessCount = r.SuccessCount,
            FailedCount = r.FailureCount
        }).ToList();
    }

    private async Task<List<RunSummary>> GetCalculatorRunsAsync(
        ApplicationDbContext dbContext,
        int count,
        CancellationToken cancellationToken)
    {
        var runs = await dbContext.Set<CalculatorRun>()
            .OrderByDescending(r => r.StartedAtUtc)
            .Take(count)
            .ToListAsync(cancellationToken);

        return runs.Select(r => new RunSummary
        {
            Service = "Calculator",
            Stage = "Calculate",
            Status = r.Status.ToString(),
            StartedAt = r.StartedAtUtc.ToString("O"),
            DurationSeconds = r.DurationMs.HasValue ? r.DurationMs.Value / 1000.0 : null,
            TotalItems = r.TotalVariants,
            SuccessCount = r.SuccessCount,
            FailedCount = r.FailedCount,
            ErrorMessage = r.ErrorMessage
        }).ToList();
    }

    private async Task<DatabaseStats> GetDatabaseStatsAsync(
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var last24h = now.AddHours(-24);

        var crawlerRuns24h = await dbContext.Set<CrawlerRun>()
            .CountAsync(r => r.StartedAtUtc >= last24h, cancellationToken);

        var calculatorRuns24h = await dbContext.Set<CalculatorRun>()
            .CountAsync(r => r.StartedAtUtc >= last24h, cancellationToken);

        var lastCrawl = await dbContext.Set<CrawlerRun>()
            .Where(r => r.Status == CrawlerRunStatus.Completed)
            .OrderByDescending(r => r.CompletedAtUtc)
            .Select(r => r.CompletedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var lastCalc = await dbContext.Set<CalculatorRun>()
            .Where(r => r.Status == CalculatorRunStatus.Completed)
            .OrderByDescending(r => r.CompletedAtUtc)
            .Select(r => r.CompletedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        return new DatabaseStats
        {
            CrawlerRuns24h = crawlerRuns24h,
            CalculatorRuns24h = calculatorRuns24h,
            LastSuccessfulCrawl = lastCrawl?.ToString("O"),
            LastSuccessfulCalculation = lastCalc?.ToString("O")
        };
    }

    private async Task<List<LogEntry>> ReadRecentLogsAsync(
        string serviceName,
        CancellationToken cancellationToken)
    {
        var entries = new List<LogEntry>();
        
        try
        {
            var logPath = serviceName.ToLowerInvariant() switch
            {
                "crawler" => _options.LogPaths.CrawlerServiceLogs,
                "calculator" => _options.LogPaths.CalculatorServiceLogs,
                "snappshop" => _options.LogPaths.SnappShopServiceLogs,
                "tapsishop" => _options.LogPaths.TapsiShopServiceLogs,
                _ => null
            };

            if (string.IsNullOrEmpty(logPath) || !Directory.Exists(logPath))
                return entries;

            // Find most recent log file
            var logFiles = Directory.GetFiles(logPath, "*.log")
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                .Take(2)
                .ToList();

            foreach (var logFile in logFiles)
            {
                await foreach (var line in ReadLastLinesAsync(logFile, 100, cancellationToken))
                {
                    var parsed = ParseLogLine(line, serviceName);
                    if (parsed != null && IsRelevantLogEntry(parsed))
                    {
                        entries.Add(parsed);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read logs for service: {Service}", serviceName);
        }

        return entries;
    }

    private static async IAsyncEnumerable<string> ReadLastLinesAsync(
        string filePath,
        int lineCount,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var lines = new Queue<string>(lineCount);
        
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        
        while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line != null)
            {
                if (lines.Count >= lineCount)
                    lines.Dequeue();
                lines.Enqueue(line);
            }
        }

        foreach (var line in lines)
        {
            yield return line;
        }
    }

    [GeneratedRegex(@"^(?<timestamp>\d{4}-\d{2}-\d{2}\s+\d{2}:\d{2}:\d{2}\.\d+)\s+\+[\d:]+\s+\[(?<level>\w+)\]\s+(?<message>.+)$")]
    private static partial Regex LogLineRegex();

    private LogEntry? ParseLogLine(string line, string serviceName)
    {
        var match = LogLineRegex().Match(line);
        if (!match.Success)
            return null;

        return new LogEntry
        {
            Timestamp = match.Groups["timestamp"].Value,
            Level = match.Groups["level"].Value,
            Message = match.Groups["message"].Value,
            Service = serviceName
        };
    }

    private static bool IsRelevantLogEntry(LogEntry entry)
    {
        // Filter for important entries (errors, warnings, key events)
        if (entry.Level is "ERR" or "WRN" or "FTL")
            return true;

        // Include key information entries
        var keywords = new[] { 
            "Started", "Completed", "Failed", "Error", "Exception",
            "GapGpt", "Crawl", "Calculate", "Update", "Price",
            "SnappShop", "TapsiShop", "Database"
        };

        return keywords.Any(k => entry.Message.Contains(k, StringComparison.OrdinalIgnoreCase));
    }

    #endregion

    #region Private Methods - AI Prompts

    private static string GetSystemPrompt()
    {
        return """
        You are an expert DevOps and data pipeline analyst for VWare, an Iranian e-commerce price monitoring and automation platform.

        VWare Pipeline (5 stages):
        1. FIND_LINK: Index pages are scanned to discover product URLs from supplier websites
        2. CRAWL: VWare.Crawler.Service fetches prices from supplier websites (Mobile140, Lipak, TechnoLife, GooshiOnline, etc.)
        3. STORE: Crawled data is normalized (CrawlerNormalizedItem) and stored as SupplierOfferPrice in SQL Server
        4. CALCULATE: VWare.Calculator.Service computes optimal prices considering margins, commissions, and competition
        5. UPDATE: Prices are pushed to marketplaces (SnappShop, TapsiShop) via their APIs

        Key Entities:
        - CrawlerRun: A batch crawl execution with status, page counts, success/failure counts
        - CrawlerNormalizedItem: Standardized product price from a supplier (VariantKey, Price, StockStatus)
        - SupplierOfferPrice: Stored supplier price in database (SupplierName, Price, Status)
        - CalculatorRun: A pricing calculation batch with variant counts and duration
        - SnappShopOfferSnapshot: Calculated price snapshot with BuyBox info and update status

        Common Issues to Watch:
        - Supplier website changes breaking crawlers (HTML structure changes)
        - Rate limiting or blocking from supplier websites
        - Database connection timeouts or deadlocks
        - Price calculation formula errors (negative margins, commission miscalculation)
        - Marketplace API authentication failures or rate limits
        - Data sync mismatches between pipeline stages
        - Stale prices (crawl data too old for calculation)

        Your task: Analyze pipeline data and logs to identify issues, their root causes, and provide actionable recommendations.

        Always respond in valid JSON format.
        """;
    }

    private string BuildAnalysisPrompt(PipelineAnalysisRequest request)
    {
        var sb = new StringBuilder();
        
        sb.AppendLine("Analyze this VWare pipeline data and identify any issues:");
        sb.AppendLine();
        sb.AppendLine("## Recent Runs:");
        sb.AppendLine(JsonSerializer.Serialize(request.Runs, JsonOptions));
        sb.AppendLine();
        sb.AppendLine("## Database Statistics:");
        sb.AppendLine(JsonSerializer.Serialize(request.DatabaseStats, JsonOptions));
        sb.AppendLine();
        sb.AppendLine("## Recent Log Entries (errors/warnings highlighted):");
        
        foreach (var log in request.Logs.Take(50))
        {
            sb.AppendLine($"[{log.Service}] {log.Timestamp} [{log.Level}] {log.Message}");
        }
        
        sb.AppendLine();
        sb.AppendLine("""
            Respond with this JSON structure:
            {
              "health_status": "healthy|warning|critical",
              "summary": "Brief overall status summary in Persian",
              "issues": [
                {
                  "severity": "info|low|medium|high|critical",
                  "stage": "FindLink|Crawl|StoreToDatabase|Calculate|UpdateMarketplace",
                  "title": "Issue title",
                  "description": "Detailed description",
                  "root_cause": "Identified root cause if known",
                  "suggested_fix": "Recommended action to fix",
                  "affected_items": ["optional list of affected item identifiers"]
                }
              ],
              "recommendations": ["List of actionable recommendations"],
              "metrics": {
                "overall_success_rate": 0.95,
                "crawl_success_rate": 0.98,
                "calculator_success_rate": 0.92,
                "update_success_rate": 0.90,
                "total_errors": 5,
                "total_warnings": 12
              }
            }
            """);

        return MaskSensitiveData(sb.ToString());
    }

    private string BuildServiceAnalysisPrompt(string serviceName, PipelineAnalysisRequest request)
    {
        var sb = new StringBuilder();
        
        sb.AppendLine($"Analyze {serviceName} service runs and logs:");
        sb.AppendLine();
        sb.AppendLine("## Recent Runs:");
        sb.AppendLine(JsonSerializer.Serialize(request.Runs, JsonOptions));
        sb.AppendLine();
        sb.AppendLine("## Log Entries:");
        
        foreach (var log in request.Logs.Take(30))
        {
            sb.AppendLine($"{log.Timestamp} [{log.Level}] {log.Message}");
        }
        
        sb.AppendLine();
        sb.AppendLine("Respond with the same JSON structure as full pipeline analysis.");

        return MaskSensitiveData(sb.ToString());
    }

    private async Task<string> AnalyzeItemTraceAsync(
        string itemId,
        List<ItemTraceStep> steps,
        CancellationToken cancellationToken)
    {
        var stepsJson = JsonSerializer.Serialize(steps.Select(s => new
        {
            Stage = s.Stage.ToString(),
            s.ServiceName,
            s.TimestampUtc,
            Status = s.Status.ToString(),
            s.InputData,
            s.OutputData,
            s.ErrorMessage,
            Duration = s.Duration?.TotalSeconds
        }), JsonOptions);

        var prompt = $"""
            Analyze this item's journey through the VWare pipeline (5 stages: FindLink → Crawl → Store → Calculate → Update):

            Item identifier: {itemId}
            Steps found: {steps.Count}/5
            Failed steps: {steps.Count(s => s.Status == ItemStepStatus.Failed)}
            Skipped steps: {steps.Count(s => s.Status == ItemStepStatus.Skipped)}

            Step details:
            {stepsJson}

            Provide a brief analysis (2-3 sentences) in Persian:
            1. What happened to this item in the pipeline?
            2. If failed or skipped, explain why and at which stage.
            3. Suggest a fix if there is a problem.
            """;

        try
        {
            return await _gapGpt.SendChatAsync(
                MaskSensitiveData(prompt),
                model: _options.AiModel,
                temperature: 0.3,
                maxTokens: 256,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get AI analysis for item trace");
            return "تحلیل هوش مصنوعی در دسترس نیست.";
        }
    }

    #endregion

    #region Private Methods - Parsing & Mapping

    private static AiAnalysisResponse ParseAiResponse(string response)
    {
        try
        {
            return JsonSerializer.Deserialize<AiAnalysisResponse>(response, JsonOptions) 
                   ?? new AiAnalysisResponse();
        }
        catch
        {
            // Try to extract JSON from markdown code block
            var jsonMatch = Regex.Match(response, @"```json\s*([\s\S]*?)\s*```");
            if (jsonMatch.Success)
            {
                return JsonSerializer.Deserialize<AiAnalysisResponse>(jsonMatch.Groups[1].Value, JsonOptions)
                       ?? new AiAnalysisResponse();
            }
            
            return new AiAnalysisResponse
            {
                Summary = response
            };
        }
    }

    private static PipelineHealthStatus ParseHealthStatus(string status)
    {
        return status.ToLowerInvariant() switch
        {
            "healthy" => PipelineHealthStatus.Healthy,
            "warning" => PipelineHealthStatus.Warning,
            "critical" => PipelineHealthStatus.Critical,
            _ => PipelineHealthStatus.Unknown
        };
    }

    private static PipelineIssue MapIssue(AiIssue ai)
    {
        return new PipelineIssue
        {
            IssueId = Guid.NewGuid().ToString("N")[..8],
            Severity = Enum.TryParse<IssueSeverity>(ai.Severity, true, out var s) ? s : IssueSeverity.Info,
            AffectedStage = Enum.TryParse<PipelineStage>(ai.Stage, true, out var st) ? st : PipelineStage.Crawl,
            Title = ai.Title,
            Description = ai.Description,
            RootCause = ai.RootCause,
            AffectedItems = ai.AffectedItems ?? [],
            SuggestedFix = ai.SuggestedFix
        };
    }

    private static PipelineMetrics MapMetrics(AiMetrics? ai)
    {
        if (ai == null) return new PipelineMetrics();

        return new PipelineMetrics
        {
            OverallSuccessRate = ai.OverallSuccessRate,
            CrawlSuccessRate = ai.CrawlSuccessRate,
            CalculatorSuccessRate = ai.CalculatorSuccessRate,
            UpdateSuccessRate = ai.UpdateSuccessRate,
            TotalErrors = ai.TotalErrors,
            TotalWarnings = ai.TotalWarnings
        };
    }

    private static PipelineHealthStatus DetermineServiceHealth<T>(IEnumerable<T> runs) where T : class
    {
        var runList = runs.ToList();
        if (!runList.Any()) return PipelineHealthStatus.Unknown;

        var failureRate = runList switch
        {
            List<CrawlerRun> cr => (double)cr.Count(r => r.Status == CrawlerRunStatus.Failed) / cr.Count,
            List<CalculatorRun> calcr => (double)calcr.Count(r => r.Status == CalculatorRunStatus.Failed) / calcr.Count,
            _ => 0
        };

        return failureRate switch
        {
            >= 0.5 => PipelineHealthStatus.Critical,
            >= 0.2 => PipelineHealthStatus.Warning,
            _ => PipelineHealthStatus.Healthy
        };
    }

    #endregion

    #region Private Methods - Persistence & Security

    private async Task PersistAnalysisResultAsync(PipelineAnalysisResult result)
    {
        try
        {
            var dir = _options.AnalysisHistoryPath;
            Directory.CreateDirectory(dir);

            var fileName = $"analysis-{result.AnalyzedAtUtc:yyyyMMdd-HHmmss}-{result.AnalysisId}.json";
            var filePath = Path.Combine(dir, fileName);

            var json = JsonSerializer.Serialize(result, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNameCaseInsensitive = true
            });

            await File.WriteAllTextAsync(filePath, json);

            _logger.LogDebug("Persisted analysis result to {Path}", filePath);

            // Cleanup old files (keep last 100)
            var oldFiles = Directory.GetFiles(dir, "analysis-*.json")
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                .Skip(100);

            foreach (var oldFile in oldFiles)
            {
                try { File.Delete(oldFile); }
                catch { /* ignore cleanup errors */ }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist analysis result");
        }
    }

    [GeneratedRegex(@"sk-[\w]+")]
    private static partial Regex ApiKeyRegex();

    [GeneratedRegex(@"eyJ[\w\.\-]+")]
    private static partial Regex JwtTokenRegex();

    [GeneratedRegex(@"09\d{9}")]
    private static partial Regex PhoneNumberRegex();

    [GeneratedRegex(@"Server=[\w\.\-]+;[^""]*")]
    private static partial Regex ConnectionStringRegex();

    private static string MaskSensitiveData(string input)
    {
        input = ApiKeyRegex().Replace(input, "sk-***");
        input = JwtTokenRegex().Replace(input, "[JWT_TOKEN]");
        input = PhoneNumberRegex().Replace(input, m => m.Value[..4] + "***" + m.Value[7..]);
        input = ConnectionStringRegex().Replace(input, "[CONNECTION_STRING]");
        return input;
    }

    #endregion
}
