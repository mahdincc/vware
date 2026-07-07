using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public class TapsiStoreProductClient : ITapsiStoreProductClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<TapsiStoreProductClient> _logger;
        private readonly TapsiShopOptions _options;
        private readonly TapsiTapsiApiClient _tapsiApiClient;
        private readonly JsonSerializerOptions _serializerOptions;
        private readonly string _storePath;

        public TapsiStoreProductClient(
            HttpClient httpClient,
            TapsiTapsiApiClient tapsiApiClient,
            IOptions<TapsiShopOptions> options,
            ILogger<TapsiStoreProductClient> logger)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _tapsiApiClient = tapsiApiClient ?? throw new ArgumentNullException(nameof(tapsiApiClient));

            var baseAddress = ResolvePublicBaseAddress(_options);
            _httpClient.BaseAddress = new Uri(baseAddress);
            _storePath = "/View/StoreView-Product";

            _serializerOptions = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };
        }

        public async Task<TapsiStoreProductsPage?> GetProductsPageAsync(
            string storeId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(storeId))
            {
                throw new ArgumentException("storeId is required.", nameof(storeId));
            }

            if (pageNumber <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pageNumber), "PageNumber must be greater than zero.");
            }

            if (pageSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pageSize), "PageSize must be greater than zero.");
            }

            var requestUrl = $"{_storePath}?StoreId={Uri.EscapeDataString(storeId)}&PageNumber={pageNumber}&PageSize={pageSize}";
            _logger.LogInformation("Requesting store products page {PageNumber} for StoreId={StoreId}. URL: {Url}", pageNumber, storeId, requestUrl);

            using var httpRequest = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            ApplyHeaders(httpRequest);

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch store products page {PageNumber} for StoreId={StoreId}.", pageNumber, storeId);
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Store products request failed for StoreId={StoreId}, PageNumber={PageNumber}. Status={StatusCode}. Body snippet: {Body}",
                    storeId,
                    pageNumber,
                    response.StatusCode,
                    Truncate(body));
                return null;
            }

            try
            {
                var parsed = JsonSerializer.Deserialize<TapsiStoreProductsResponse>(body, _serializerOptions);
                var page = parsed?.Data?.Products;
                if (page == null)
                {
                    _logger.LogWarning("Store products response missing products payload for StoreId={StoreId}, PageNumber={PageNumber}.", storeId, pageNumber);
                }

                return page;
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Failed to parse store products response for StoreId={StoreId}, PageNumber={PageNumber}. Body: {Body}", storeId, pageNumber, Truncate(body));
                return null;
            }
        }

        private void ApplyHeaders(HttpRequestMessage httpRequest)
        {
            httpRequest.Headers.TryAddWithoutValidation("client-name", ResolveClientName(_options));
            httpRequest.Headers.TryAddWithoutValidation("client-version", ResolveClientVersion(_options));

            if (!httpRequest.Headers.Accept.Contains(MediaTypeWithQualityHeaderValue.Parse("application/json")))
            {
                httpRequest.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse("application/json"));
            }

            httpRequest.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse("text/plain"));
            httpRequest.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse("*/*"));

            var token = _tapsiApiClient.GetPublicAuthToken();
            if (!string.IsNullOrWhiteSpace(token))
            {
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            else
            {
                _logger.LogWarning("Public guest token is not available; store products request will be anonymous.");
            }
        }

        private static string ResolvePublicBaseAddress(TapsiShopOptions options)
        {
            var configuredBase = !string.IsNullOrWhiteSpace(options.PublicBaseAddress)
                ? options.PublicBaseAddress
                : options.PublicBaseUrl;

            var baseValue = string.IsNullOrWhiteSpace(configuredBase)
                ? "https://qcommercegw.tapsi.shop"
                : configuredBase.TrimEnd('/');

            return baseValue;
        }

        private static string ResolveClientName(TapsiShopOptions options)
        {
            return string.IsNullOrWhiteSpace(options.PublicSearchClientName)
                ? "qcommerce.tapsi.shop"
                : options.PublicSearchClientName.Trim();
        }

        private static string ResolveClientVersion(TapsiShopOptions options)
        {
            return string.IsNullOrWhiteSpace(options.PublicSearchClientVersion)
                ? "0.1.38"
                : options.PublicSearchClientVersion.Trim();
        }

        private static string Truncate(string? value, int maxLength = 300)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Length <= maxLength ? value : value.Substring(0, maxLength) + "...";
        }
    }
}
