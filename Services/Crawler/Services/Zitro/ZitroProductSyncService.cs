using System;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Models.Zitro;
using Crawler.Providers;
using Serilog;

namespace Crawler.Services.Zitro
{
    public class ZitroProductSyncService
    {
        private readonly ZitroProvider _provider;
        private readonly ZitroSheetService _sheetService;
        private readonly ILogger _logger = Log.ForContext<ZitroProductSyncService>();

        public ZitroProductSyncService(ZitroProvider provider, ZitroSheetService sheetService)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            _sheetService = sheetService ?? throw new ArgumentNullException(nameof(sheetService));
        }

        public async Task<ZitroProductParseResult> CrawlAndSyncAsync(string url, CancellationToken cancellationToken = default)
        {
            var result = await _provider.GetProductWithRowAsync(url);

            if (!result.Success || result.ProductRows.Count == 0)
            {
                _logger.Error("Zitro crawl failed for {Url}. Error={Error}", url, result.ErrorMessage);
                return result;
            }

            if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
            {
                _logger.Warning("Zitro crawl returned warnings for {Url}. Details={Error}", url, result.ErrorMessage);
            }

            try
            {
                await _sheetService.UpsertAsync(result.ProductRows, cancellationToken);
            }
            catch (Exception ex)
            {
                var message = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrWhiteSpace(ex.InnerException.Message))
                {
                    message += $", Inner: {ex.InnerException.Message}";
                }

                _logger.Error("Failed to upsert Zitro product into sheet. ProductId={ProductId}, Error={Error}", result.ProductId, message);
                result.Success = false;
                result.ErrorMessage = $"Sheet upsert failed: {message}";
            }

            return result;
        }
    }
}
