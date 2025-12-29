using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SnappShopAdmin.Models;
using SnappShopAdmin.Options;
using SnappShopAdmin.Services.Automation;
using VWare.SnappShop.Automation.Service.Options;
using VWare.SnappShop.Client;

namespace VWare.SnappShop.Automation.Service;

public sealed class SnappShopMakeAllUnavailableJob
{
    private readonly ISnappShopAuthProvider _authProvider;
    private readonly SnappShopClientOptions _clientOptions;
    private readonly SnappShopAutomationOptions _automationOptions;
    private readonly ILogger<SnappShopMakeAllUnavailableJob> _logger;

    public SnappShopMakeAllUnavailableJob(
        ISnappShopAuthProvider authProvider,
        IOptions<SnappShopClientOptions> clientOptions,
        IOptions<SnappShopAutomationOptions> automationOptions,
        ILogger<SnappShopMakeAllUnavailableJob> logger)
    {
        _authProvider = authProvider ?? throw new ArgumentNullException(nameof(authProvider));
        _clientOptions = clientOptions?.Value ?? throw new ArgumentNullException(nameof(clientOptions));
        _automationOptions = automationOptions?.Value ?? new SnappShopAutomationOptions();
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("SnappShop automation job starting (DryRun={DryRun}).", _automationOptions.MakeAllUnavailable.DryRun);

        try
        {
            var token = await _authProvider.GetAccessTokenAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
            {
                _logger.LogError("SnappShop access token is missing; automation cannot proceed.");
                return;
            }

            var shopCode = _authProvider.ShopCode ?? _clientOptions.ShopCode ?? _clientOptions.VendorId;
            if (string.IsNullOrWhiteSpace(shopCode))
            {
                _logger.LogError("SnappShop shop code is not configured.");
                return;
            }

            var vendorId = _authProvider.VendorId ?? _clientOptions.VendorId ?? shopCode;
            var snappShopOptions = BuildSnappShopOptions(vendorId, shopCode);
            var productService = new ProductService(snappShopOptions);
            var onlyActive = _automationOptions.MakeAllUnavailable.OnlyActiveProducts;
            var products = await FetchAllProductsAsync(token, shopCode, snappShopOptions, onlyActive, cancellationToken);

            if (!products.Any())
            {
                _logger.LogInformation("No products received from SnappShop for vendor {Vendor}.", shopCode);
                return;
            }

            var candidates = products
                .Where(p => p.Stock > 0)
                .Where(p => !onlyActive || p.Active)
                .ToList();

            _logger.LogInformation("Fetched {TotalProducts} products; {TargetCount} candidates have stock>0{ActiveFilter}.",
                products.Count,
                candidates.Count,
                onlyActive ? " and are active" : string.Empty);

            if (!candidates.Any())
            {
                _logger.LogInformation("No products require a stock change.");
                return;
            }

            LogSampleProducts(candidates);

            if (_automationOptions.MakeAllUnavailable.DryRun)
            {
                _logger.LogInformation("Dry run enabled: no updates will be sent to SnappShop.");
                return;
            }

            var updates = candidates
                .Select(p => new ProductAutomationChangeUpdate_Product
                {
                    Id = p.Id,
                    Stock = 0,
                    Price = p.Price
                })
                .ToList();

            await ExecuteUpdatesAsync(productService, token, shopCode, updates, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("SnappShop automation job was canceled.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SnappShop automation job failed.");
            throw;
        }
        finally
        {
            _logger.LogInformation("SnappShop automation job finished.");
        }
    }

    private SnappShopOptions BuildSnappShopOptions(string vendorId, string shopCode)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_authProvider.BaseUrl)
            ? _clientOptions.BaseUrl
            : _authProvider.BaseUrl;

        var automationUrl = string.IsNullOrWhiteSpace(_clientOptions.AutomationBaseUrl)
            ? string.Empty
            : _clientOptions.AutomationBaseUrl;

