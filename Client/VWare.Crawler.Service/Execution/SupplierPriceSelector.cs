using System.Text.RegularExpressions;
using Domains.Enums;
using Domains.ViewModels;
using GiliX.Common;
using VWare.Calculator.Service.Infrastructure;

namespace VWare.Crawler.Service.Execution
{
    public sealed record SupplierPriceSelection(
        decimal? Price,
        ProductShopViewModel? SelectedProduct,
        string StatusCode,
        string? Detail,
        string VariantMatchStatus);

    public sealed class SupplierPriceSelector
    {
        private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);
        private const string MatchExactColor = "ExactColorOnly";
        private const string MatchExactColorWarranty = "ExactColor+Warranty";
        private const string MatchPartNumber = "PartNumberMatch";
        private const string MatchFallback = "LowestPriceFallback";
        private const string MatchNoPriced = "NoVariantPriced";

        public SupplierPriceSelection Select(
            Shop shop,
            string mainColor,
            string color,
            bool preferExactColor,
            string? warrantyText,
            int? warrantyMonthsRequested,
            string? requestedPartNumber,
            IReadOnlyList<ProductShopViewModel> products)
        {
            if (products == null || products.Count == 0)
            {
                return new SupplierPriceSelection(null, null, "PARSE_FAILED", "no-products", MatchNoPriced);
            }

            var normalizedColor = string.IsNullOrWhiteSpace(color) ? mainColor.Trim() : color.Trim();
            var normalizedPartNumber = NormalizeToken(requestedPartNumber);

            var priced = products
                .Where(p => GetFinalPriceValue(p).HasValue)
                .ToList();

            if (priced.Count == 0)
            {
                return new SupplierPriceSelection(null, null, "NOT_FOUND", "no-priced-variants", MatchNoPriced);
            }

            var inStock = priced.Where(IsInStock).ToList();
            if (inStock.Count == 0)
            {
                var fallback = priced
                    .OrderBy(p => GetFinalPriceValue(p)!.Value)
                    .FirstOrDefault();

                return new SupplierPriceSelection(null, fallback, "OUT_OF_STOCK", "out-of-stock", MatchNoPriced);
            }

            var candidates = inStock;
            if (!string.IsNullOrWhiteSpace(normalizedColor) && preferExactColor)
            {
                var exactColorMatches = candidates
                    .Where(p => IsExactColorMatch(p.Color, normalizedColor))
                    .ToList();

                if (exactColorMatches.Count > 0)
                {
                    candidates = exactColorMatches;
                }
            }

            var selection = SelectBestCandidate(candidates, normalizedColor, warrantyMonthsRequested, normalizedPartNumber, preferExactColor);
            if (selection == null)
            {
                return new SupplierPriceSelection(null, null, "NOT_FOUND", "no-candidate", MatchNoPriced);
            }

            var matchStatus = ResolveMatchStatus(selection, normalizedColor, warrantyMonthsRequested, normalizedPartNumber);
            var purchasePrice = GetFinalPriceValue(selection.Product);
            if (!purchasePrice.HasValue || purchasePrice.Value <= 0)
            {
                return new SupplierPriceSelection(null, selection.Product, "NOT_FOUND", "price-missing", MatchNoPriced);
            }

            return new SupplierPriceSelection(purchasePrice.Value, selection.Product, "OK", null, matchStatus);
        }

