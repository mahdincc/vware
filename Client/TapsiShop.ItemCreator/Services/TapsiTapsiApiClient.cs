using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public class TapsiTapsiApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<TapsiTapsiApiClient> _logger;
        private readonly string _token;
        private readonly string _clientName;
        private readonly string _clientVersion;

        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public TapsiTapsiApiClient(
            HttpClient httpClient,
            ILogger<TapsiTapsiApiClient> logger,
            IOptions<TapsiShopOptions> options)
        {
            _httpClient = httpClient;
            _logger = logger;

            var opts = options.Value;

            _token = Environment.GetEnvironmentVariable("TAPSI_SHOP_TOKEN") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(_token))
            {
                _token = opts.Token ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(_token))
            {
                throw new InvalidOperationException("Tapsi Shop token is not configured. Set TAPSI_SHOP_TOKEN or TapsiShop:Token in appsettings.json.");
            }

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

        public async Task<bool> CreateItemsAsync(TapsiCreateItemRequest request, CancellationToken cancellationToken = default)
        {
            if (request.Items.Count == 0)
            {
                _logger.LogWarning("CreateItemsAsync called with no items.");
                return false;
            }

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/Web/Catalog/vendors/wants-sell-too");
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
            httpRequest.Headers.TryAddWithoutValidation("client-name", _clientName);
            httpRequest.Headers.TryAddWithoutValidation("client-version", _clientVersion);
            httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var payload = JsonSerializer.Serialize(request, SerializerOptions);
            httpRequest.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            _logger.LogInformation("Sending create items request with {Count} item(s).", request.Items.Count);

            var response = await _httpClient.SendAsync(httpRequest, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Create items succeeded with status code {StatusCode}.", response.StatusCode);
                return true;
            }

            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("Create items failed with status {StatusCode}. Body: {Body}", response.StatusCode, error);
            return false;
        }
    }
}