        return new SnappShopOptions
        {
            BaseUrl = string.IsNullOrWhiteSpace(baseUrl) ? "https://apix.snappshop.ir" : baseUrl.TrimEnd('/'),
            AutomationBaseUrl = automationUrl,
            VendorId = vendorId ?? string.Empty,
            ShopCode = shopCode ?? string.Empty,
            Token = _clientOptions.Token ?? string.Empty,
            UserAgent = _authProvider.UserAgent ?? _clientOptions.UserAgent ?? string.Empty,
            NameInSnappShop = _clientOptions.NameInSnappShop ?? string.Empty
        };
    }

    private async Task<List<ProductAutomationList_Data>> FetchAllProductsAsync(
        string token,
        string shopCode,
        SnappShopOptions snappShopOptions,
        bool onlyActive,
        CancellationToken cancellationToken)
    {
        var collected = new List<ProductAutomationList_Data>();
        var page = 1;
        var totalPages = 1;
        var automationConfig = _automationOptions.MakeAllUnavailable;
        var delayBetweenPagesMs = Math.Max(0, automationConfig.DelayBetweenPagesMs);
        var maxPages = automationConfig.MaxPages;
        bool? activeStatus = onlyActive ? true : null;
        var pagesFetched = 0;

        _logger.LogInformation(
            "Starting SnappShop product fetch (DryRun={DryRun}, OnlyActive={OnlyActive}, DelayBetweenPagesMs={DelayMs}, MaxPageRetries={MaxRetries}, MaxPages={MaxPages}).",
            automationConfig.DryRun,
            automationConfig.OnlyActiveProducts,
            delayBetweenPagesMs,
            automationConfig.MaxPageRetries,
            maxPages);

        while (page <= totalPages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogInformation("Fetching SnappShop products – page {Page}...", page);

            var pageModel = await FetchProductPageWithRetryAsync(
                token,
                shopCode,
                page,
                activeStatus,
                snappShopOptions,
                cancellationToken);

            var pageItems = pageModel.Data ?? new List<ProductAutomationList_Data>();
            collected.AddRange(pageItems);
            pagesFetched++;

            var filteredCount = pageItems.Count(p =>
                p.Stock > 0 &&
                (!onlyActive || p.Active));

            _logger.LogInformation(
                "Fetched page {Page} with {PageCount} raw items. FilteredItems={FilteredCount}. TotalAccumulated={TotalCount}.",
                page,
                pageItems.Count,
                filteredCount,
                collected.Count);

            var reportedTotalPages = pageModel.Meta?.Pagination?.TotalPages;
            if (reportedTotalPages.HasValue && reportedTotalPages.Value > 0)
            {
                totalPages = Math.Max(totalPages, reportedTotalPages.Value);
            }
            else
            {
                totalPages = Math.Max(totalPages, page);
            }

            if (maxPages.HasValue && maxPages.Value > 0 && page >= maxPages.Value)
            {
                _logger.LogWarning(
                    "MaxPages limit reached at page {Page}. Stopping pagination early for troubleshooting.",
                    page);
                break;
            }

            page++;

            if (delayBetweenPagesMs > 0 && page <= totalPages)
            {
                await Task.Delay(delayBetweenPagesMs, cancellationToken);
            }
        }

        _logger.LogInformation(
            "Finished SnappShop product fetch. TotalProducts={TotalProducts}, PagesFetched={PagesFetched}.",
            collected.Count,
            pagesFetched);

        return collected;
    }

    private async Task<ProductAutomationListModel> FetchProductPageWithRetryAsync(
        string token,
        string shopCode,
        int page,
        bool? activeStatus,
        SnappShopOptions snappShopOptions,
        CancellationToken cancellationToken)
    {
        var maxRetries = Math.Max(1, _automationOptions.MakeAllUnavailable.MaxPageRetries);
        var delayBetweenPagesMs = Math.Max(0, _automationOptions.MakeAllUnavailable.DelayBetweenPagesMs);
        var attempt = 0;

        while (true)
        {
            attempt++;
            cancellationToken.ThrowIfCancellationRequested();

            var response = await SendProductListRequestAsync(
                token,
                shopCode,
                page,
                activeStatus,
                snappShopOptions,
                cancellationToken);

            if (response.Model != null)
            {
                return response.Model;
            }

            if (response.NetworkError)
            {
                if (attempt < maxRetries)
                {
                    var retryDelayMs = Math.Max(delayBetweenPagesMs, 2000);
                    _logger.LogWarning(
                        "Network error for shop {ShopCode} page {Page} attempt {Attempt}/{MaxRetries}: {ErrorMessage}. Retrying after {Delay}ms.",
                        shopCode,
                        page,
                        attempt,
                        maxRetries,
                        response.ErrorMessage,
                        retryDelayMs);

                    await Task.Delay(retryDelayMs, cancellationToken);
                    continue;
                }

                throw new HttpRequestException(
                    $"SnappShop product list failed for shop {shopCode} on page {page} after {maxRetries} retries due to network error: {response.ErrorMessage}");
            }

            if (response.DeserializationError)
            {
                var payloadNote = string.IsNullOrWhiteSpace(response.PayloadPath)
                    ? "Payload was not persisted."
                    : $"Payload saved to {response.PayloadPath}.";

                if (attempt < maxRetries)
                {
                    _logger.LogWarning(
                        "Deserialization failed for shop {ShopCode} page {Page} attempt {Attempt}/{MaxRetries}. {PayloadNote} Retrying after {Delay}ms.",
                        shopCode,
                        page,
                        attempt,
                        maxRetries,
                        payloadNote,
                        delayBetweenPagesMs);

                    if (delayBetweenPagesMs > 0)
                    {
                        await Task.Delay(delayBetweenPagesMs, cancellationToken);
                    }

                    continue;
                }

                var fallbackModel = TryFallbackParseProducts(response.RawBody, shopCode, page, response.PayloadPath);
                if (fallbackModel != null)
                {
                    return fallbackModel;
                }

                _logger.LogWarning(
                    "Skipping shop {ShopCode} page {Page} after {Attempts} failed parse attempts. {PayloadNote}",
                    shopCode,
                    page,
                    attempt,
                    payloadNote);

                return BuildEmptyProductListPage(page);
            }

            var errorCode = response.ErrorCode;
            var errorMessage = string.IsNullOrWhiteSpace(response.ErrorMessage)
                ? "No additional details."
                : response.ErrorMessage;

            if (errorCode == 211011)
            {
                _logger.LogWarning(
                    "Shop {ShopCode} page {Page} attempt {Attempt}/{MaxRetries} rate limited (code {ErrorCode}): {ErrorMessage}. Waiting {Delay}ms before retry.",
                    shopCode,
                    page,
                    attempt,
                    maxRetries,
                    errorCode,
                    errorMessage,
                    delayBetweenPagesMs);

                if (attempt >= maxRetries)
                {
                    throw new InvalidOperationException(
                        $"SnappShop product list failed for shop {shopCode} on page {page} after {maxRetries} retries (rate limit: {errorMessage}).");
                }

                if (delayBetweenPagesMs > 0)
                {
                    await Task.Delay(delayBetweenPagesMs, cancellationToken);
                }

                continue;
            }

            throw new InvalidOperationException(
                $"SnappShop product list failed for shop {shopCode} on page {page}: {errorMessage} (code {(errorCode.HasValue ? errorCode.Value.ToString() : "unknown")}).");
        }
    }

    private async Task<ProductPageFetchResult> SendProductListRequestAsync(
        string token,
        string shopCode,
        int page,
        bool? activeStatus,
        SnappShopOptions snappShopOptions,
        CancellationToken cancellationToken)
    {
        var automationBaseUrl = GetAutomationBaseUrl(snappShopOptions);
        var vendorId = snappShopOptions.VendorId;
        var query = BuildPageQuery(page, activeStatus);
        var requestUrl = $"{automationBaseUrl}/vendors/{vendorId}/products?{query}";

        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
        request.Headers.Add("Authorization", $"Bearer {token}");

        HttpResponseMessage response;
        string body;
        try
        {
            response = await client.SendAsync(request, cancellationToken);
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (HttpRequestException httpEx)
        {
            return new ProductPageFetchResult(null, null, $"Network error: {httpEx.Message}", false, true, null, null);
        }

        if (response.IsSuccessStatusCode)
        {
            try
            {
                var pageModel = JsonConvert.DeserializeObject<ProductAutomationListModel>(body);
                if (pageModel != null)
                {
                    return new ProductPageFetchResult(pageModel, null, string.Empty, false, false, body, null);
                }

                return new ProductPageFetchResult(null, null, "SnappShop returned an empty product list payload.", false, false, body, null);
            }
            catch (JsonException jsonEx)
            {
                var payloadPath = SaveDeserializeErrorPayload(shopCode, page, body);
                _logger.LogError(
                    jsonEx,
                    "Failed to deserialize SnappShop product list for shop {ShopCode} page {Page}. Payload saved to {PayloadPath}.",
                    shopCode,
                    page,
                    payloadPath ?? "<unknown>");
                return new ProductPageFetchResult(null, null, "Failed to parse product list response.", true, false, body, payloadPath);
            }
        }

        var error = TryDeserializeApiError(body);
        var message = error?.Message ?? "Problem or Forbidden!";
        return new ProductPageFetchResult(null, error?.Code, message, false, false, body, null);
    }

    private string? SaveDeserializeErrorPayload(string shopCode, int page, string body)
    {
        try
        {
            var basePath = AppContext.BaseDirectory ?? Directory.GetCurrentDirectory();
            var folder = Path.Combine(basePath, "logs", "snappshop", "deserialize_errors");
            Directory.CreateDirectory(folder);

            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff");
            var fileName = $"{shopCode}_page_{page}_{timestamp}.json";
            var fullPath = Path.Combine(folder, fileName);
            File.WriteAllText(fullPath, body);
            return fullPath;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to persist raw SnappShop payload for shop {ShopCode} page {Page}.",
                shopCode,
                page);
            return null;
        }
    }

    private ProductAutomationListModel? TryFallbackParseProducts(string? rawBody, string shopCode, int page, string? payloadPath)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            _logger.LogWarning(
                "Fallback parsing skipped for shop {ShopCode} page {Page}: empty body.",
                shopCode,
                page);
            return null;
        }

        try
        {
            var root = JObject.Parse(rawBody);
            var dataArray = root["data"] as JArray;
            var items = new List<ProductAutomationList_Data>();

            if (dataArray != null)
            {
                foreach (var token in dataArray.OfType<JObject>())
                {
                    var product = new ProductAutomationList_Data
                    {
                        Id = token["id"]?.ToString() ?? string.Empty,
                        Sku = token["sku"]?.ToString(),
                        Active = SafeToBool(token["active"]),
                        Capacity = SafeToInt(token["capacity"]),
                        Stock = SafeToInt(token["stock"]) ?? 0,
                        WarehouseStock = SafeToInt(token["warehouse_stock"]) ?? 0,
                        Title = token["title"]?.ToString() ?? string.Empty,
                        TitleEn = token["title_en"]?.ToString(),
                        Thumbnail = token["thumbnail"]?.ToString(),
                        Price = SafeToLong(token["price"]) ?? 0,
                        Warranty = BuildFallbackWarranty(token["warranty"]),
                        Discount = token["discount"],
                        VariationAttributes = null,
                        CreatedAt = SafeToDate(token["created_at"])
                    };

                    items.Add(product);
                }
            }

            var pagination = BuildFallbackPagination(root["meta"], page);
            var payloadNote = string.IsNullOrWhiteSpace(payloadPath)
                ? "See deserialize failure logs for details."
                : $"Payload saved to {payloadPath}.";

            _logger.LogWarning(
                "Using fallback parsing for shop {ShopCode} page {Page}. {PayloadNote}",
                shopCode,
                page,
                payloadNote);

            return new ProductAutomationListModel
            {
                Status = root["status"]?.Value<bool?>() ?? true,
                Data = items,
                Meta = new ProductAutomation_Meta { Pagination = pagination }
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Fallback parsing failed for shop {ShopCode} page {Page}. PayloadPath={PayloadPath}.",
                shopCode,
                page,
                payloadPath ?? "<none>");
            return null;
        }
    }

    private static ProductAutomationListModel BuildEmptyProductListPage(int page)
    {
        return new ProductAutomationListModel
        {
            Status = false,
            Data = new List<ProductAutomationList_Data>(),
            Meta = new ProductAutomation_Meta
            {
                Pagination = new ProductAutomation_Meta_Pagination
                {
                    Total = 0,
                    Count = 0,
                    PerPage = 0,
                    CurrentPage = page,
                    TotalPages = page,
                    Links = new ProductAutomation_Meta_Pagination_Links()
                }
            }
        };
    }

    private static ProductAutomation_Meta_Pagination BuildFallbackPagination(JToken? metaToken, int page)
    {
        var paginationToken = metaToken?["pagination"];
        var linksToken = paginationToken?["links"];

        return new ProductAutomation_Meta_Pagination
        {
            Total = SafeToInt(paginationToken?["total"]) ?? 0,
            Count = SafeToInt(paginationToken?["count"]) ?? 0,
            PerPage = SafeToInt(paginationToken?["per_page"]) ?? 0,
            CurrentPage = SafeToInt(paginationToken?["current_page"]) ?? page,
            TotalPages = SafeToInt(paginationToken?["total_pages"]) ?? page,
            Links = new ProductAutomation_Meta_Pagination_Links
            {
                Next = linksToken?["next"]?.ToString(),
                Previous = linksToken?["previous"]?.ToString()
            }
        };
    }

    private static ProductAutomationList_Data_Warranty BuildFallbackWarranty(JToken? warrantyToken)
    {
        if (warrantyToken is JObject warrantyObject)
        {
            return new ProductAutomationList_Data_Warranty
            {
                Id = warrantyObject["id"]?.ToString() ?? string.Empty,
                Title = warrantyObject["title"]?.ToString() ?? string.Empty,
                CompanyTitle = warrantyObject["company_title"]?.ToString() ?? string.Empty,
                Duration = warrantyObject["duration"]?.ToString(),
                Description = warrantyObject["description"]?.ToString()
            };
        }

        return new ProductAutomationList_Data_Warranty
        {
            Id = string.Empty,
            Title = string.Empty,
            CompanyTitle = string.Empty,
            Duration = null,
            Description = null
        };
    }

    private static int? SafeToInt(JToken? token)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return null;
        }

        if (token.Type == JTokenType.Integer)
        {
            return token.Value<int>();
        }

        if (token.Type == JTokenType.Float)
        {
            return (int)Math.Round(token.Value<double>());
        }

        if (int.TryParse(token.ToString(), out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static long? SafeToLong(JToken? token)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return null;
        }

        if (token.Type == JTokenType.Integer)
        {
            return token.Value<long>();
        }

        if (token.Type == JTokenType.Float)
        {
            return (long)Math.Round(token.Value<double>());
        }

        if (long.TryParse(token.ToString(), out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static bool SafeToBool(JToken? token)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return false;
        }

        if (token.Type == JTokenType.Boolean)
        {
            return token.Value<bool>();
        }

        if (bool.TryParse(token.ToString(), out var parsedBool))
        {
            return parsedBool;
        }

        if (token.Type == JTokenType.Integer || token.Type == JTokenType.Float)
        {
            return token.Value<double>() != 0;
        }

        return false;
    }

    private static DateTime SafeToDate(JToken? token)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return DateTime.MinValue;
        }

        if (token.Type == JTokenType.Date)
        {
            return token.Value<DateTime>();
        }

        return DateTime.TryParse(token.ToString(), out var parsed)
            ? parsed
            : DateTime.MinValue;
    }

    private static string BuildPageQuery(int page, bool? activeStatus)
    {
        var parameters = new List<string>();
        if (activeStatus.HasValue)
        {
            parameters.Add($"active={(activeStatus.Value ? "true" : "false")}");
        }

        parameters.Add($"page={page}");
        return string.Join("&", parameters);
    }

    private static string GetAutomationBaseUrl(SnappShopOptions options)
    {
        var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl) ? "https://apix.snappshop.ir" : options.BaseUrl.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(options.AutomationBaseUrl))
        {
            return $"{baseUrl}/automation/v1";
        }

        return options.AutomationBaseUrl.TrimEnd('/');
    }

    private static ApiErrorResponse? TryDeserializeApiError(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return JsonConvert.DeserializeObject<ApiErrorResponse>(body);
        }
        catch
        {
            return null;
        }
    }

    private sealed record ProductPageFetchResult(
        ProductAutomationListModel? Model,
        int? ErrorCode,
        string ErrorMessage,
        bool DeserializationError,
        bool NetworkError,
        string? RawBody,
        string? PayloadPath);

    private async Task ExecuteUpdatesAsync(
        ProductService productService,
        string token,
        string shopCode,
        List<ProductAutomationChangeUpdate_Product> updates,
        CancellationToken cancellationToken)
    {
        var batchConfig = _automationOptions.MakeAllUnavailable;
        var batchSize = Math.Clamp(batchConfig.BatchSize, 1, 100);
        var userAgent = _authProvider.UserAgent ?? _clientOptions.UserAgent ?? string.Empty;

        var responsesCount = 0;
        var failures = 0;
        var batchNumber = 0;

        for (var index = 0; index < updates.Count; index += batchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = updates.Skip(index).Take(batchSize).ToList();
            batchNumber++;

            var payload = new ProductAutomationChangeUpdateModel { Products = batch };
            var result = await productService.ProductChangeStockAsync(token, shopCode, payload, userAgent);
            var results = result.Value ?? new List<ProductAutomationLUpdateResponseModel>();

            var successCount = results.Count(r => r.Status);
            var failureResponses = results.Where(r => !r.Status).ToList();
            var failureCount = failureResponses.Count;
            responsesCount += successCount;
            failures += failureCount;

            _logger.LogInformation(
                "Batch {BatchNumber}: {BatchSize} products submitted, {Success} succeeded, {Failures} failed.",
                batchNumber,
                batch.Count,
                successCount,
                failureCount);

            foreach (var failure in failureResponses)
            {
                var message = failure.Messages is { Count: > 0 }
                    ? string.Join("; ", failure.Messages)
                    : "no details";

                _logger.LogWarning(
                    "Batch {BatchNumber}: Product {ProductId} ({Sku}) failed: {Message}.",
                    batchNumber,
                    failure.Id,
                    failure.Sku ?? "<missing>",
                    message);
            }

            if (result.Errors.Any())
            {
                _logger.LogError(
                    "Batch {BatchNumber}: API errors: {Errors}.",
                    batchNumber,
                    FormatErrors(result.Errors));
            }
        }

        _logger.LogInformation(
            "Update completed: {SuccessTotal} successes, {FailureTotal} responses failed.",
            responsesCount,
            failures);
    }

    private void LogSampleProducts(List<ProductAutomationList_Data> candidates)
    {
        var sampleCount = Math.Min(candidates.Count, _automationOptions.MakeAllUnavailable.SampleSize);

        for (var i = 0; i < sampleCount; i++)
        {
            var product = candidates[i];
            _logger.LogInformation(
                "Sample {SampleIndex}: id={ProductId}, sku={Sku}, stock={Stock} -> 0, price={Price}.",
                i + 1,
                product.Id,
                product.Sku ?? "<missing>",
                product.Stock,
                product.Price);
        }
    }

    private static string FormatErrors(IEnumerable<string> errors)
    {
        if (errors == null)
        {
            return "No additional details.";
        }

        var list = errors.Where(e => !string.IsNullOrWhiteSpace(e)).ToList();
        return list.Count > 0 ? string.Join("; ", list) : "No additional details.";
    }
}
