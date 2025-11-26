using Application.Persistence;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiSupplierPriceProvider : ITapsiSupplierPriceProvider
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly SupplierPriceColumnsOptions _columns;
        private readonly ILogger _logger = Log.ForContext<TapsiSupplierPriceProvider>();
        private readonly List<(Shop Shop, int LinkIndex, int ColorIndex)> _supplierColumns;

        public TapsiSupplierPriceProvider(
            IServiceProvider serviceProvider,
            IOptions<TapsiPricingOptions> pricingOptions,
            IOptions<SupplierPriceColumnsOptions> columnsOptions)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _pricingOptions = pricingOptions ?? throw new ArgumentNullException(nameof(pricingOptions));
            _columns = columnsOptions?.Value ?? new SupplierPriceColumnsOptions();
            _supplierColumns = BuildColumnLookup(_columns);
        }

        public async Task<decimal?> GetSupplierPriceRialAsync(
            string sku,
            IReadOnlyList<object>? sheetRow = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(sku))
            {
                return null;
            }

            if (sheetRow == null)
            {
                _logger.Warning("SupplierPrice: No sheet row provided for SKU {Sku}; cannot map supplier links to VWareDB.Products.", sku);
                return null;
            }

            var suppliers = ResolveSuppliers(sheetRow, sku);
            if (suppliers.Count == 0)
            {
                if (_pricingOptions.Value.RequireSupplierPriceFromDb)
                {
                    throw new InvalidOperationException($"SupplierPrice: No supplier product found in VWareDB.Products for SKU {sku} across all suppliers while RequireSupplierPriceFromDb=true.");
                }

                _logger.Warning("SupplierPrice: No supplier link found in sheet for SKU {Sku}.", sku);
                return null;
            }

            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var crawler = await db.Crawlers
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.IsActive, cancellationToken);

            if (crawler == null)
            {
                _logger.Warning("SupplierPrice: No active crawler found in VWareDB.Crawlers. SKU={Sku}", sku);
                return null;
            }

            var candidates = new List<(Shop Shop, string Link, string? Color, decimal DbMinPriceToman, Guid ProductId, int Count)>();

            foreach (var supplier in suppliers)
            {
                _logger.Information(
                    "SupplierPrice: Checking supplier {SupplierName} for SKU {Sku} link {Link}, color {ColorValue}",
                    supplier.Shop,
                    sku,
                    supplier.Link,
                    supplier.Color ?? "-");

                var query = db.Products
                    .AsNoTracking()
                    .Where(p => p.Link == supplier.Link && p.CrawlerId == crawler.Id && p.IsInBox);

                if (!string.IsNullOrWhiteSpace(supplier.Color))
                {
                    query = query.Where(p => p.Color != null && p.Color.Contains(supplier.Color));
                }

                var rows = await query
                    .Select(p => new
                    {
                        p.Id,
                        Price = (decimal)(p.PriceWithDiscount > 0 ? p.PriceWithDiscount : p.Price)
                    })
                    .Where(p => p.Price > 0)
                    .OrderBy(p => p.Price)
                    .ToListAsync(cancellationToken);

                if (rows.Count == 0)
                {
                    _logger.Warning(
                        "SupplierPrice: No Products row for supplier {SupplierName} link {Link} SKU {Sku}",
                        supplier.Shop,
                        supplier.Link,
                        sku);
                    continue;
                }

                var min = rows.First();
                _logger.Information(
                    "SupplierPrice: Found {Count} Products rows for supplier {SupplierName} link {Link}, DB min price {DbMinPriceToman} Toman",
                    rows.Count,
                    supplier.Shop,
                    supplier.Link,
                    min.Price);

                candidates.Add((supplier.Shop, supplier.Link, supplier.Color, min.Price, min.Id, rows.Count));
            }

            if (candidates.Count == 0)
            {
                if (_pricingOptions.Value.RequireSupplierPriceFromDb)
                {
                    throw new InvalidOperationException($"SupplierPrice: No supplier product found in VWareDB.Products for SKU {sku} across all suppliers while RequireSupplierPriceFromDb=true.");
                }

                _logger.Warning("SupplierPrice: No supplier product found for SKU {Sku} across all suppliers.", sku);
                return null;
            }

            var chosen = candidates.OrderBy(c => c.DbMinPriceToman).First();
            var dbMinPriceToman = chosen.DbMinPriceToman;
            var supplierPriceRial = dbMinPriceToman * _pricingOptions.Value.SupplierPriceMultiplier;
            var candidateSummary = string.Join(", ", candidates.Select(c => $"{c.Shop}:{c.DbMinPriceToman} Toman"));

            _logger.Information(
                "SupplierPrice: Selected global min supplier price {DbPriceToman} Toman -> {SupplierPriceRial} Rial from supplier {SupplierName} link {Link} for SKU {Sku}. Candidates={SupplierCount}. Prices={CandidateSummary}",
                dbMinPriceToman,
                supplierPriceRial,
                chosen.Shop,
                chosen.Link,
                sku,
                candidates.Count,
                candidateSummary);

            return supplierPriceRial;
        }

        private static string? GetCell(IReadOnlyList<object> row, int index)
        {
            if (row == null || index < 0 || index >= row.Count)
            {
                return null;
            }

            return row[index]?.ToString()?.Trim();
        }

        private static List<(Shop Shop, int LinkIndex, int ColorIndex)> BuildColumnLookup(SupplierPriceColumnsOptions columns)
        {
            return new List<(Shop Shop, int LinkIndex, int ColorIndex)>
            {
                (Shop.SnappShop, columns.SnappShopLink, columns.SnappShopColor),
                (Shop.Mobile140, columns.Mobile140Link, columns.Mobile140Color),
                (Shop.GooshiShop, columns.GooshiShopLink, columns.GooshiShopColor),
                (Shop.Lipak, columns.LipakLink, columns.LipakColor),
                (Shop.TechnoLife, columns.TechnoLifeLink, columns.TechnoLifeColor),
                (Shop.HamrahTel, columns.HamrahTelLink, columns.HamrahTelColor),
                (Shop.Farnaa, columns.FarnaaLink, columns.FarnaaColor),
                (Shop.Avaneed, columns.AvaneedLink, columns.AvaneedColor),
                (Shop.Barsam, columns.BarsamLink, columns.BarsamColor),
                (Shop.Ctelecom, columns.CtelecomLink, columns.CtelecomColor),
                (Shop.GooshiOnline, columns.GooshiOnlineLink, columns.GooshiOnlineColor),
                (Shop.Digikala, columns.DigikalaLink, columns.DigikalaColor),
                (Shop.GooshiPlaza, columns.GooshiPlazaLink, columns.GooshiPlazaColor),
                (Shop.TellStar, columns.TellStarLink, columns.TellStarColor),
                (Shop.HamrahSeeb, columns.HamrahSeebLink, columns.HamrahSeebColor),
                (Shop.PershiaMobile, columns.PershiaMobileLink, columns.PershiaMobileColor),
                (Shop.SanaHamrah, columns.SanaHamrahLink, columns.SanaHamrahColor),
                (Shop.Kalamik, columns.KalamikLink, columns.KalamikColor),
            };
        }

        private List<(Shop Shop, string Link, string? Color)> ResolveSuppliers(IReadOnlyList<object> row, string sku)
        {
            var suppliers = new List<(Shop Shop, string Link, string? Color)>();

            foreach (var entry in _supplierColumns)
            {
                var linkValue = GetCell(row, entry.LinkIndex);
                if (string.IsNullOrWhiteSpace(linkValue) || linkValue.Equals("#N/A", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var colorValue = GetCell(row, entry.ColorIndex);
                if (string.IsNullOrWhiteSpace(colorValue))
                {
                    colorValue = GetCell(row, _columns.SnappShopColor);
                }

                suppliers.Add((entry.Shop, linkValue.Trim(), string.IsNullOrWhiteSpace(colorValue) ? null : colorValue.Trim()));
            }

            if (suppliers.Count == 0)
            {
                _logger.Warning("SupplierPrice: No supplier link found for SKU {Sku}.", sku);
            }

            return suppliers;
        }
    }
}