        private static long? GetFinalPriceValue(ProductShopViewModel product)
        {
            if (product.PriceWithDiscount > 0)
            {
                return product.PriceWithDiscount;
            }

            return product.Price > 0 ? product.Price : null;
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

        private static VariantScore? SelectBestCandidate(
            IReadOnlyList<ProductShopViewModel> candidates,
            string requestedColor,
            int? warrantyMonthsRequested,
            string? requestedPartNumber,
            bool preferExactColor)
        {
            if (candidates.Count == 0)
            {
                return null;
            }

            var scored = candidates
                .Select((product, index) =>
                {
                    var colorScore = GetColorScore(product.Color, requestedColor, preferExactColor);
                    var warrantyScore = GetWarrantyScore(product, warrantyMonthsRequested, out var warrantyDelta);
                    var partScore = GetPartNumberScore(product.PartNumber, requestedPartNumber);
                    var totalScore = (colorScore * 100) + (warrantyScore * 10) + partScore;

                    return new VariantScore(
                        product,
                        index,
                        totalScore,
                        colorScore,
                        warrantyScore,
                        partScore,
                        warrantyDelta,
                        GetFinalPriceValue(product));
                })
                .OrderByDescending(x => x.TotalScore)
                .ThenBy(x => x.WarrantyDelta ?? int.MaxValue)
                .ThenBy(x => x.Price ?? long.MaxValue)
                .ThenBy(x => x.Index)
                .FirstOrDefault();

            return scored;
        }

        private static int GetColorScore(string? variantColor, string requestedColor, bool preferExactColor)
        {
            if (string.IsNullOrWhiteSpace(requestedColor) || string.IsNullOrWhiteSpace(variantColor))
            {
                return 0;
            }

            if (IsExactColorMatch(variantColor, requestedColor))
            {
                return 3;
            }

            if (preferExactColor)
            {
                return 0;
            }

            if (HasAliasColorMatch(variantColor, requestedColor))
            {
                return 2;
            }

            return variantColor.Contains(requestedColor, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        private static bool HasAliasColorMatch(string variantColor, string requestedColor)
        {
            if (ColorAliasDictionary.Aliases.TryGetValue(requestedColor, out var aliasList))
            {
                foreach (var alias in aliasList)
                {
                    if (!string.IsNullOrWhiteSpace(alias) &&
                        variantColor.Contains(alias, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            if (ColorAliasDictionary.Aliases.TryGetValue(variantColor, out var reverseAliasList))
            {
                foreach (var alias in reverseAliasList)
                {
                    if (!string.IsNullOrWhiteSpace(alias) &&
                        alias.Contains(requestedColor, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static int GetWarrantyScore(ProductShopViewModel product, int? warrantyMonthsRequested, out int? warrantyDelta)
        {
            warrantyDelta = null;
            if (!warrantyMonthsRequested.HasValue)
            {
                return 0;
            }

            var months = ExtractWarrantyMonths(product.Warranty);
            if (!months.HasValue)
            {
                return 0;
            }

            warrantyDelta = Math.Abs(months.Value - warrantyMonthsRequested.Value);
            return months.Value == warrantyMonthsRequested.Value ? 2 : 1;
        }

        private static int GetPartNumberScore(string? partNumber, string? requestedPartNumber)
        {
            if (string.IsNullOrWhiteSpace(partNumber) || string.IsNullOrWhiteSpace(requestedPartNumber))
            {
                return 0;
            }

            if (string.Equals(partNumber.Trim(), requestedPartNumber.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            return partNumber.Contains(requestedPartNumber, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        private static string ResolveMatchStatus(
            VariantScore selection,
            string requestedColor,
            int? warrantyMonthsRequested,
            string? requestedPartNumber)
        {
            var hasRequests = !string.IsNullOrWhiteSpace(requestedColor)
                              || warrantyMonthsRequested.HasValue
                              || !string.IsNullOrWhiteSpace(requestedPartNumber);

            if (!hasRequests)
            {
                return MatchFallback;
            }

            if (selection.ColorScore >= 3 && selection.WarrantyScore >= 2)
            {
                return MatchExactColorWarranty;
            }

            if (selection.PartNumberScore >= 2)
            {
                return MatchPartNumber;
            }

            if (selection.ColorScore >= 3)
            {
                return MatchExactColor;
            }

            return MatchFallback;
        }

        private static bool IsInStock(ProductShopViewModel product)
        {
            if (product.IsInBox)
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(product.Status))
            {
                var normalized = product.Status.Trim();
                if (normalized.Contains("out", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (normalized.Contains("in", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return true;
        }

        private static string NormalizeToken(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static bool IsExactColorMatch(string? variantColor, string colorFilter)
        {
            if (string.IsNullOrWhiteSpace(variantColor) || string.IsNullOrWhiteSpace(colorFilter))
            {
                return false;
            }

            return string.Equals(
                variantColor.Trim(),
                colorFilter.Trim(),
                StringComparison.OrdinalIgnoreCase);
        }

        private sealed record VariantScore(
            ProductShopViewModel Product,
            int Index,
            int TotalScore,
            int ColorScore,
            int WarrantyScore,
            int PartNumberScore,
            int? WarrantyDelta,
            long? Price);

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
