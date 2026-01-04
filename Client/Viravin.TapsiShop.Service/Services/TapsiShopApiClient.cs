using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Models.TapsiShop;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services.Interfaces;

namespace Viravin.TapsiShop.Service.Services
{
    public class TapsiShopApiClient : ITapsiShopApiClient
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
        private readonly HttpClient _httpClient;
        private readonly TapsiShopOptions _options;
        private readonly TapsiApiOptions _apiOptions;
        private readonly ILogger<TapsiShopApiClient> _logger;
        private readonly Core.TapsiTokenManager _tokenManager;

        public TapsiShopApiClient(
            HttpClient httpClient,
            IOptions<TapsiShopOptions> options,
            IOptions<TapsiApiOptions> apiOptions,
            ILogger<TapsiShopApiClient> logger,
            Core.TapsiTokenManager tokenManager)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _apiOptions = apiOptions?.Value ?? throw new ArgumentNullException(nameof(apiOptions));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _tokenManager = tokenManager ?? throw new ArgumentNullException(nameof(tokenManager));

            if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
            {
                _httpClient.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/'));
            }

            if (!_httpClient.DefaultRequestHeaders.Accept.Contains(new MediaTypeWithQualityHeaderValue("text/plain")))
            {
                _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));
            }
        }

        public async Task<TapsiProductsResponse> GetProductsAsync(int page, int pageSize, CancellationToken cancellationToken = default)
        {
            var url = $"/Web/Hub/vendors/v1/products/{page}/{pageSize}";
            _logger.LogDebug("Requesting TapsiShop products page {Page} pageSize {PageSize}", page, pageSize);

            using var response = await SendWithRetryAsync(async ct =>
            {
                var token = await _tokenManager.GetValidTokenAsync(ct);
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                ApplyHeaders(request, token);
                return request;
            }, "GetProductsAsync", cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("TapsiShop products request failed. StatusCode={StatusCode}, Body={Body}", response.StatusCode, body);
                response.EnsureSuccessStatusCode();
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var result = await JsonSerializer.DeserializeAsync<TapsiProductsResponse>(stream, JsonOptions, cancellationToken);
            if (result == null)
            {
                throw new InvalidOperationException("Failed to deserialize TapsiShop products response.");
            }

            return result;
        }

        public async Task<TapsiApiResponse<Domains.ViewModels.TapsiShop.TapsiResultViewModel>> UpdateProductsAsync(
            Domains.ViewModels.TapsiShop.TapsiProductViewModel tapsiProduct,
            CancellationToken cancellationToken = default)
        {
            TapsiApiGuard.ValidateApiCall("TapsiShopApiClient.UpdateProductsAsync");

            var url = "/web/hub/vendors/v1/products";
            var payloadJson = JsonSerializer.Serialize(tapsiProduct, new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });

            using var response = await SendWithRetryAsync(async ct =>
            {
                var token = await _tokenManager.GetValidTokenAsync(ct);
                var request = new HttpRequestMessage(HttpMethod.Put, url)
                {
                    Content = new StringContent(payloadJson, null, "application/json")
                };

                ApplyHeaders(request, token);
                return request;
            }, "UpdateProductsAsync", cancellationToken);

            _logger.LogInformation("TapsiShop API responded with StatusCode={StatusCode}", response.StatusCode);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            Domains.ViewModels.TapsiShop.TapsiResultViewModel? result = null;

            if (!string.IsNullOrWhiteSpace(body))
            {
                try
                {
                    result = JsonSerializer.Deserialize<Domains.ViewModels.TapsiShop.TapsiResultViewModel>(body, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to deserialize Tapsi update response.");
                }
            }

            return new TapsiApiResponse<Domains.ViewModels.TapsiShop.TapsiResultViewModel>
            {
                IsSuccessStatusCode = response.IsSuccessStatusCode,
                StatusCode = response.StatusCode,
                Body = body,
                Payload = result
            };
        }

        public async Task<IReadOnlyList<TapsiProductItem>> GetAllProductsAsync(int pageSize, CancellationToken cancellationToken = default)
        {
            var items = new List<TapsiProductItem>();
            var page = 1;
            var totalCount = int.MaxValue;

            while ((page - 1) * pageSize < totalCount)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var response = await GetProductsAsync(page, pageSize, cancellationToken);
                if (response.Data == null)
                {
                    _logger.LogWarning("TapsiShop products response missing data for page {Page}", page);
                    break;
                }

                totalCount = response.Data.TotalCount;
                if (response.Data.Items != null && response.Data.Items.Count > 0)
                {
                    items.AddRange(response.Data.Items);
                }
                else
                {
                    _logger.LogInformation("TapsiShop products page {Page} returned zero items.", page);
                }

                if (response.Data.Items.Count < pageSize)
                {
                    break;
                }

                page++;
            }

            _logger.LogInformation("Fetched {Count} products from TapsiShop over {Pages} pages.", items.Count, page);
            return items;
        }

        private async Task<HttpResponseMessage> SendWithRetryAsync(
            Func<CancellationToken, Task<HttpRequestMessage>> requestFactory,
            string operation,
            CancellationToken cancellationToken)
        {
            var maxRetries = Math.Max(0, _apiOptions.MaxRetries);
            var attempt = 0;
            var authRetryAttempted = false;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                using var request = await requestFactory(cancellationToken);
                var response = await _httpClient.SendAsync(request, cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized && !authRetryAttempted)
                {
                    authRetryAttempted = true;
                    _logger.LogWarning("TapsiShop request unauthorized for {Operation}. Refreshing token and retrying.", operation);
                    await _tokenManager.HandleUnauthorizedAsync();
                    response.Dispose();
                    continue;
                }

                if (IsTransientStatus(response.StatusCode) && attempt < maxRetries)
                {
                    var delay = ComputeDelay(attempt);
                    attempt++;
                    _logger.LogWarning(
                        "Transient TapsiShop error for {Operation}. StatusCode={StatusCode}. Retrying in {DelayMs} ms (attempt {Attempt}/{Max}).",
                        operation,
                        response.StatusCode,
                        delay.TotalMilliseconds,
                        attempt,
                        maxRetries);
                    response.Dispose();
                    await Task.Delay(delay, cancellationToken);
                    continue;
                }

                return response;
            }
        }

        private static bool IsTransientStatus(HttpStatusCode statusCode)
        {
            return statusCode == HttpStatusCode.RequestTimeout ||
                   statusCode == (HttpStatusCode)429 ||
                   statusCode == HttpStatusCode.InternalServerError ||
                   statusCode == HttpStatusCode.BadGateway ||
                   statusCode == HttpStatusCode.ServiceUnavailable ||
                   statusCode == HttpStatusCode.GatewayTimeout;
        }

        private TimeSpan ComputeDelay(int attempt)
        {
            var baseDelay = Math.Max(0, _apiOptions.RetryBaseDelayMs);
            var maxDelay = Math.Max(baseDelay, _apiOptions.RetryMaxDelayMs);
            var jitter = _apiOptions.RetryJitterMs > 0 ? Random.Shared.Next(0, _apiOptions.RetryJitterMs) : 0;

            var exponential = baseDelay * Math.Pow(2, attempt);
            var delayMs = Math.Min(maxDelay, exponential + jitter);
            return TimeSpan.FromMilliseconds(delayMs);
        }

        private static void ApplyHeaders(HttpRequestMessage request, string token)
        {
            request.Headers.Remove("TapsiShop.Hub.Authorization");
            request.Headers.Add("TapsiShop.Hub.Authorization", token);
            request.Headers.Remove("client-name");
            request.Headers.Add("client-name", "VWare.TapsiShop.Client");
            request.Headers.Remove("client-version");
            request.Headers.Add("client-version", "1.0.0.0");
            request.Headers.Remove("accept");
            request.Headers.Add("accept", "text/plain");
        }
    }
}
