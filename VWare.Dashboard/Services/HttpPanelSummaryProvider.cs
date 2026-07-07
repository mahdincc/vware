using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public abstract class HttpPanelSummaryProvider : IPanelSummaryProvider
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly PanelEndpointOptions _options;
        private readonly ILogger _logger;

        protected HttpPanelSummaryProvider(
            string panelName,
            PanelEndpointOptions options,
            IHttpClientFactory httpClientFactory,
            ILogger logger)
        {
            PanelName = panelName;
            _options = options ?? new PanelEndpointOptions();
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public string PanelName { get; }

        public async Task<MarketplacePanelSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_options?.BaseUrl))
            {
                return new MarketplacePanelSummaryDto
                {
                    PanelName = PanelName,
                    Notes = "BaseUrl not configured"
                };
            }

            var summaryUrl = CombineUrl(_options.BaseUrl!, _options.SummaryPath ?? "/api/dashboard/panel-summary");
            var dto = new MarketplacePanelSummaryDto { PanelName = PanelName, Notes = _options.Notes };

            try
            {
                using var client = _httpClientFactory.CreateClient();
                using var response = await client.GetAsync(summaryUrl, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    dto.Notes = $"Summary endpoint returned {(int)response.StatusCode}";
                    return dto;
                }

                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                using var json = JsonDocument.Parse(content);
                var root = json.RootElement;

                dto.TotalProducts = TryGetInt(root, "totalProducts");
                dto.ActiveProducts = TryGetInt(root, "activeProducts");
                dto.InStockProducts = TryGetInt(root, "inStockProducts");
                dto.OutOfStockProducts = TryGetInt(root, "outOfStockProducts");
                dto.DisabledProducts = TryGetInt(root, "disabledProducts");
                dto.LastSyncUtc = TryParseDate(root, "lastSyncUtc") ?? TryParseDate(root, "lastSync");

                if (string.IsNullOrWhiteSpace(dto.Notes) && root.TryGetProperty("notes", out var notes))
                {
                    dto.Notes = notes.GetString();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to fetch panel summary for {Panel}", PanelName);
                dto.Notes = $"Failed to fetch summary: {ex.Message}";
            }

            return dto;
        }

        private static string CombineUrl(string baseUrl, string path)
        {
            if (string.IsNullOrEmpty(baseUrl))
                return path;
            if (string.IsNullOrEmpty(path))
                return baseUrl;
            return $"{baseUrl.TrimEnd('/')}/{path.TrimStart('/')}";
        }

        private static int TryGetInt(JsonElement element, string propertyName)
        {
            try
            {
                if (element.TryGetProperty(propertyName, out var prop) && prop.TryGetInt32(out var value))
                    return value;
            }
            catch
            {
                // ignore
            }
            return 0;
        }

        private static DateTime? TryParseDate(JsonElement element, string propertyName)
        {
            try
            {
                if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
                {
                    if (DateTime.TryParse(prop.GetString(), out var dt))
                        return dt.ToUniversalTime();
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }
    }
}
