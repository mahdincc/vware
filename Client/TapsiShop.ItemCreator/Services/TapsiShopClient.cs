using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public class TapsiShopClient : ITapsiShopClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<TapsiShopClient> _logger;
        private readonly TapsiTapsiApiClient _authProvider;

        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public TapsiShopClient(HttpClient httpClient, ILogger<TapsiShopClient> logger, TapsiTapsiApiClient authProvider)
        {
            _httpClient = httpClient;
            _logger = logger;
            _authProvider = authProvider;
        }

        public async Task<IReadOnlyList<TapsiShopSibling>> GetSimpleProductSiblingsAsync(
            string simpleProductId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(simpleProductId))
            {
                throw new ArgumentException("simpleProductId is required", nameof(simpleProductId));
            }

            var encodedId = Uri.EscapeDataString(simpleProductId);
            var requestUri = $"/Web/Catalog/simple-products/{encodedId}/siblings-details";

            var attempts = 0;
            while (true)
            {
                attempts++;
                var token = await _authProvider.EnsureVendorAuthorizationAsync(cancellationToken);
                using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var hasAuth = request.Headers.Authorization != null;
                var hasBearerPrefix = hasAuth && string.Equals(request.Headers.Authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase);
                _logger.LogDebug(
                    "[Auth] Calling siblings-details for SimpleProductId={SimpleProductId}. Authorization header present? {HasAuthorization}, BearerPrefixValid={BearerPrefixValid}",
                    simpleProductId,
                    hasAuth,
                    hasBearerPrefix);

                using var response = await _httpClient.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized && attempts == 1)
                {
                    _logger.LogWarning(
                        "[Auth] Received 401 from siblings-details for SimpleProductId={SimpleProductId}; refreshing auth and retrying once.",
                        simpleProductId);
                    _authProvider.ResetAccessToken();
                    continue;
                }

                if (response.StatusCode == HttpStatusCode.Unauthorized && attempts > 1)
                {
                    _logger.LogWarning(
                        "[Auth] Siblings-details retry after re-auth failed with 401 for SimpleProductId={SimpleProductId}.",
                        simpleProductId);
                }

                if (!response.IsSuccessStatusCode)
                {
                    var status = (int)response.StatusCode;
                    throw new HttpRequestException(
                        $"TapsiShop siblings-details request failed for SimpleProductId={simpleProductId}. Status={status} ({response.StatusCode}). Body: {Truncate(body)}",
                        inner: null,
                        statusCode: response.StatusCode);
                }

                try
                {
                    var dto = JsonSerializer.Deserialize<SiblingsDetailsDto>(body, SerializerOptions);
                    if (dto == null)
                    {
                        return Array.Empty<TapsiShopSibling>();
                    }

                    return TapsiShopSiblingMapper.Map(dto, simpleProductId);
                }
                catch (Exception ex) when (ex is JsonException || ex is NotSupportedException || ex is InvalidOperationException)
                {
                    _logger.LogError(ex, "Failed to parse siblings-details response for SimpleProductId={SimpleProductId}. Body: {Body}", simpleProductId, Truncate(body));
                    throw new InvalidOperationException(
                        $"Failed to parse siblings-details response for SimpleProductId={simpleProductId}. Body: {Truncate(body)}",
                        ex);
                }
            }
        }

        private static string Truncate(string? value, int maxLength = 1000)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Length <= maxLength ? value : value.Substring(0, maxLength) + "...";
        }
    }
}
