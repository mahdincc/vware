using System;
using System.Collections.Generic;
using System.Net.Http;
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

        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public TapsiShopClient(HttpClient httpClient, ILogger<TapsiShopClient> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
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

            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            using var response = await _httpClient.SendAsync(request, cancellationToken);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);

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
