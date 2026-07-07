using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Models.Zitro;
using Crawler.Providers;
using HtmlAgilityPack;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Serilog;

namespace Crawler.Services.Zitro
{
    public class ZitroCategoryIngestionService
    {
        private static readonly HttpClient HttpClient;
        private readonly ZitroProvider _provider;
        private readonly ILogger _logger = Log.ForContext<ZitroCategoryIngestionService>();

        static ZitroCategoryIngestionService()
        {
            HttpClient = new HttpClient();
            HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
            HttpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        }

        public ZitroCategoryIngestionService(ZitroProvider provider)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public async Task IngestAsync(ZitroCategoryIngestionOptions options, CancellationToken cancellationToken = default)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));

            var categoryUrl = options.CategoryUrl?.Trim();
            if (string.IsNullOrWhiteSpace(categoryUrl))
            {
                throw new ArgumentException("CategoryUrl is required.", nameof(options));
            }

            if (options.WriteToSheet && options.SheetService == null)
            {
                throw new ArgumentException("ZitroSheetService is required when writing to a sheet.", nameof(options));
            }

            var maxPages = options.MaxPages < 1 ? 20 : options.MaxPages;
            var degree = options.DegreeOfParallelism < 1 ? 5 : options.DegreeOfParallelism;
            var sheetService = options.SheetService;

            var productUrls = await CollectProductUrlsAsync(categoryUrl, maxPages, cancellationToken);
            if (productUrls.Count == 0)
            {
                _logger.Information("No product URLs found for category {CategoryUrl}", categoryUrl);
                return;
            }

            using var semaphore = new SemaphoreSlim(degree);
            var tasks = productUrls.Select(url => ProcessWithSemaphoreAsync(url, options.WriteToSheet, sheetService, semaphore, cancellationToken)).ToList();
            await Task.WhenAll(tasks);
        }

        private async Task ProcessWithSemaphoreAsync(string url, bool writeToSheet, ZitroSheetService? sheetService, SemaphoreSlim semaphore, CancellationToken cancellationToken)
        {
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                await ProcessProductUrlAsync(url, writeToSheet, sheetService, cancellationToken);
            }
            finally
            {
                semaphore.Release();
            }
        }

        private async Task<List<string>> CollectProductUrlsAsync(string categoryUrl, int maxPages, CancellationToken cancellationToken)
        {
            var urls = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (var page = 1; page <= maxPages; page++)
            {
                var pageUrl = BuildPageUrl(categoryUrl, page);
                var html = await FetchPageHtmlWithRetriesAsync(pageUrl, cancellationToken);
                var extracted = ExtractUrlsFromHtml(html);
                _logger.Information("Page {Page}: Extracted {Count} product URLs", page, extracted.Count);

                if (extracted.Count == 0)
                {
                    break;
                }

                foreach (var extractedUrl in extracted)
                {
                    var normalized = NormalizeProductUrl(extractedUrl);
                    if (string.IsNullOrWhiteSpace(normalized))
                    {
                        continue;
                    }

                    if (seen.Add(normalized))
                    {
                        urls.Add(normalized);
                    }
                }
            }

            return urls;
        }

        private static string BuildPageUrl(string baseUrl, int page)
        {
            var separator = baseUrl.Contains('?') ? '&' : '?';
            return $"{baseUrl}{separator}page={page}";
        }

        private static List<string> ExtractUrlsFromHtml(string html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return new List<string>();
            }

            var document = new HtmlDocument();
            document.LoadHtml(html);
            var scriptNodes = document.DocumentNode.SelectNodes("//script[@type='application/ld+json']");
            if (scriptNodes == null)
            {
                return new List<string>();
            }

            foreach (var node in scriptNodes)
            {
                var content = node.InnerText?.Trim();
                if (string.IsNullOrWhiteSpace(content))
                {
                    continue;
                }

                try
                {
                    var token = JToken.Parse(content);
                    var payloads = token.Type switch
                    {
                        JTokenType.Array => token as JArray,
                        JTokenType.Object => new JArray(token),
                        _ => null
                    };

                    if (payloads == null)
                    {
                        continue;
                    }

                    foreach (var payload in payloads)
                    {
                        if (!string.Equals(payload.Value<string>("@type"), "CollectionPage", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var mainEntity = payload["mainEntity"] as JObject;
                        if (mainEntity == null)
                        {
                            continue;
                        }

                        if (!string.Equals(mainEntity.Value<string>("@type"), "ItemList", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var elements = mainEntity["itemListElement"] as JArray;
                        if (elements == null)
                        {
                            continue;
                        }

                        var urls = new List<string>();
                        foreach (var element in elements)
                        {
                            var itemUrl = element["item"]?["url"]?.Value<string>();
                            if (string.IsNullOrWhiteSpace(itemUrl))
                            {
                                continue;
                            }

                            urls.Add(itemUrl.Trim());
                        }

                        return urls;
                    }
                }
                catch (JsonReaderException)
                {
                    // skip invalid JSON-LD
                }
            }

            return new List<string>();
        }

        private string NormalizeProductUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return string.Empty;
            }

            url = url.Trim();

            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            if (!url.StartsWith("/"))
            {
                url = "/" + url;
            }

            return _provider.BaseUrl.TrimEnd('/') + url;
        }

        private async Task<string> FetchPageHtmlWithRetriesAsync(string url, CancellationToken cancellationToken)
        {
            var attempt = 0;
            var backoff = 200;

            while (true)
            {
                attempt++;

                try
                {
                    var response = await HttpClient.GetAsync(url, cancellationToken);
                    response.EnsureSuccessStatusCode();
                    var html = await response.Content.ReadAsStringAsync(cancellationToken);
                    await DelayForRateLimitAsync(cancellationToken);
                    return html;
                }
                catch (Exception ex)
                {
                    if (attempt >= 3)
                    {
                        _logger.Error("Failed to fetch category page {Url} after {Attempts} attempts. Error={Error}", url, attempt, ex.Message);
                        throw new InvalidOperationException($"Unable to fetch category page: {url}", ex);
                    }

                    _logger.Warning("Failed to fetch category page {Url} (attempt {Attempt}). Retrying in {Delay}ms. Error={Error}", url, attempt, backoff, ex.Message);
                    await Task.Delay(backoff, cancellationToken);
                    backoff = Math.Min(backoff * 2, 1600);
                }
            }
        }

        private async Task ProcessProductUrlAsync(string url, bool writeToSheet, ZitroSheetService? sheetService, CancellationToken cancellationToken)
        {
            try
            {
                var result = await FetchProductWithRetriesAsync(url, cancellationToken);
                if (!result.Success || result.ProductRows == null || result.ProductRows.Count == 0)
                {
                    _logger.Warning("Product {Url} sync failed: {Error}", url, result.ErrorMessage ?? "Unknown");
                    return;
                }

                if (!writeToSheet)
                {
                    _logger.Information("Product {Url} parsed successfully.", url);
                    return;
                }

                if (sheetService == null)
                {
                    throw new InvalidOperationException("SheetService is required when writing to sheet.");
                }

                var productId = result.ProductId?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(productId))
                {
                    _logger.Warning("Product {Url} missing product id; skipping sheet sync.", url);
                    return;
                }

                var availableVariantExists = result.ProductRows.Any(ShouldInsertRow);
                var snapshot = await sheetService.GetProductSnapshotAsync(productId, cancellationToken);

                if (!snapshot.Exists && !availableVariantExists)
                {
                    _logger.Information("Skipped new product {ProductId} because all variants are unavailable.", productId);
                    return;
                }

                await sheetService.UpsertAsync(
                    result.ProductRows,
                    cancellationToken,
                    ShouldInsertRow,
                    snapshot.Values,
                    snapshot.RowIndexes);

                var action = snapshot.Exists ? "Updated" : "Inserted";
                _logger.Information("Product {ProductId} {Action} in sheet (Url={Url}).", productId, action, url);
            }
            catch (Exception ex)
            {
                _logger.Error("Product {Url} processing failed: {Error}", url, ex.Message);
            }
        }

        private async Task<ZitroProductParseResult> FetchProductWithRetriesAsync(string url, CancellationToken cancellationToken)
        {
            var attempt = 0;
            var backoff = 200;

            while (true)
            {
                attempt++;

                try
                {
                    var result = await _provider.GetProductWithRowAsync(url);
                    await DelayForRateLimitAsync(cancellationToken);

                    if (result.Success)
                    {
                        return result;
                    }

                    if (attempt >= 3)
                    {
                        return result;
                    }

                    _logger.Warning("Product fetch returned failure for {Url} (attempt {Attempt}). Retrying in {Delay}ms. Error={Error}", url, attempt, backoff, result.ErrorMessage);
                }
                catch (Exception ex) when (attempt < 3)
                {
                    _logger.Warning("Product fetch threw an exception for {Url} (attempt {Attempt}). Retrying in {Delay}ms. Error={Error}", url, attempt, backoff, ex.Message);
                }
                catch (Exception ex)
                {
                    _logger.Error("Product fetch failed for {Url}: {Error}", url, ex.Message);
                    throw;
                }

                await Task.Delay(backoff, cancellationToken);
                backoff = Math.Min(backoff * 2, 1600);
            }
        }

        private static async Task DelayForRateLimitAsync(CancellationToken cancellationToken)
        {
            var delay = Random.Shared.Next(200, 401);
            await Task.Delay(delay, cancellationToken);
        }

        private static bool ShouldInsertRow(ZitroProductRow row)
        {
            var stock = row.Stock ?? 0;
            return stock > 0 || (row.HasSaleAbility ?? false);
        }
    }
}
