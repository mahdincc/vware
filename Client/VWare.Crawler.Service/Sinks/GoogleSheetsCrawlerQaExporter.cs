using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Sinks
{
    public sealed class GoogleSheetsCrawlerQaExporter : ICrawlerQaExporter
    {
        private const string ApplicationName = "VWare.Crawler.Service";
        private static readonly IReadOnlyList<string> LegacyHeaders = new[]
        {
            "Snappshop ID",
            "HSIN",
            "SupplierName",
            "Link",
            "Color",
            "Warranty",
            "PriceRaw",
            "LastCrawledAt",
            "StatusOrError"
        };

        private static readonly IReadOnlyList<string> QaHeaders = new[]
        {
            "RecordedAt",
            "CorrelationId",
            "RunId",
            "Environment",
            "Source",
            "Shop",
            "Method",
            "Url",
            "UrlHash",
            "Host",
            "SKU",
            "VariantKey",
            "ColorRequested",
            "WarrantyMonthsRequested",
            "AttemptNo",
            "MaxAttempts",
            "DurationMs",
            "QueuedMs",
            "DelaySeconds",
            "HttpStatus",
            "ErrorCode",
            "ErrorType",
            "ErrorMessageShort",
            "BlockedHint",
            "Outcome",
            "PriceRaw",
            "PriceCurrency",
            "PriceType",
            "Stock",
            "Title",
            "ParseVersion",
            "DbWrite",
            "DbKey",
            "QaWrite",
            "Notes"
        };

        private readonly CrawlersQaOptions _options;
        private readonly RetryPolicyOptions _retryOptions;
        private readonly ILogger<GoogleSheetsCrawlerQaExporter> _logger;
        private SheetsService? _service;
        private bool _disabled;
        private bool _headersEnsured;
        private readonly SemaphoreSlim _headerLock = new(1, 1);
        private readonly SemaphoreSlim _writeLock = new(1, 1);
        private readonly ConcurrentDictionary<string, byte> _dedupeKeys = new(StringComparer.Ordinal);
        private Channel<CrawlersQaRecord>? _queue;
        private CancellationTokenSource? _queueCts;
        private Task? _queueProcessor;
        private string? _currentRunId;
        private readonly object _spillLock = new();
        private StreamWriter? _spillWriter;
        private string? _spillFilePath;
        private DateTimeOffset _lastHeartbeat = DateTimeOffset.MinValue;
        private long _rowsSinceHeartbeat;
        private long _qaRowsAttempted;
        private long _qaRowsWrittenOk;
        private long _qaRowsFailed;
        private long _qaRowsSpilled;
        private long _qaBatchesSent;
        private long _totalBatchRows;
        private long _pendingRecords;
        private long _lastBatchLatencyMs;
        private long _currentWriteDelayMs;
        private long _lastWriteTicks;
        private bool _sampleSuccessLogged;
        private bool _sampleFailureLogged;
        private int _consecutiveBatchFailures;

        public GoogleSheetsCrawlerQaExporter(
            IOptions<CrawlersQaOptions> options,
            CrawlerServiceSettings settings,
            ILogger<GoogleSheetsCrawlerQaExporter> logger)
        {
            _options = options.Value ?? new CrawlersQaOptions();
            _retryOptions = settings.RetryPolicy ?? new RetryPolicyOptions();
            _logger = logger;
        }

        public async Task BeginRunAsync(CrawlRequest request, CancellationToken cancellationToken)
        {
            if (!IsEnabled || !TryEnsureService())
            {
                return;
            }

            _currentRunId = string.IsNullOrWhiteSpace(request.RunId)
                ? Guid.NewGuid().ToString("N")
                : request.RunId;

            await StopQueueProcessorAsync();
            ResetRunState();

            try
            {
                await ExecuteWithRetryAsync(
                    ct => EnsureCrawlersQaHeadersAsync(ct),
                    cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Crawler QA export failed to connect to Google Sheets; QA mode disabled for this run.");
                _disabled = true;
                return;
            }

            if (_options.ClearBeforeWrite)
            {
                try
                {
                    await ExecuteWithRetryAsync(
                        ct => ClearDataRowsAsync(ct),
                        cancellationToken);
                    _logger.LogInformation("CrawlersQA sheet cleared (headers preserved).");
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Crawler QA export failed to clear sheet; QA mode disabled for this run.");
                    _disabled = true;
                    return;
                }
            }

            if (_options.BatchingEnabled)
            {
                var queueCapacity = Math.Max(1, _options.MaxQueueSize);
                _queue = Channel.CreateBounded<CrawlersQaRecord>(new BoundedChannelOptions(queueCapacity)
                {
                    SingleReader = true,
                    SingleWriter = false,
                    FullMode = BoundedChannelFullMode.Wait
                });

                _queueCts = new CancellationTokenSource();
                _queueProcessor = Task.Run(() => ProcessQueueAsync(_queue.Reader, _queueCts.Token));
            }
            else
            {
                _queue = null;
                _queueProcessor = null;
                _queueCts?.Dispose();
                _queueCts = null;
            }
        }

        public async Task WriteCrawlersQaRowAsync(CrawlersQaRecord record, CancellationToken cancellationToken)
        {
            if (!IsEnabled || !TryEnsureService())
            {
                return;
            }

            try
            {
                await ExecuteWithRetryAsync(
                    ct => EnsureCrawlersQaHeadersAsync(ct),
                    cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Crawler QA export failed to connect to Google Sheets; QA mode disabled for this run.");
                _disabled = true;
                return;
            }

            var finalRecord = string.IsNullOrWhiteSpace(record.QaWrite)
                ? record with { QaWrite = "OK" }
                : record;

            if (!TryRegisterRow(finalRecord, out var dedupeKey))
            {
                _logger.LogDebug("Crawler QA export skipped duplicate row. Key={Key}", dedupeKey);
                return;
            }

            Interlocked.Increment(ref _qaRowsAttempted);

            if (!_options.BatchingEnabled || _queue == null)
            {
                await WriteImmediateAsync(finalRecord, cancellationToken);
                return;
            }

            if (!await TryEnqueueRecordAsync(finalRecord, cancellationToken))
            {
                SpillRecord(finalRecord);
            }
        }

        public async Task WriteRowsAsync(IReadOnlyList<CrawlerQaRow> rows, CancellationToken cancellationToken)
        {
            if (!IsEnabled || !TryEnsureService())
            {
                return;
            }

            if (rows.Count == 0)
            {
                _logger.LogInformation("Crawler QA export: no rows to write.");
                return;
            }

            try
            {
                await ExecuteWithRetryAsync(
                    ct => EnsureCrawlersQaHeadersAsync(ct),
                    cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Crawler QA export failed to connect to Google Sheets; QA mode disabled for this run.");
                _disabled = true;
                return;
            }

            foreach (var row in rows)
            {
                var record = MapLegacyRow(row);
                await WriteCrawlersQaRowAsync(record, cancellationToken);
            }
        }

        private async Task WriteImmediateAsync(CrawlersQaRecord record, CancellationToken cancellationToken)
        {
            await _writeLock.WaitAsync(cancellationToken);
            try
            {
                var row = BuildRowValues(record);
                await ExecuteWithRetryAsync(
                    ct => AppendRowAsync(row, ct),
                    cancellationToken);
                Interlocked.Increment(ref _qaRowsWrittenOk);
                LogSampleRow(record);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref _qaRowsFailed);
                throw;
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _qaRowsFailed);
                LogSampleRow(record);
                _logger.LogWarning(ex, "Crawler QA export failed to write row; QA mode disabled for this run.");
                _disabled = true;
                // Don't throw - just disable QA and continue crawling
            }
            finally
            {
                _writeLock.Release();
            }
        }

        private async Task<bool> TryEnqueueRecordAsync(CrawlersQaRecord record, CancellationToken cancellationToken)
        {
            var queue = _queue;
            if (queue == null)
            {
                return false;
            }

            Interlocked.Increment(ref _pendingRecords);
            var writer = queue.Writer;
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (_options.ProducerWaitTimeoutMs > 0)
            {
                linkedCts.CancelAfter(_options.ProducerWaitTimeoutMs);
            }

            var enqueued = false;
            try
            {
                await writer.WriteAsync(record, linkedCts.Token);
                enqueued = true;
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (ChannelClosedException)
            {
                return false;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (!enqueued)
                {
                    Interlocked.Decrement(ref _pendingRecords);
                }
            }
        }

        private void SpillRecord(CrawlersQaRecord record)
        {
            try
            {
                var writer = EnsureSpillWriter();
                var json = JsonSerializer.Serialize(record);
                lock (_spillLock)
                {
                    writer.WriteLine(json);
                    writer.Flush();
                }

                Interlocked.Increment(ref _qaRowsSpilled);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Crawler QA export spill failed for run {RunId}.", _currentRunId);
            }
        }

        private StreamWriter EnsureSpillWriter()
        {
            if (_spillWriter != null)
            {
                return _spillWriter;
            }

            lock (_spillLock)
            {
                if (_spillWriter != null)
                {
                    return _spillWriter;
                }

                var basePath = string.IsNullOrWhiteSpace(_options.SpillPath)
                    ? "logs/qa-spill"
                    : _options.SpillPath;
                Directory.CreateDirectory(basePath);

                var fileName = $"{(_currentRunId ?? Guid.NewGuid().ToString("N"))}-{DateTime.UtcNow:yyyyMMddHHmmssfff}.jsonl";
                _spillFilePath = Path.Combine(basePath, fileName);
                _spillWriter = new StreamWriter(new FileStream(_spillFilePath, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    AutoFlush = false
                };
                _logger.LogWarning("Crawler QA export is spilling rows to {Path}.", _spillFilePath);
                return _spillWriter;
            }
        }

        private async Task ProcessQueueAsync(ChannelReader<CrawlersQaRecord> reader, CancellationToken cancellationToken)
        {
            try
            {
                while (await reader.WaitToReadAsync(cancellationToken))
                {
                    if (!reader.TryRead(out var firstRecord))
                    {
                        continue;
                    }

                    var batch = new List<CrawlersQaRecord>(Math.Max(1, _options.BatchSize))
                    {
                        firstRecord
                    };

                    var flushInterval = _options.FlushIntervalMs > 0
                        ? TimeSpan.FromMilliseconds(_options.FlushIntervalMs)
                        : Timeout.InfiniteTimeSpan;
                    var batchDeadline = flushInterval == Timeout.InfiniteTimeSpan
                        ? DateTimeOffset.MaxValue
                        : DateTimeOffset.UtcNow + flushInterval;

                    while (batch.Count < Math.Max(1, _options.BatchSize))
                    {
                        var hasMore = flushInterval == Timeout.InfiniteTimeSpan
                            ? await reader.WaitToReadAsync(cancellationToken)
                            : await WaitToReadWithTimeoutAsync(reader, batchDeadline - DateTimeOffset.UtcNow, cancellationToken);

                        if (!hasMore)
                        {
                            break;
                        }

                        while (batch.Count < _options.BatchSize && reader.TryRead(out var record))
                        {
                            batch.Add(record);
                        }
                    }

                    await FlushBatchAsync(batch, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export worker terminated unexpectedly.");
            }
        }

        private static async Task<bool> WaitToReadWithTimeoutAsync(
            ChannelReader<CrawlersQaRecord> reader,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            if (timeout <= TimeSpan.Zero)
            {
                return false;
            }

            var waitTask = reader.WaitToReadAsync(cancellationToken).AsTask();
            var delayTask = Task.Delay(timeout, cancellationToken);
            var completed = await Task.WhenAny(waitTask, delayTask);
            if (completed != waitTask)
            {
                return false;
            }

            return await waitTask;
        }

        private async Task FlushBatchAsync(IReadOnlyList<CrawlersQaRecord> records, CancellationToken cancellationToken)
        {
            if (records.Count == 0)
            {
                return;
            }

            var rows = new List<IList<object>>(records.Count);
            foreach (var record in records)
            {
                rows.Add(BuildRowValues(record));
            }

            var delayMs = await EnforceRateLimitAsync(cancellationToken);
            Interlocked.Exchange(ref _currentWriteDelayMs, delayMs);
            var stopwatch = Stopwatch.StartNew();

            try
            {
                await SendBatchWithRetryAsync(rows, cancellationToken);
                Interlocked.Add(ref _qaRowsWrittenOk, records.Count);
                Interlocked.Exchange(ref _consecutiveBatchFailures, 0);
                LogSampleRow(records[0]);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Interlocked.Add(ref _qaRowsFailed, records.Count);
                var failures = Interlocked.Increment(ref _consecutiveBatchFailures);

                if (failures >= 3)
                {
                    _logger.LogWarning(ex, "Crawler QA export batch write failed {Count} consecutive times; QA mode disabled for this run.", failures);
                    _disabled = true;
                }
                else
                {
                    _logger.LogWarning(ex, "Crawler QA export batch write failed ({Count}/3 consecutive failures).", failures);
                }
                LogSampleRow(records[0]);
            }
            finally
            {
                stopwatch.Stop();
                Interlocked.Exchange(ref _lastBatchLatencyMs, stopwatch.ElapsedMilliseconds);
                Interlocked.Increment(ref _qaBatchesSent);
                Interlocked.Add(ref _totalBatchRows, records.Count);
                DecrementPending(records.Count);
                Interlocked.Exchange(ref _lastWriteTicks, DateTime.UtcNow.Ticks);
                LogHeartbeatIfDue(records.Count);
            }
        }

        private async Task SendBatchWithRetryAsync(IList<IList<object>> rows, CancellationToken cancellationToken)
        {
            var attempts = Math.Max(1, _retryOptions.MaxAttempts);
            var baseDelay = Math.Max(0, _retryOptions.BaseDelayMs);
            var maxDelay = Math.Max(baseDelay, _retryOptions.MaxDelayMs);
            var jitter = Math.Max(0, _retryOptions.JitterMs);
            var delayMs = baseDelay;
            Exception? lastException = null;

            for (var attempt = 1; attempt <= attempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await SendBatchAsync(rows, cancellationToken);
                    return;
                }
                catch (GoogleApiException ex) when (attempt < attempts && IsRetryable(ex))
                {
                    lastException = ex;
                    var retryDelay = ParseRetryAfter(ex) ?? TimeSpan.FromMilliseconds(Math.Min(maxDelay, delayMs));
                    if (jitter > 0)
                    {
                        retryDelay += TimeSpan.FromMilliseconds(Random.Shared.Next(jitter + 1));
                    }

                    _logger.LogWarning(
                        ex,
                        "Crawler QA export batch retry {Attempt}/{Attempts} after {Delay}ms (status={Status}).",
                        attempt,
                        attempts,
                        retryDelay.TotalMilliseconds,
                        ex.HttpStatusCode);
                    await Task.Delay(retryDelay, cancellationToken);
                    delayMs = Math.Min(maxDelay, Math.Max(delayMs * 2, baseDelay));
                    continue;
                }
                catch (Exception ex) when (attempt < attempts && IsTransient(ex))
                {
                    lastException = ex;
                    var retryDelayMs = Math.Min(maxDelay, Math.Max(baseDelay, delayMs));
                    if (jitter > 0)
                    {
                        retryDelayMs += Random.Shared.Next(jitter + 1);
                    }

                    var retryDelay = TimeSpan.FromMilliseconds(retryDelayMs);
                    _logger.LogWarning(
                        ex,
                        "Crawler QA export batch retry {Attempt}/{Attempts} after {Delay}ms.",
                        attempt,
                        attempts,
                        retryDelay.TotalMilliseconds);
                    await Task.Delay(retryDelay, cancellationToken);
                    delayMs = Math.Min(maxDelay, Math.Max(delayMs * 2, baseDelay));
                    continue;
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    break;
                }
            }

            if (lastException != null)
            {
                throw lastException;
            }
        }

        private static bool IsRetryable(GoogleApiException ex)
        {
            var status = ex.HttpStatusCode;
            if (status == HttpStatusCode.TooManyRequests)
            {
                return true;
            }

            var code = (int?)status;
            return code.HasValue && code.Value >= 500 && code.Value <= 599;
        }

        private static TimeSpan? ParseRetryAfter(GoogleApiException ex)
        {
            var entries = GetHeaderEntries(ex);
            if (entries == null)
            {
                return null;
            }

            foreach (var header in entries)
            {
                if (!string.Equals(header.Key, "Retry-After", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var value in header.Value ?? Array.Empty<string>())
                {
                    if (int.TryParse(value, out var seconds))
                    {
                        return TimeSpan.FromSeconds(seconds);
                    }

                    if (DateTimeOffset.TryParse(value, out var timestamp))
                    {
                        var delta = timestamp - DateTimeOffset.UtcNow;
                        return delta > TimeSpan.Zero ? delta : TimeSpan.Zero;
                    }
                }
            }

            return null;
        }

        private static IEnumerable<KeyValuePair<string, IEnumerable<string>>>? GetHeaderEntries(GoogleApiException ex)
        {
            var type = ex.GetType();
            var headersProp = type.GetProperty("ResponseHeaders") ?? type.GetProperty("Headers");
            if (headersProp?.GetValue(ex) is IEnumerable<KeyValuePair<string, IEnumerable<string>>> entries)
            {
                return entries;
            }

            if (headersProp?.GetValue(ex) is HttpResponseHeaders httpHeaders)
            {
                return httpHeaders;
            }

            return null;
        }

        private void DecrementPending(int count)
        {
            if (count <= 0)
            {
                return;
            }

            var remaining = Interlocked.Add(ref _pendingRecords, -count);
            if (remaining < 0)
            {
                Interlocked.Exchange(ref _pendingRecords, 0);
            }
        }

        private void LogHeartbeatIfDue(int batchRows)
        {
            if (_options.HeartbeatIntervalSeconds <= 0)
            {
                return;
            }

            _rowsSinceHeartbeat += batchRows;
            var now = DateTimeOffset.UtcNow;
            if (_lastHeartbeat == DateTimeOffset.MinValue)
            {
                _lastHeartbeat = now;
                return;
            }

            var interval = TimeSpan.FromSeconds(Math.Max(1, _options.HeartbeatIntervalSeconds));
            if (now - _lastHeartbeat < interval)
            {
                return;
            }

            var pending = Volatile.Read(ref _pendingRecords);
            var throughput = _rowsSinceHeartbeat / Math.Max(interval.TotalSeconds, 1);
            _logger.LogInformation(
                "Crawler QA heartbeat queued={Queued} pending={Pending} throughput={Throughput:F1}/s",
                Interlocked.Read(ref _qaRowsAttempted),
                pending,
                throughput);
            _rowsSinceHeartbeat = 0;
            _lastHeartbeat = now;
        }

        private async Task StopQueueProcessorAsync()
        {
            if (_queue == null)
            {
                return;
            }

            _queue.Writer.TryComplete();

            var processorTask = _queueProcessor;
            if (processorTask == null)
            {
                _queue = null;
                _queueProcessor = null;
                _queueCts?.Dispose();
                _queueCts = null;
                return;
            }

            var completedWithinTimeout = await Task.WhenAny(
                    processorTask,
                    Task.Delay(TimeSpan.FromSeconds(60))) ==
                processorTask;

            if (!completedWithinTimeout)
            {
                _logger.LogWarning("QA exporter drain timeout; forcing cancel.");
                _queueCts?.Cancel();
            }

            try
            {
                await processorTask;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export worker failed to stop.");
            }

            _queue = null;
            _queueProcessor = null;
            _queueCts?.Dispose();
            _queueCts = null;
        }

        private async Task<long> EnforceRateLimitAsync(CancellationToken cancellationToken)
        {
            var minDelay = Math.Max(0, _options.MinDelayBetweenWritesMs);
            if (minDelay == 0)
            {
                return 0;
            }

            var requiredTicks = TimeSpan.FromMilliseconds(minDelay).Ticks;
            var previousTicks = Interlocked.Read(ref _lastWriteTicks);
            if (previousTicks <= 0)
            {
                return 0;
            }

            var nowTicks = DateTime.UtcNow.Ticks;
            var elapsedTicks = nowTicks - previousTicks;
            if (elapsedTicks >= requiredTicks)
            {
                return 0;
            }

            var delay = TimeSpan.FromTicks(requiredTicks - elapsedTicks);
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken);
            }

            return (long)delay.TotalMilliseconds;
        }

        private async Task SendBatchAsync(IList<IList<object>> rows, CancellationToken cancellationToken)
        {
            var range = $"{_options.SheetName}!A1";
            var valueRange = new ValueRange
            {
                Values = rows
            };

            var request = _service!.Spreadsheets.Values.Append(valueRange, _options.SpreadsheetId, range);
            request.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.RAW;
            request.InsertDataOption = SpreadsheetsResource.ValuesResource.AppendRequest.InsertDataOptionEnum.INSERTROWS;
            await request.ExecuteAsync(cancellationToken);
        }

        public async Task EndRunAsync(CrawlRunSummary summary, CancellationToken cancellationToken)
        {
            if (!IsEnabled)
            {
                return;
            }

            if (_options.BatchingEnabled)
            {
                await StopQueueProcessorAsync();
            }

            CloseSpillWriter();

            var attempted = Interlocked.Read(ref _qaRowsAttempted);
            var writtenOk = Interlocked.Read(ref _qaRowsWrittenOk);
            var failed = Interlocked.Read(ref _qaRowsFailed);
            var spilled = Interlocked.Read(ref _qaRowsSpilled);
            var batches = Interlocked.Read(ref _qaBatchesSent);
            var totalRows = Interlocked.Read(ref _totalBatchRows);
            var pending = Volatile.Read(ref _pendingRecords);
            var averageBatchSize = batches == 0 ? 0d : (double)totalRows / batches;

            _logger.LogInformation(
                "Crawler QA export completed. QaRowsAttempted={Attempted} QaRowsWrittenOk={WrittenOk} QaRowsFailed={Failed} QaRowsSpilled={Spilled} QaPending={Pending} QaBatchesSent={Batches} AverageBatchSize={AverageBatchSize:F1} LastBatchLatencyMs={LastBatchLatencyMs} CurrentWriteDelayMs={CurrentWriteDelayMs} SummaryTotalPages={TotalPages} SummarySuccess={Success} SummaryFailed={SummaryFailed}.",
                attempted,
                writtenOk,
                failed,
                spilled,
                pending,
                batches,
                averageBatchSize,
                Interlocked.Read(ref _lastBatchLatencyMs),
                Interlocked.Read(ref _currentWriteDelayMs),
                summary.TotalPages,
                summary.SuccessCount,
                summary.FailureCount);

            var totalAccounted = writtenOk + failed + spilled;
            if (totalAccounted != attempted)
            {
                _logger.LogError(
                    "Crawler QA export counter mismatch. Accounted={Accounted} Attempted={Attempted}.",
                    totalAccounted,
                    attempted);
            }
        }

        private void ResetRunState()
        {
            _dedupeKeys.Clear();
            CloseSpillWriter();
            Interlocked.Exchange(ref _qaRowsAttempted, 0);
            Interlocked.Exchange(ref _qaRowsWrittenOk, 0);
            Interlocked.Exchange(ref _qaRowsFailed, 0);
            Interlocked.Exchange(ref _qaRowsSpilled, 0);
            Interlocked.Exchange(ref _qaBatchesSent, 0);
            Interlocked.Exchange(ref _totalBatchRows, 0);
            Interlocked.Exchange(ref _pendingRecords, 0);
            Interlocked.Exchange(ref _lastBatchLatencyMs, 0);
            Interlocked.Exchange(ref _currentWriteDelayMs, 0);
            Interlocked.Exchange(ref _consecutiveBatchFailures, 0);
            _disabled = false; // Reset disabled flag for new run
            _headersEnsured = false; // Re-check headers on new run
            Interlocked.Exchange(ref _lastWriteTicks, 0);
            _lastHeartbeat = DateTimeOffset.UtcNow;
            _rowsSinceHeartbeat = 0;
            _sampleSuccessLogged = false;
            _sampleFailureLogged = false;
        }

        private void CloseSpillWriter()
        {
            lock (_spillLock)
            {
                if (_spillWriter == null)
                {
                    return;
                }

                try
                {
                    _spillWriter.Flush();
                }
                catch
                {
                }

                _spillWriter.Dispose();
                _spillWriter = null;
                _spillFilePath = null;
            }
        }

        private bool TryRegisterRow(CrawlersQaRecord record, out string? dedupeKey)
        {
            dedupeKey = BuildDedupeKey(record);
            if (string.IsNullOrWhiteSpace(dedupeKey))
            {
                return true;
            }

            return _dedupeKeys.TryAdd(dedupeKey, 0);
        }

        private static string? BuildDedupeKey(CrawlersQaRecord record)
        {
            if (string.IsNullOrWhiteSpace(record.RunId) ||
                string.IsNullOrWhiteSpace(record.CorrelationId) ||
                string.IsNullOrWhiteSpace(record.Shop) ||
                string.IsNullOrWhiteSpace(record.UrlHash) ||
                !record.AttemptNo.HasValue)
            {
                return null;
            }

            return string.Join(
                "|",
                record.RunId.Trim(),
                record.CorrelationId.Trim(),
                record.Shop.Trim(),
                record.UrlHash.Trim(),
                record.AttemptNo.Value.ToString(CultureInfo.InvariantCulture));
        }

        private bool IsEnabled => _options.Enabled && !_disabled;

        private bool TryEnsureService()
        {
            if (_service != null)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(_options.SpreadsheetId) ||
                string.IsNullOrWhiteSpace(_options.SheetName) ||
                string.IsNullOrWhiteSpace(_options.CredentialJsonPath))
            {
                _logger.LogWarning("Crawler QA export is enabled but missing required configuration; QA writes disabled.");
                _disabled = true;
                return false;
            }

            try
            {
                _service = CreateSheetsService(_options.CredentialJsonPath);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Crawler QA export failed to initialize Google Sheets client; QA writes disabled.");
                _disabled = true;
                return false;
            }
        }

        private static SheetsService CreateSheetsService(string credentialPath)
        {
            var normalizedPath = credentialPath.Replace('/', Path.DirectorySeparatorChar);
            var absolutePath = Path.IsPathRooted(normalizedPath)
                ? normalizedPath
                : Path.Combine(AppContext.BaseDirectory, normalizedPath);

            if (!File.Exists(absolutePath))
            {
                throw new FileNotFoundException($"Google Sheets credentials file not found: {absolutePath}");
            }

            using var stream = new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var credential = GoogleCredential.FromStream(stream)
                .CreateScoped(SheetsService.Scope.Spreadsheets);

            var service = new SheetsService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName
            });

            service.HttpClient.Timeout = TimeSpan.FromSeconds(30);
            return service;
        }

        private async Task EnsureCrawlersQaHeadersAsync(CancellationToken cancellationToken)
        {
            if (_headersEnsured)
            {
                return;
            }

            await _headerLock.WaitAsync(cancellationToken);
            try
            {
                if (_headersEnsured)
                {
                    return;
                }

                var headers = await ReadHeaderRowAsync(cancellationToken);
                var missing = ResolveMissingHeaders(headers);
                if (missing.Count > 0)
                {
                    var lastIndex = GetLastUsedColumnIndex(headers);
                    await AppendHeadersAsync(lastIndex + 1, missing, cancellationToken);
                }

                _headersEnsured = true;
            }
            finally
            {
                _headerLock.Release();
            }
        }

        private async Task ClearDataRowsAsync(CancellationToken cancellationToken)
        {
            // Clear all rows except the header row (row 1)
            // Range A2:ZZ means from row 2 to the end
            var range = $"{_options.SheetName}!A2:ZZ";
            var clearRequest = _service!.Spreadsheets.Values.Clear(
                new Google.Apis.Sheets.v4.Data.ClearValuesRequest(),
                _options.SpreadsheetId,
                range);
            await clearRequest.ExecuteAsync(cancellationToken);
        }

        private async Task<IReadOnlyList<string>> ReadHeaderRowAsync(CancellationToken cancellationToken)
        {
            var range = $"{_options.SheetName}!1:1";
            var request = _service!.Spreadsheets.Values.Get(_options.SpreadsheetId, range);
            var response = await request.ExecuteAsync(cancellationToken);
            if (response.Values == null || response.Values.Count == 0)
            {
                return Array.Empty<string>();
            }

            var row = response.Values[0];
            var headers = new List<string>(row.Count);
            foreach (var value in row)
            {
                headers.Add(value?.ToString() ?? string.Empty);
            }

            return headers;
        }

        private List<string> ResolveMissingHeaders(IReadOnlyList<string> existingHeaders)
        {
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in existingHeaders)
            {
                var normalized = NormalizeHeader(header);
                if (!string.IsNullOrWhiteSpace(normalized))
                {
                    known.Add(normalized);
                }
            }

            var missing = new List<string>();
            foreach (var header in QaHeaders)
            {
                var normalized = NormalizeHeader(header);
                if (!known.Contains(normalized))
                {
                    missing.Add(header);
                }
            }

            return missing;
        }

        private async Task AppendHeadersAsync(int startColumnIndex, IReadOnlyList<string> headers, CancellationToken cancellationToken)
        {
            var endColumnIndex = startColumnIndex + headers.Count - 1;
            var range = $"{_options.SheetName}!{ToColumnName(startColumnIndex)}1:{ToColumnName(endColumnIndex)}1";
            var valueRange = new ValueRange
            {
                Values = new List<IList<object>> { headers.Cast<object>().ToList() }
            };

            var request = _service!.Spreadsheets.Values.Update(valueRange, _options.SpreadsheetId, range);
            request.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;
            await request.ExecuteAsync(cancellationToken);
        }

        private static int GetLastUsedColumnIndex(IReadOnlyList<string> headers)
        {
            for (var i = headers.Count - 1; i >= 0; i--)
            {
                if (!string.IsNullOrWhiteSpace(headers[i]))
                {
                    return i + 1;
                }
            }

            return 0;
        }

        private static string NormalizeHeader(string? header)
        {
            return string.IsNullOrWhiteSpace(header) ? string.Empty : header.Trim();
        }

        private static string ToColumnName(int columnIndex)
        {
            if (columnIndex <= 0)
            {
                return "A";
            }

            var dividend = columnIndex;
            var columnName = string.Empty;
            while (dividend > 0)
            {
                var modulo = (dividend - 1) % 26;
                columnName = (char)('A' + modulo) + columnName;
                dividend = (dividend - modulo) / 26;
            }

            return columnName;
        }

        private async Task AppendRowAsync(IList<object> values, CancellationToken cancellationToken)
        {
            var range = $"{_options.SheetName}!A1";
            var valueRange = new ValueRange
            {
                Values = new List<IList<object>> { values }
            };

            var request = _service!.Spreadsheets.Values.Append(valueRange, _options.SpreadsheetId, range);
            request.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.RAW;
            request.InsertDataOption = SpreadsheetsResource.ValuesResource.AppendRequest.InsertDataOptionEnum.INSERTROWS;
            await request.ExecuteAsync(cancellationToken);
        }

        private IList<object> BuildRowValues(CrawlersQaRecord record)
        {
            var values = new List<object>(LegacyHeaders.Count + QaHeaders.Count)
            {
                record.SnappshopId ?? string.Empty,
                record.Hsin ?? string.Empty,
                record.Shop ?? string.Empty,
                record.Url ?? string.Empty,
                record.ColorRequested ?? string.Empty,
                record.WarrantyMonthsRequested.HasValue
                    ? record.WarrantyMonthsRequested.Value.ToString(CultureInfo.InvariantCulture)
                    : string.Empty,
                record.PriceRaw.HasValue ? record.PriceRaw.Value : string.Empty,
                FormatLegacyTimestamp(record.LastCrawledAtUtc),
                BuildLegacyStatus(record)
            };

            values.AddRange(new object[]
            {
                FormatRecordedAt(record.RecordedAtUtc),
                record.CorrelationId ?? string.Empty,
                record.RunId ?? string.Empty,
                record.Environment ?? string.Empty,
                record.Source ?? string.Empty,
                record.Shop ?? string.Empty,
                record.Method ?? string.Empty,
                record.Url ?? string.Empty,
                record.UrlHash ?? string.Empty,
                record.Host ?? string.Empty,
                record.SKU ?? string.Empty,
                record.VariantKey ?? string.Empty,
                record.ColorRequested ?? string.Empty,
                record.WarrantyMonthsRequested.HasValue
                    ? record.WarrantyMonthsRequested.Value.ToString(CultureInfo.InvariantCulture)
                    : string.Empty,
                record.AttemptNo.HasValue ? record.AttemptNo.Value : string.Empty,
                record.MaxAttempts.HasValue ? record.MaxAttempts.Value : string.Empty,
                record.DurationMs.HasValue ? record.DurationMs.Value : string.Empty,
                record.QueuedMs.HasValue ? record.QueuedMs.Value : string.Empty,
                FormatDelaySeconds(record.DelaySeconds),
                record.HttpStatus.HasValue ? record.HttpStatus.Value : string.Empty,
                record.ErrorCode ?? string.Empty,
                record.ErrorType ?? string.Empty,
                record.ErrorMessageShort ?? string.Empty,
                record.BlockedHint ?? string.Empty,
                record.Outcome ?? string.Empty,
                record.PriceRaw.HasValue ? record.PriceRaw.Value : string.Empty,
                record.PriceCurrency ?? string.Empty,
                record.PriceType ?? string.Empty,
                record.Stock ?? string.Empty,
                record.Title ?? string.Empty,
                record.ParseVersion ?? string.Empty,
                record.DbWrite ?? string.Empty,
                record.DbKey ?? string.Empty,
                record.QaWrite ?? string.Empty,
                record.Notes ?? string.Empty
            });

            return values;
        }

        private static string FormatRecordedAt(DateTimeOffset timestamp)
        {
            if (timestamp == default)
            {
                return string.Empty;
            }

            // Convert UTC to Tehran time (UTC+3:30)
            var tehranTime = ConvertToTehran(timestamp);
            return tehranTime.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        }

        private static DateTime ConvertToTehran(DateTimeOffset utcTimestamp)
        {
            try
            {
                // Try Windows timezone ID first, then IANA
                var tzId = OperatingSystem.IsWindows() ? "Iran Standard Time" : "Asia/Tehran";
                var tehranZone = TimeZoneInfo.FindSystemTimeZoneById(tzId);
                return TimeZoneInfo.ConvertTimeFromUtc(utcTimestamp.UtcDateTime, tehranZone);
            }
            catch
            {
                // Fallback: manual UTC+3:30 offset
                return utcTimestamp.UtcDateTime.AddHours(3).AddMinutes(30);
            }
        }

        private static string FormatLegacyTimestamp(DateTimeOffset? timestamp)
        {
            if (!timestamp.HasValue || timestamp.Value == default)
            {
                return string.Empty;
            }

            // Convert UTC to Tehran time (UTC+3:30) for consistency with RecordedAt
            var tehranTime = ConvertToTehran(timestamp.Value);
            return tehranTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static object FormatDelaySeconds(double? delaySeconds)
        {
            if (!delaySeconds.HasValue || delaySeconds.Value <= 0)
            {
                return string.Empty;
            }

            return delaySeconds.Value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string BuildLegacyStatus(CrawlersQaRecord record)
        {
            var status = record.Outcome switch
            {
                "Success" => "SUCCESS",
                "Skipped" => "SKIPPED",
                _ => "FAILED"
            };

            var detail = record.ErrorMessageShort ?? string.Empty;
            if (string.IsNullOrWhiteSpace(detail))
            {
                detail = record.ErrorCode ?? record.ErrorType ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(detail))
            {
                return status;
            }

            var cleanedDetail = detail.Replace("\r", " ").Replace("\n", " ").Trim();
            if (cleanedDetail.Length > 120)
            {
                cleanedDetail = cleanedDetail[..120];
            }

            return $"{status}: {cleanedDetail}";
        }

        public QaExportStats GetExportStats()
        {
            return new QaExportStats
            {
                RowsExpected = (int)Interlocked.Read(ref _qaRowsAttempted),
                RowsWritten = (int)Interlocked.Read(ref _qaRowsWrittenOk),
                RowsFailed = (int)Interlocked.Read(ref _qaRowsFailed),
                RowsSpilled = (int)Interlocked.Read(ref _qaRowsSpilled)
            };
        }

        private CrawlersQaRecord MapLegacyRow(CrawlerQaRow row)
        {
            var status = row.StatusOrError ?? string.Empty;
            var outcome = status.Contains("OK", StringComparison.OrdinalIgnoreCase) ||
                          status.Contains("SUCCESS", StringComparison.OrdinalIgnoreCase)
                ? "Success"
                : "Failed";

            if (status.Length > 180)
            {
                status = status[..180];
            }

            return new CrawlersQaRecord
            {
                RecordedAtUtc = DateTimeOffset.UtcNow,
                Shop = row.SupplierName ?? string.Empty,
                Url = row.Link ?? string.Empty,
                PriceRaw = row.Price,
                ColorRequested = row.Color ?? string.Empty,
                WarrantyMonthsRequested = int.TryParse(row.Warranty ?? string.Empty, NumberStyles.Integer, CultureInfo.InvariantCulture, out var months)
                    ? months
                    : null,
                Outcome = outcome,
                ErrorMessageShort = status,
                SnappshopId = row.SnappshopId ?? string.Empty,
                Hsin = row.Hsin ?? string.Empty,
                LastCrawledAtUtc = row.LastCrawledAtUtc
            };
        }

        private void LogSampleRow(CrawlersQaRecord record)
        {
            if (string.Equals(record.Outcome, "Success", StringComparison.OrdinalIgnoreCase))
            {
                if (_sampleSuccessLogged)
                {
                    return;
                }

                _sampleSuccessLogged = true;
                _logger.LogInformation("CrawlersQA sample row (success): {Sample}", FormatSampleRow(record));
                return;
            }

            if (string.Equals(record.Outcome, "Failed", StringComparison.OrdinalIgnoreCase))
            {
                if (_sampleFailureLogged)
                {
                    return;
                }

                _sampleFailureLogged = true;
                _logger.LogInformation("CrawlersQA sample row (failure): {Sample}", FormatSampleRow(record));
            }
        }

        private string FormatSampleRow(CrawlersQaRecord record)
        {
            var values = BuildRowValues(record);
            var labels = LegacyHeaders.Concat(QaHeaders).ToList();
            var parts = new List<string>(labels.Count);

            for (var i = 0; i < labels.Count; i++)
            {
                var value = i < values.Count ? values[i]?.ToString() ?? string.Empty : string.Empty;
                parts.Add($"{labels[i]}={value}");
            }

            return string.Join(" | ", parts);
        }

        private async Task ExecuteWithRetryAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
        {
            var attempts = Math.Max(1, _retryOptions.MaxAttempts);
            Exception? lastException = null;

            for (var attempt = 1; attempt <= attempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await action(cancellationToken);
                    return;
                }
                catch (Exception ex) when (attempt < attempts && IsTransient(ex))
                {
                    lastException = ex;
                    var delayMs = CalculateDelay(attempt);
                    _logger.LogWarning(ex, "Crawler QA export retry {Attempt} after {Delay}ms.", attempt, delayMs);
                    if (delayMs > 0)
                    {
                        await Task.Delay(delayMs, cancellationToken);
                    }
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    break;
                }
            }

            if (lastException != null)
            {
                throw lastException;
            }
        }

        private bool IsTransient(Exception ex)
        {
            var root = ex is AggregateException aggregate ? aggregate.GetBaseException() : ex;
            if (root is GoogleApiException apiEx)
            {
                var statusCode = apiEx.HttpStatusCode;
                if (statusCode == HttpStatusCode.RequestTimeout || statusCode == (HttpStatusCode)429)
                {
                    return true;
                }

                if ((int)statusCode >= 500)
                {
                    return true;
                }

                return false;
            }

            return root is HttpRequestException or TaskCanceledException or IOException;
        }

        private int CalculateDelay(int attempt)
        {
            var baseDelay = Math.Max(0, _retryOptions.BaseDelayMs);
            var maxDelay = Math.Max(baseDelay, _retryOptions.MaxDelayMs);
            var jitter = Math.Max(0, _retryOptions.JitterMs);

            var exponential = baseDelay * Math.Pow(2, attempt - 1);
            var delay = Math.Min(maxDelay, (int)exponential);
            if (jitter == 0)
            {
                return delay;
            }

            return delay + Random.Shared.Next(0, jitter + 1);
        }
    }
}
