using Application.Persistence;
using Domains.Enums;
using GiliX.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Core.Models;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiSupplierPriceProvider : ITapsiSupplierPriceProvider
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly TapsiSupplierSourcingOptions _sourcingOptions;
        private readonly SupplierPriceColumnsOptions _columns;
        private readonly ILogger _logger = Log.ForContext<TapsiSupplierPriceProvider>();
        private readonly List<(Shop Shop, int LinkIndex, int ColorIndex)> _supplierColumns;

        public TapsiSupplierPriceProvider(
            IServiceProvider serviceProvider,
            IOptions<TapsiPricingOptions> pricingOptions,
            IOptions<SupplierPriceColumnsOptions> columnsOptions,
            IOptions<TapsiSupplierSourcingOptions> sourcingOptions)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _pricingOptions = pricingOptions ?? throw new ArgumentNullException(nameof(pricingOptions));
            _columns = columnsOptions?.Value ?? new SupplierPriceColumnsOptions();
            _supplierColumns = BuildColumnLookup(_columns);
            _sourcingOptions = sourcingOptions?.Value ?? new TapsiSupplierSourcingOptions();
        }

        public async Task<SupplierPriceResult?> GetSupplierPriceAsync(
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

            var candidateAudits = new List<SupplierAuditCandidate>();
            var priceCandidates = new List<(Shop Shop, decimal PriceToman, string Link)>();

            foreach (var supplier in suppliers)
            {
                var candidate = new SupplierAuditCandidate
                {
                    SupplierName = supplier.Shop.ToString(),
                    IsActive = IsSupplierActive(supplier.Shop),
                    LinkPresent = true
                };

                if (!candidate.IsActive)
                {
                    candidate.Notes = "Supplier disabled in configuration.";
                    candidateAudits.Add(candidate);
                    continue;
                }

                if (_sourcingOptions.ExcludeSnappShopAsSupplier && supplier.Shop == Shop.SnappShop)
                {
                    candidate.Notes = "SnappShop is excluded from Tapsi pricing.";
                    candidateAudits.Add(candidate);
                    continue;
                }

                _logger.Information(
                    "SupplierPrice: Checking supplier {SupplierName} for SKU {Sku} link {Link}",
                    supplier.Shop,
                    sku,
                    supplier.Link);

                var normalizedLink = NormalizeLink(supplier.Link);
                if (string.IsNullOrWhiteSpace(normalizedLink))
                {
                    candidate.Notes = "Supplier row link could not be normalized.";
                    candidateAudits.Add(candidate);
                    continue;
                }

                // Select the latest crawled product row for this (Link, CrawlerId) as required
                var latestRow = await db.Products
                    .AsNoTracking()
                    .Where(p => p.Link == normalizedLink && p.CrawlerId == crawler.Id && p.IsInBox)
                    .OrderByDescending(p => p.InsertDateTime)
                    .FirstOrDefaultAsync(cancellationToken);

                candidate.DbRowsFound = latestRow != null;
                if (latestRow == null)
                {
                    candidate.Notes = "No matching product rows in VWareDB.";
                    candidateAudits.Add(candidate);
                    _logger.Warning(
                        "SupplierPrice: No Products row for supplier {SupplierName} link {Link} SKU {Sku}",
                        supplier.Shop,
                        normalizedLink,
                        sku);
                    continue;
                }

                // Freshness guard: skip if the latest row is older than configured freshness window (30 minutes)
                var nowUtc = GiliX.Common.Utility.Now;
                var age = nowUtc - latestRow.InsertDateTime;
                if (age > TimeSpan.FromMinutes(30))
                {
                    candidate.Notes = "Latest product row is stale.";
                    candidateAudits.Add(candidate);
                    _logger.Warning(
                        "SupplierPrice: STALE_SUPPLIER_PRICE - Supplier={SupplierName} SKU={Sku} Link={Link} InsertDateTime={InsertDateTime} Age={Age}",
                        supplier.Shop,
                        sku,
                        normalizedLink,
                        latestRow.InsertDateTime,
                        age);
                    continue;
                }

                // Use the latest row as the selected product (per strict selection rules)
                var selectedProduct = latestRow;
                var priceToman = GetProductPurchasePrice(selectedProduct, supplier.Shop);
                if (!priceToman.HasValue)
                {
                    candidate.Notes = "Latest product row lacked a usable price.";
                    candidateAudits.Add(candidate);
                    _logger.Warning(
                        "SupplierPrice: Selected latest product row for supplier {SupplierName} link {Link} SKU {Sku} but it had no usable price. InsertDateTime={InsertDateTime}",
                        supplier.Shop,
                        normalizedLink,
                        sku,
                        selectedProduct.InsertDateTime);    
                    continue;
                }

                candidate.MinPriceToman = priceToman.Value;
                candidateAudits.Add(candidate);
                priceCandidates.Add((supplier.Shop, priceToman.Value, normalizedLink));

                _logger.Information(
                    "SupplierPrice: Selected latest Products row for supplier {SupplierName} link {Link} SKU {Sku} SelectedPrice={Price} Toman InsertDateTime={InsertDateTime}",
                    supplier.Shop,
                    normalizedLink,
                    sku,
                    priceToman.Value,
                    selectedProduct.InsertDateTime);
            }

            if (priceCandidates.Count == 0)
            {
                var reason = _sourcingOptions.RequireAtLeastOneActiveSupplier
                    ? "RequireAtLeastOneActiveSupplier is true; skipping until an active supplier publishes a price."
                    : "No valid supplier price available; will skip this row.";
                var detailSummary = string.Join(", ", candidateAudits.Select(c =>
                    $"{c.SupplierName}:{(c.DbRowsFound ? (c.MinPriceToman?.ToString() ?? "unknown") : "no-data")}"));

                _logger.Warning(
                    "SupplierPrice: {Reason} SKU={Sku}. CandidateSummary={DetailSummary}",
                    reason,
                    sku,
                    detailSummary);

                return null;
            }

            var chosen = SelectCandidate(priceCandidates);
            var candidateSummary = string.Join(", ", priceCandidates.Select(c => $"{c.Shop}:{c.PriceToman} Toman"));
            var supplierPriceRial = chosen.PriceToman * _pricingOptions.Value.SupplierPriceMultiplier;

            _logger.Information(
                "SupplierPrice: Selected supplier {SupplierName} price {DbPriceToman} Toman -> {SupplierPriceRial} Rial for SKU {Sku}. Candidates={SupplierCount}. Summary={CandidateSummary}",
                chosen.Shop,
                chosen.PriceToman,
                supplierPriceRial,
                sku,
                priceCandidates.Count,
                candidateSummary);

            return new SupplierPriceResult
            {
                SupplierPriceRial = supplierPriceRial,
                ChosenPriceToman = chosen.PriceToman,
                ChosenSupplierName = chosen.Shop.ToString(),
                Candidates = candidateAudits
            };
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
                if (_sourcingOptions.ExcludeSnappShopAsSupplier && entry.Shop == Shop.SnappShop)
                {
                    continue;
                }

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

                var normalizedColor = string.IsNullOrWhiteSpace(colorValue) ? null : colorValue.Trim();
                suppliers.Add((entry.Shop, linkValue.Trim(), normalizedColor));
            }

            if (suppliers.Count == 0)
            {
                _logger.Warning("SupplierPrice: No supplier link found for SKU {Sku}.", sku);
            }

            return suppliers;
        }

        private static string? NormalizeLink(string link)
        {
            if (string.IsNullOrWhiteSpace(link))
            {
                return null;
            }

            return link.Trim().UrlCorrection();
        }

        private static Domains.Product? SelectProductVariant(List<Domains.Product> candidates, string? colorFilter, Shop shop)
        {
            var normalizedColor = string.IsNullOrWhiteSpace(colorFilter) ? null : colorFilter.Trim();
            var filtered = candidates
                .Where(p => MatchesColor(p.Color, normalizedColor))
                .Select(p => new { Product = p, Price = GetProductPurchasePrice(p, shop) })
                .Where(p => p.Price.HasValue)
                .OrderBy(p => p.Price!.Value)
                .ToList();

            if (filtered.Count == 0)
            {
                return null;
            }

            return filtered.First().Product;
        }

        private static bool MatchesColor(string? variantColor, string? filterColor)
        {
            if (string.IsNullOrWhiteSpace(filterColor))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(variantColor))
            {
                return false;
            }

            if (variantColor.Contains(filterColor, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private static decimal? GetProductPurchasePrice(Domains.Product product, Shop shop)
        {
            if (shop == Shop.GooshiOnline)
            {
                return product.Price > 0 ? product.Price : (decimal?)null;
            }

            if (product.PriceWithDiscount > 0)
            {
                return product.PriceWithDiscount;
            }

            if (product.Price > 0)
            {
                return product.Price;
            }

            return null;
        }

        private bool IsSupplierActive(Shop shop)
        {
            if (_sourcingOptions.Suppliers.TryGetValue(shop.ToString(), out var toggle))
            {
                return toggle.IsActive;
            }

            return true;
        }

        private (Shop Shop, decimal PriceToman, string Link) SelectCandidate(List<(Shop Shop, decimal PriceToman, string Link)> candidates)
        {
            if (string.IsNullOrWhiteSpace(_sourcingOptions.SelectionStrategy) ||
                _sourcingOptions.SelectionStrategy.Equals("MinPrice", StringComparison.OrdinalIgnoreCase))
            {
                return candidates.OrderBy(c => c.PriceToman).First();
            }

            _logger.Warning("SupplierPrice: Unknown selection strategy {Strategy}; falling back to MinPrice.", _sourcingOptions.SelectionStrategy);
            return candidates.OrderBy(c => c.PriceToman).First();
        }
    }
}
