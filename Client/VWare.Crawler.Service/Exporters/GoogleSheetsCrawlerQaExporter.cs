using System;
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

namespace VWare.Crawler.Service.Exporters
{
    public sealed class GoogleSheetsCrawlerQaExporter : ICrawlerQaExporter
    {
        private const string ApplicationName = "VWare.Crawler.Service";
        private static readonly IList<IList<object>> HeaderRow =
            new List<IList<object>>
            {
                new List<object>
                {
                    "SupplierName",
                    "Link",
                    "Color",
                    "Warranty",
                    "PriceRaw",
                    "LastCrawledAt",
                    "StatusOrError"
                }
            };

        private readonly CrawlersQaOptions _options;
        private readonly RetryPolicyOptions _retryOptions;
        private readonly ILogger<GoogleSheetsCrawlerQaExporter> _logger;
        private SheetsService? _service;
        private bool _disabled;

        public GoogleSheetsCrawlerQaExporter(
            IOptions<CrawlersQaOptions> options,
            CrawlerServiceSettings settings,
            ILogger<GoogleSheetsCrawlerQaExporter> logger)
        {
            _options = options.Value ?? new CrawlersQaOptions();
            _retryOptions = settings.RetryPolicy ?? new RetryPolicyOptions();
            _logger = logger;

            if (!_options.ClearBeforeWrite)
            {
                _logger.LogWarning("CrawlersQA.ClearBeforeWrite=false is not supported; forcing wipe behavior.");
                _options.ClearBeforeWrite = true;
            }
        }

        public async Task BeginRunAsync(CrawlRequest request, CancellationToken cancellationToken)
        {
            if (!IsEnabled || !TryEnsureService())
            {
                return;
            }

            await ExecuteWithRetryAsync(
                ct => ClearSheetAsync(ct),
                cancellationToken);

            await ExecuteWithRetryAsync(
                ct => WriteHeaderAsync(ct),
                cancellationToken);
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

            var range = $"{_options.SheetName}!A2:G{rows.Count + 1}";
            var valueRange = new ValueRange
            {
                Values = rows.Select(ToValues).ToList()
            };

            await ExecuteWithRetryAsync(
                ct => UpdateValuesAsync(range, valueRange, ct),
                cancellationToken);

            var failures = rows.Count(row => !string.Equals(row.StatusOrError, "OK", StringComparison.OrdinalIgnoreCase));
            _logger.LogInformation(
                "Crawler QA export wrote {RowCount} rows ({FailureCount} failures) to {SheetName}.",
                rows.Count,
                failures,
                _options.SheetName);
        }

        public Task EndRunAsync(CrawlRunSummary summary, CancellationToken cancellationToken)
        {
            if (!IsEnabled)
            {
                return Task.CompletedTask;
            }

            _logger.LogInformation(
                "Crawler QA export completed. Total={Total} Success={Success} Failed={Failed}.",
                summary.TotalPages,
                summary.SuccessCount,
                summary.FailureCount);
            return Task.CompletedTask;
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
                _logger.LogError("Crawler QA export is enabled but missing required configuration.");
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
                _logger.LogError(ex, "Crawler QA export failed to initialize Google Sheets client.");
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

        private async Task ClearSheetAsync(CancellationToken cancellationToken)
        {
            var range = $"{_options.SheetName}!A2:G";
            var request = _service!.Spreadsheets.Values.Clear(new ClearValuesRequest(), _options.SpreadsheetId, range);
            await request.ExecuteAsync(cancellationToken);
        }

        private async Task WriteHeaderAsync(CancellationToken cancellationToken)
        {
            var range = $"{_options.SheetName}!A1:G1";
            var updateRequest = _service!.Spreadsheets.Values.Update(new ValueRange { Values = HeaderRow }, _options.SpreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;
            await updateRequest.ExecuteAsync(cancellationToken);
        }

        private async Task UpdateValuesAsync(string range, ValueRange values, CancellationToken cancellationToken)
        {
            var updateRequest = _service!.Spreadsheets.Values.Update(values, _options.SpreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;
            await updateRequest.ExecuteAsync(cancellationToken);
        }

        private static IList<object> ToValues(CrawlerQaRow row)
        {
            var price = row.Price.HasValue ? (object)row.Price.Value : string.Empty;
            return new List<object>
            {
                row.SupplierName,
                row.Link,
                row.Color,
                row.Warranty,
                price,
                FormatTimestamp(row.LastCrawledAtUtc),
                row.StatusOrError
            };
        }

        private static string FormatTimestamp(DateTimeOffset timestamp)
        {
            return timestamp.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture);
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
