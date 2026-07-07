using System.Text.RegularExpressions;
using Application.Persistence;
using Domains;
using Domains.Models.Calculator;
using GiliX.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SnappShopAdmin.Services;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Execution
{
    public sealed record WarrantyResolution(string? WarrantyTitle, int? WarrantyMonths, string? Source, string? Error, bool ShouldCrawl = true);

    public sealed class SnappShopWarrantyResolver : ISnappShopWarrantyResolver
    {
        private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);

        private readonly ApplicationDbContext _dbContext;
        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private readonly ILogger<SnappShopWarrantyResolver> _logger;
        private readonly ProductService _productService;
        private Dictionary<string, SnappShopProduct>? _byUniqId;
        private Dictionary<(string Link, string Color), SnappShopProduct>? _byLinkColor;

        public SnappShopWarrantyResolver(
            ApplicationDbContext dbContext,
            IOptionsMonitor<SettingsModel> settingsMonitor,
            ILogger<SnappShopWarrantyResolver> logger)
        {
            _dbContext = dbContext;
            _settingsMonitor = settingsMonitor;
            _logger = logger;
            _productService = new ProductService();
        }

        public async Task<WarrantyResolution> ResolveAsync(
            string? snappShopId,
            string? snappShopLink,
            string? color,
            bool allowApiFallback,
            CancellationToken cancellationToken)
        {
            await EnsureCacheAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(snappShopId) && _byUniqId!.TryGetValue(snappShopId.Trim(), out var byId))
            {
                return CreateResolution(byId, "db:uniqid");
            }

            if (!string.IsNullOrWhiteSpace(snappShopLink))
            {
                var normalizedLink = NormalizeSnappShopLink(snappShopLink);
                if (!string.IsNullOrWhiteSpace(normalizedLink) && !string.IsNullOrWhiteSpace(color))
                {
                    var key = (normalizedLink, color.Trim());
                    if (_byLinkColor!.TryGetValue(key, out var byLink))
                    {
                        return CreateResolution(byLink, "db:link+color");
                    }
                }
            }

            if (allowApiFallback)
            {
                var apiResolution = await TryResolveFromApiAsync(snappShopId, cancellationToken);
                if (apiResolution != null)
                {
                    return apiResolution;
                }
            }

            return new WarrantyResolution(null, null, null, "warranty-not-found");
        }

        private async Task EnsureCacheAsync(CancellationToken cancellationToken)
        {
            if (_byUniqId != null)
            {
                return;
            }

            var products = await _dbContext.SnappShopProducts
                .AsNoTracking()
                .Where(p => p.IsActive)
                .ToListAsync(cancellationToken);

            _byUniqId = new Dictionary<string, SnappShopProduct>(StringComparer.OrdinalIgnoreCase);
            foreach (var product in products)
            {
                if (string.IsNullOrWhiteSpace(product.UniqId))
                {
                    continue;
                }

                var key = product.UniqId.Trim();
                if (!_byUniqId.ContainsKey(key))
                {
                    _byUniqId[key] = product;
                }
            }

            _byLinkColor = new Dictionary<(string, string), SnappShopProduct>();
            foreach (var product in products)
            {
                if (string.IsNullOrWhiteSpace(product.Link) || string.IsNullOrWhiteSpace(product.Color))
                {
                    continue;
                }

                var normalized = NormalizeSnappShopLink(product.Link);
                if (string.IsNullOrWhiteSpace(normalized))
                {
                    continue;
                }

                var key = (normalized, product.Color.Trim());
                if (!_byLinkColor.ContainsKey(key))
                {
                    _byLinkColor[key] = product;
                }
            }
        }

        private WarrantyResolution CreateResolution(SnappShopProduct product, string source)
        {
            var warrantyTitle = product.WarrantyTitle;
            var warrantyMonths = ExtractWarrantyMonths(warrantyTitle);
            return new WarrantyResolution(warrantyTitle, warrantyMonths, source, null);
        }

        private async Task<WarrantyResolution?> TryResolveFromApiAsync(string? snappShopId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(snappShopId))
            {
                return null;
            }

            var settings = _settingsMonitor.CurrentValue;
            if (settings == null)
            {
                return null;
            }

            var token = settings.Calculator.SnappShop.Token;
            var shopCode = settings.Calculator.SnappShop.ShopCode;
            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(shopCode))
            {
                return null;
            }

            try
            {
                var result = await _productService.ProductInfoAsync(token, shopCode, snappShopId.Trim());
                if (result.IsSuccess && result.Value?.Data != null)
                {
                    var warrantyTitle = result.Value.Data.Warranty?.Title;
                    var warrantyMonths = ExtractWarrantyMonths(warrantyTitle);
                    return new WarrantyResolution(warrantyTitle, warrantyMonths, "api:product-info", null);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SnappShop warranty API lookup failed for {Id}.", snappShopId);
            }

            return null;
        }

        private static int? ExtractWarrantyMonths(string? warranty)
        {
            if (string.IsNullOrWhiteSpace(warranty))
            {
                return null;
            }

            var normalized = warranty.PersianToEnglish();
            var match = WarrantyMonthsRegex.Match(normalized);
            if (match.Success && int.TryParse(match.Value, out var months) && months > 0)
            {
                return months;
            }

            return null;
        }

        private static string NormalizeSnappShopLink(string? link)
        {
            if (string.IsNullOrWhiteSpace(link))
            {
                return string.Empty;
            }

            var url = link.Trim();
            var qIndex = url.IndexOf('?', StringComparison.Ordinal);
            if (qIndex >= 0)
            {
                url = url[..qIndex];
            }

            url = url
                .Replace("https://snappshop.ir", "", StringComparison.OrdinalIgnoreCase)
                .Replace("http://snappshop.ir", "", StringComparison.OrdinalIgnoreCase);

            return url.Trim().TrimEnd('/');
        }
    }
}
