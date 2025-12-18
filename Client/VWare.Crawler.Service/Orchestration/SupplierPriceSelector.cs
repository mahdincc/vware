using System.Text.RegularExpressions;
using Domains.Enums;
using Domains.ViewModels;
using GiliX.Common;
using VWare.Calculator.Service.Infrastructure;

namespace VWare.Crawler.Service.Orchestration
{
    public sealed record SupplierPriceSelection(
        decimal? Price,
        ProductShopViewModel? SelectedProduct,
        string StatusCode,
        string? Detail);

    public sealed class SupplierPriceSelector
    {
        private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);

        public SupplierPriceSelection Select(
            Shop shop,
            string mainColor,
            string color,
            bool preferExactColor,
            string? warrantyText,
            int? warrantyMonthsRequested,
            IReadOnlyList<ProductShopViewModel> products)
        {
            if (products == null || products.Count == 0)
            {
                return new SupplierPriceSelection(null, null, "PARSE_FAILED", "no-products");
            }

            var normalizedColor = string.IsNullOrWhiteSpace(color) ? mainColor.Trim() : color.Trim();
            if (string.IsNullOrWhiteSpace(normalizedColor))
            {
                return new SupplierPriceSelection(null, null, "VARIANT_MISMATCH", "missing-color");
            }

            var candidates = products
                .Where(x => !string.IsNullOrWhiteSpace(x.Color) &&
                            MatchesColor(x.Color!, normalizedColor, preferExactColor) &&
                            x.IsInBox &&
                            GetProductPriceValue(x).HasValue)
                .ToList();

            if (candidates.Count == 0)
            {
                var availableColors = products
                    .Where(p => !string.IsNullOrWhiteSpace(p.Color))
                    .Select(p => p.Color!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(6)
                    .ToList();

                var detail = availableColors.Count > 0
                    ? $"colors: {string.Join(", ", availableColors)}"
                    : "colors: none";

                return new SupplierPriceSelection(null, null, "VARIANT_MISMATCH", detail);
            }

            if (warrantyMonthsRequested.HasValue)
            {
                var matches = candidates
                    .Where(p => ExtractWarrantyMonths(p.Warranty) == warrantyMonthsRequested.Value)
                    .ToList();

                if (matches.Count == 0)
                {
                    var availableMonths = candidates
                        .Select(p => ExtractWarrantyMonths(p.Warranty))
                        .Where(m => m.HasValue)
                        .Select(m => m!.Value)
                        .Distinct()
                        .OrderBy(m => m)
                        .Take(6)
                        .ToList();

                    var detail = availableMonths.Count > 0
                        ? $"months: {string.Join(", ", availableMonths)}"
                        : "months: none";

                    return new SupplierPriceSelection(null, null, "VARIANT_MISMATCH", detail);
                }

                candidates = matches;
            }

            var selected = candidates
                .OrderBy(p => GetProductPriceValue(p)!.Value)
                .FirstOrDefault();

            if (selected == null)
            {
                return new SupplierPriceSelection(null, null, "NOT_FOUND", "no-candidate");
            }

            var purchasePrice = GetProductPriceValue(selected);
            if (!purchasePrice.HasValue || purchasePrice.Value <= 0)
            {
                return new SupplierPriceSelection(null, selected, "NOT_FOUND", "price-missing");
            }

            return new SupplierPriceSelection(purchasePrice.Value, selected, "OK", null);
        }

        private static long? GetProductPriceValue(ProductShopViewModel product)
        {
            if (product.PriceWithDiscount > 0) return product.PriceWithDiscount;
            if (product.Price > 0) return product.Price;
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

        private static bool MatchesColor(string variantColor, string colorFilter, bool preferExact)
        {
            if (string.IsNullOrWhiteSpace(variantColor) || string.IsNullOrWhiteSpace(colorFilter))
                return false;

            if (preferExact)
            {
                return string.Equals(
                    variantColor.Trim(),
                    colorFilter.Trim(),
                    StringComparison.OrdinalIgnoreCase);
            }

            if (variantColor.Contains(colorFilter, StringComparison.OrdinalIgnoreCase))
                return true;

            if (ColorAliasDictionary.Aliases.TryGetValue(colorFilter, out var aliasList))
            {
                foreach (var alias in aliasList)
                {
                    if (variantColor.Contains(alias, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }
    }
}
