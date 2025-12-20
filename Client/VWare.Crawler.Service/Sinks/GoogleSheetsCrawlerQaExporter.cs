using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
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
        private long _qaRowsAttempted;
        private long _qaRowsWrittenOk;
        private long _qaRowsFailed;
        private bool _sampleSuccessLogged;
        private bool _sampleFailureLogged;

        public GoogleSheetsCrawlerQaExporter(
            IOptions<CrawlersQaOptions> options,
            CrawlerServiceSettings settings,
            ILogger<GoogleSheetsCrawlerQaExporter> logger)
        {
            _options = options.Value ?? new CrawlersQaOptions();
            _retryOptions = settings.RetryPolicy ?? new RetryPolicyOptions();
            _logger = logger;

            if (_options.ClearBeforeWrite)
            {
                _logger.LogWarning("CrawlersQA.ClearBeforeWrite is ignored; header append mode is enforced.");
                _options.ClearBeforeWrite = false;
            }
        }

        public async Task BeginRunAsync(CrawlRequest request, CancellationToken cancellationToken)
        {
            if (!IsEnabled || !TryEnsureService())
            {
                return;
            }

            ResetRunState();
            await ExecuteWithRetryAsync(
                ct => EnsureCrawlersQaHeadersAsync(ct),
                cancellationToken);
        }

        public async Task WriteCrawlersQaRowAsync(CrawlersQaRecord record, CancellationToken cancellationToken)
        {
            if (!IsEnabled || !TryEnsureService())
            {
                return;
            }

            await ExecuteWithRetryAsync(
                ct => EnsureCrawlersQaHeadersAsync(ct),
                cancellationToken);

            if (!TryRegisterRow(record, out var dedupeKey))
            {
                _logger.LogDebug("Crawler QA export skipped duplicate row. Key={Key}", dedupeKey);
                return;
            }

            Interlocked.Increment(ref _qaRowsAttempted);
            await _writeLock.WaitAsync(cancellationToken);
            try
            {
                var finalRecord = string.IsNullOrWhiteSpace(record.QaWrite)
                    ? record with { QaWrite = "OK" }
                    : record;
                var values = BuildRowValues(finalRecord);

                await ExecuteWithRetryAsync(
                    ct => AppendRowAsync(values, ct),
                    cancellationToken);

                Interlocked.Increment(ref _qaRowsWrittenOk);
                LogSampleRow(finalRecord);
            }
            catch
            {
                Interlocked.Increment(ref _qaRowsFailed);
                throw;
            }
            finally
            {
                _writeLock.Release();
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

            await ExecuteWithRetryAsync(
                ct => EnsureCrawlersQaHeadersAsync(ct),
                cancellationToken);

            foreach (var row in rows)
            {
                var record = MapLegacyRow(row);
                await WriteCrawlersQaRowAsync(record, cancellationToken);
            }
        }

        public Task EndRunAsync(CrawlRunSummary summary, CancellationToken cancellationToken)
        {
            if (!IsEnabled)
            {
                return Task.CompletedTask;
            }

            var attempted = Interlocked.Read(ref _qaRowsAttempted);
            var writtenOk = Interlocked.Read(ref _qaRowsWrittenOk);
            var failed = Interlocked.Read(ref _qaRowsFailed);
            _logger.LogInformation(
                "Crawler QA export completed. QaRowsAttempted={Attempted} QaRowsWrittenOk={WrittenOk} QaRowsFailed={Failed} SummaryTotalPages={TotalPages} SummarySuccess={Success} SummaryFailed={SummaryFailed}.",
                attempted,
                writtenOk,
                failed,
                summary.TotalPages,
                summary.SuccessCount,
                summary.FailureCount);

            if (writtenOk + failed != attempted)
            {
                _logger.LogError(
                    "Crawler QA export counter mismatch. QaRowsAttempted={Attempted} QaRowsWrittenOk={WrittenOk} QaRowsFailed={Failed}.",
                    attempted,
                    writtenOk,
                    failed);
            }

            return Task.CompletedTask;
        }

        private void ResetRunState()
        {
            _dedupeKeys.Clear();
            Interlocked.Exchange(ref _qaRowsAttempted, 0);
            Interlocked.Exchange(ref _qaRowsWrittenOk, 0);
            Interlocked.Exchange(ref _qaRowsFailed, 0);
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

            return timestamp.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        }

        private static string FormatLegacyTimestamp(DateTimeOffset? timestamp)
        {
            if (!timestamp.HasValue || timestamp.Value == default)
            {
                return string.Empty;
            }

            return timestamp.Value.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture);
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
