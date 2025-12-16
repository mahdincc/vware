using System;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viravin.TapsiShop.Service.Models.TapsiShop;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services.Interfaces;

namespace Viravin.TapsiShop.Service.Services
{
    public class TapsiShopApiClient : ITapsiShopApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly TapsiShopOptions _options;
        private readonly ILogger<TapsiShopApiClient> _logger;
        private readonly Core.TapsiTokenManager _tokenManager;
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        public TapsiShopApiClient(HttpClient httpClient, IOptions<TapsiShopOptions> options, ILogger<TapsiShopApiClient> logger, Core.TapsiTokenManager tokenManager)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _tokenManager = tokenManager ?? throw new ArgumentNullException(nameof(tokenManager));

            if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
            {
                _httpClient.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/'));
            }

            if (!string.IsNullOrWhiteSpace(_options.Token))
            {
                _httpClient.DefaultRequestHeaders.Remove("TapsiShop.Hub.Authorization");
                _httpClient.DefaultRequestHeaders.Add("TapsiShop.Hub.Authorization", _options.Token);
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

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            var token = await _tokenManager.GetValidTokenAsync(cancellationToken);
            request.Headers.Remove("TapsiShop.Hub.Authorization");
            request.Headers.Add("TapsiShop.Hub.Authorization", token);
            request.Headers.Remove("client-name");
            request.Headers.Add("client-name", "VWare.TapsiShop.Client");
            request.Headers.Remove("client-version");
            request.Headers.Add("client-version", "1.0.0.0");
            request.Headers.Remove("accept");
            request.Headers.Add("accept", "text/plain");

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                _logger.LogError("TapsiShop products request unauthorized. Endpoint={Url}, Headers=[client-name,client-version,accept,TapsiShop.Hub.Authorization]", url);
                await _tokenManager.HandleUnauthorizedAsync();
                response.EnsureSuccessStatusCode();
            }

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

        public async Task<Domains.ViewModels.TapsiShop.TapsiResultViewModel?> UpdateProductsAsync(Domains.ViewModels.TapsiShop.TapsiProductViewModel tapsiProduct, CancellationToken cancellationToken = default)
        {
            var url = "/web/hub/vendors/v1/products";
            using var request = new HttpRequestMessage(HttpMethod.Put, url);

            var token = await _tokenManager.GetValidTokenAsync(cancellationToken);
            request.Headers.Remove("TapsiShop.Hub.Authorization");
            request.Headers.Add("TapsiShop.Hub.Authorization", token);
            request.Headers.Remove("client-name");
            request.Headers.Add("client-name", "VWare.TapsiShop.Client");
            request.Headers.Remove("client-version");
            request.Headers.Add("client-version", "1.0.0.0");
            request.Headers.Remove("accept");
            request.Headers.Add("accept", "text/plain");

            var options = new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            request.Content = new StringContent(JsonSerializer.Serialize(tapsiProduct, options), null, "application/json");

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            _logger.LogInformation("TapsiShop API responded with StatusCode={StatusCode}", response.StatusCode);

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                _logger.LogError("TapsiShop update request unauthorized. Endpoint={Url}, Headers=[client-name,client-version,accept,TapsiShop.Hub.Authorization]", url);
                await _tokenManager.HandleUnauthorizedAsync();
                response.EnsureSuccessStatusCode();
            }

            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            try
            {
                var result = JsonSerializer.Deserialize<Domains.ViewModels.TapsiShop.TapsiResultViewModel>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to deserialize Tapsi update response.");
                return null;
            }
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
    }
}
