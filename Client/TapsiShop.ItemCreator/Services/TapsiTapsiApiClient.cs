using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public class TapsiTapsiApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<TapsiTapsiApiClient> _logger;
        private readonly string _vendorToken;
        private readonly string _guestToken;
        private readonly string _clientName;
        private readonly string _clientVersion;

        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        private static readonly JsonSerializerOptions ResponseSerializerOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public TapsiTapsiApiClient(
            HttpClient httpClient,
            ILogger<TapsiTapsiApiClient> logger,
            IOptions<TapsiShopOptions> options)
        {
            _httpClient = httpClient;
            _logger = logger;

            var opts = options.Value;

            var vendorToken = Environment.GetEnvironmentVariable("TAPSI_SHOP_TOKEN");
            if (string.IsNullOrWhiteSpace(vendorToken))
            {
                vendorToken = opts.VendorToken;
                if (string.IsNullOrWhiteSpace(vendorToken) && !string.IsNullOrWhiteSpace(opts.Token))
                {
                    vendorToken = opts.Token;
                }
            }

            if (string.IsNullOrWhiteSpace(vendorToken))
            {
                throw new InvalidOperationException("Tapsi Shop vendor token is not configured. Set TAPSI_SHOP_TOKEN or TapsiShop:VendorToken (or TapsiShop:Token) in appsettings.json.");
            }

            _vendorToken = vendorToken;

            var guestToken = Environment.GetEnvironmentVariable("TAPSI_SHOP_GUEST_TOKEN");
            if (string.IsNullOrWhiteSpace(guestToken))
            {
                guestToken = opts.GuestToken;
            }

            _guestToken = guestToken ?? string.Empty;

            _clientName = string.IsNullOrWhiteSpace(opts.ClientName) ? "vendor.dartil.com" : opts.ClientName;
            _clientVersion = string.IsNullOrWhiteSpace(opts.ClientVersion) ? "0.1.142" : opts.ClientVersion;

            if (_httpClient.BaseAddress == null)
            {
                if (string.IsNullOrWhiteSpace(opts.BaseUrl))
                {
                    throw new InvalidOperationException("Tapsi Shop BaseUrl is not configured.");
                }

                _httpClient.BaseAddress = new Uri(opts.BaseUrl);
            }
        }

        public async Task<TapsiCreateItemsResult> CreateItemsAsync(TapsiCreateItemRequest request, CancellationToken cancellationToken = default)
        {
            if (request.Items.Count == 0)
            {
                _logger.LogWarning("CreateItemsAsync called with no items.");
                return new TapsiCreateItemsResult
                {
                    Success = false,
                    StatusCode = 0
                };
            }

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/Web/Catalog/vendors/wants-sell-too");
            ApplyDefaultHeaders(httpRequest, _vendorToken);

            var payload = JsonSerializer.Serialize(request, SerializerOptions);
            httpRequest.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            _logger.LogInformation("Sending create items request with {Count} item(s): {Items}", request.Items.Count, string.Join(", ", request.Items.Select(i => $"{i.SourceSimpleProductId}:{i.FinalPrice}")));

            var response = await _httpClient.SendAsync(httpRequest, cancellationToken);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogInformation("Tapsi create items response. StatusCode: {StatusCode}, Body: {Body}", response.StatusCode, body);

            TapsiCreateItemsResponse? parsed = null;
            try
            {
                parsed = JsonSerializer.Deserialize<TapsiCreateItemsResponse>(body, ResponseSerializerOptions);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse Tapsi create items response body.");
            }

            var result = new TapsiCreateItemsResult
            {
                StatusCode = (int)response.StatusCode,
                Success = parsed?.Success ?? response.IsSuccessStatusCode,
                FailedToCloneProductsIdList = parsed?.Data?.FailedToCloneProductsIdList?.ToArray() ?? Array.Empty<string>(),
                SuccessfullyCloneProductsIdList = parsed?.Data?.SuccessfullyCloneProductsIdList?.ToArray() ?? Array.Empty<string>(),
                ExceptionsMessages = parsed?.Data?.ExceptionsMessages,
                Messages = parsed?.Messages?.Select(m => m.Message ?? string.Empty).Where(m => !string.IsNullOrWhiteSpace(m)).ToArray() ?? Array.Empty<string>(),
                RawBody = body
            };

            if (parsed != null && parsed.Success == false)
            {
                _logger.LogError("Tapsi create items logical failure. StatusCode: {StatusCode}, Success: {Success}, Messages: {Messages}", response.StatusCode, parsed.Success, string.Join(" | ", parsed.Messages?.Select(m => m.Message) ?? Enumerable.Empty<string>()));
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Create items failed with status {StatusCode}. Body: {Body}", response.StatusCode, body);
            }
            else
            {
                _logger.LogInformation("Create items succeeded with status code {StatusCode}.", response.StatusCode);
            }

            return result;
        }

        public async Task<TapsiProductDetailResult> GetProductDetailAsync(string hsin, string storeId, CancellationToken cancellationToken = default)
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Get, $"/Web/Catalog/product/{hsin}?storeId={Uri.EscapeDataString(storeId)}");
            if (string.IsNullOrWhiteSpace(_guestToken))
            {
                var errorMessage = $"Guest token is not configured. Cannot call product detail endpoint for HSIN={hsin}, StoreId={storeId}.";
                _logger.LogError(errorMessage);
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = errorMessage,
                    IsGuestTokenMissing = true
                };
            }

            ApplyDefaultHeaders(httpRequest, _guestToken);

            _logger.LogInformation("Requesting product detail for HSIN={Hsin}, StoreId={StoreId}.", hsin, storeId);

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Failed to fetch product detail for HSIN={Hsin}, StoreId={StoreId}.", hsin, storeId);
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    IsNetworkFailure = true,
                    Error = $"network-error: {ex.Message}"
                };
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to load product detail for HSIN={Hsin}, StoreId={StoreId}. Status={StatusCode}, Body={Body}", hsin, storeId, response.StatusCode, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = $"status: {(int)response.StatusCode} {response.ReasonPhrase}. Body: {Truncate(body)}"
                };
            }

            TapsiProductDetailResponse? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<TapsiProductDetailResponse>(body, ResponseSerializerOptions);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse product detail for HSIN={Hsin}, StoreId={StoreId}. Body={Body}", hsin, storeId, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = $"parse-error: {ex.Message}"
                };
            }

            if (parsed?.Success != true)
            {
                _logger.LogWarning("Product detail indicated failure for HSIN={Hsin}, StoreId={StoreId}. Body={Body}", hsin, storeId, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = "api indicated failure"
                };
            }

            var product = parsed.Data?.UniqueProducts?.FirstOrDefault();
            if (product == null)
            {
                _logger.LogWarning("Product detail missing uniqueProducts for HSIN={Hsin}, StoreId={StoreId}. Body={Body}", hsin, storeId, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = "missing product information"
                };
            }

            if (string.IsNullOrWhiteSpace(product.Id) || product.FinalPrice == null)
            {
                _logger.LogWarning("Product detail missing id or finalPrice for HSIN={Hsin}, StoreId={StoreId}. Body={Body}", hsin, storeId, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = "product detail missing id or final price"
                };
            }

            return new TapsiProductDetailResult
            {
                IsSuccess = true,
                SourceSimpleProductId = product.Id,
                BaseFinalPrice = product.FinalPrice.Value
            };
        }

        private void ApplyDefaultHeaders(HttpRequestMessage httpRequest, string token)
        {
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            httpRequest.Headers.TryAddWithoutValidation("client-name", _clientName);
            httpRequest.Headers.TryAddWithoutValidation("client-version", _clientVersion);
            if (!httpRequest.Headers.Accept.Any())
            {
                httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            }
        }

        private static string Truncate(string value, int maxLength = 500)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            return value.Length <= maxLength ? value : value.Substring(0, maxLength) + "...";
        }
    }
}
