using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;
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
        string VariantMatchStatus,
        ColorMatchType ColorMatchType = ColorMatchType.NoMatch);

    public sealed class SupplierPriceSelector
    {
        private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);

        // Match status constants
        private const string MatchExactColor = "ExactColorOnly";
        private const string MatchExactColorWarranty = "ExactColor+Warranty";
        private const string MatchPartNumber = "PartNumberMatch";
        private const string MatchFallback = "LowestPriceFallback";
        private const string MatchNoPriced = "NoVariantPriced";
        private const string MatchNoColorMatch = "NoColorMatch";
        private const string MatchAliasColor = "AliasColorMatch";
        private const string MatchContainsColor = "ContainsColorMatch";
        private const string MatchTokenOverlap = "TokenOverlapMatch";
        private const string MatchSingleVariantFallback = "SingleVariantFallback";

        // Per-supplier color matching configurations
        // All suppliers default to relaxed matching (known to have color inconsistencies)
        private static readonly Dictionary<Shop, ColorMatchingConfig> ShopColorConfigs = new()
        {
            { Shop.Mobile140, ColorMatchingConfig.Relaxed },
            { Shop.GooshiOnline, ColorMatchingConfig.Relaxed },
            { Shop.GooshiShop, ColorMatchingConfig.Relaxed },
            { Shop.Zitro, ColorMatchingConfig.Relaxed },
            { Shop.Farnaa, ColorMatchingConfig.Relaxed },
            { Shop.Kalamik, ColorMatchingConfig.Relaxed },
            { Shop.Lipak, ColorMatchingConfig.Relaxed },
            { Shop.TechnoLife, ColorMatchingConfig.Relaxed },
            { Shop.HamrahTel, ColorMatchingConfig.Relaxed },
            { Shop.HamrahSeeb, ColorMatchingConfig.Relaxed },
            { Shop.GooshiPlaza, ColorMatchingConfig.Relaxed },
            { Shop.Barsam, ColorMatchingConfig.Relaxed },
            { Shop.Avaneed, ColorMatchingConfig.Relaxed },
            { Shop.Ctelecom, ColorMatchingConfig.Relaxed },
            { Shop.PershiaMobile, ColorMatchingConfig.Relaxed },
            { Shop.TellStar, ColorMatchingConfig.Relaxed },
            { Shop.SanaHamrah, ColorMatchingConfig.Relaxed },
            { Shop.Digikala, ColorMatchingConfig.Relaxed },
        };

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
                return new SupplierPriceSelection(null, null, "PARSE_FAILED", "no-products", MatchNoPriced, ColorMatchType.NoMatch);
            }

            // Get color matching config for this shop (default to relaxed)
            var colorConfig = GetColorConfigForShop(shop, preferExactColor);
            var colorMatcher = new ColorMatcher(colorConfig);

            var normalizedColor = string.IsNullOrWhiteSpace(color) ? mainColor.Trim() : color.Trim();
            var normalizedPartNumber = NormalizeToken(requestedPartNumber);

            // Filter to priced variants
            var priced = products
                .Where(p => GetFinalPriceValue(p).HasValue)
                .ToList();

            if (priced.Count == 0)
            {
                return new SupplierPriceSelection(null, null, "NOT_FOUND", "no-priced-variants", MatchNoPriced, ColorMatchType.NoMatch);
            }

            // Filter to in-stock variants
            var inStock = priced.Where(IsInStock).ToList();
            if (inStock.Count == 0)
            {
                var fallback = priced
                    .OrderBy(p => GetFinalPriceValue(p)!.Value)
                    .FirstOrDefault();

                return new SupplierPriceSelection(null, fallback, "OUT_OF_STOCK", "out-of-stock", MatchNoPriced, ColorMatchType.NoMatch);
            }

            // Try color matching using the new multi-step matcher
            var (colorMatchedVariant, colorMatchResult) = colorMatcher.SelectBestMatch(
                normalizedColor,
                inStock,
                p => p.Color);

            if (!colorMatchResult.IsMatch)
            {
                // No color match found
                var detail = ColorMatcher.GetStatusDetail(colorMatchResult.MatchType, colorMatchResult.MatchDetail);
                return new SupplierPriceSelection(null, null, "NOT_FOUND", detail, MatchNoColorMatch, ColorMatchType.NoMatch);
            }

            // We have color matches - filter to color-matched variants
            var colorMatchedVariants = FilterByColorMatch(inStock, normalizedColor, colorMatcher);
            if (colorMatchedVariants.Count == 0)
            {
                // Should not happen if colorMatchResult.IsMatch, but be safe
                colorMatchedVariants = new List<ProductShopViewModel> { colorMatchedVariant! };
            }

            // Apply warranty filter if requested
            var candidates = colorMatchedVariants;
            if (warrantyMonthsRequested.HasValue)
            {
                var warrantyMatches = colorMatchedVariants
                    .Where(p => ExtractWarrantyMonths(p.Warranty) == warrantyMonthsRequested.Value)
                    .ToList();

                if (warrantyMatches.Count > 0)
                {
                    candidates = warrantyMatches;
                }
                // If no warranty match, continue with color-matched variants (don't fail)
            }

            // Select best candidate considering part number and price
            var selection = SelectBestCandidate(candidates, normalizedColor, warrantyMonthsRequested, normalizedPartNumber, colorMatcher);
            if (selection == null)
            {
                var detail = ColorMatcher.GetStatusDetail(colorMatchResult.MatchType, colorMatchResult.MatchDetail);
                return new SupplierPriceSelection(null, null, "NOT_FOUND", detail, MatchNoPriced, colorMatchResult.MatchType);
            }

            var matchStatus = ResolveMatchStatus(selection, normalizedColor, warrantyMonthsRequested, normalizedPartNumber, colorMatchResult.MatchType);
            var purchasePrice = GetFinalPriceValue(selection.Product);
            if (!purchasePrice.HasValue || purchasePrice.Value <= 0)
            {
                var detail = ColorMatcher.GetStatusDetail(colorMatchResult.MatchType, colorMatchResult.MatchDetail);
                return new SupplierPriceSelection(null, selection.Product, "NOT_FOUND", "price-missing", MatchNoPriced, colorMatchResult.MatchType);
            }

            var statusDetail = ColorMatcher.GetStatusDetail(colorMatchResult.MatchType, colorMatchResult.MatchDetail);
            return new SupplierPriceSelection(purchasePrice.Value, selection.Product, "OK", statusDetail, matchStatus, colorMatchResult.MatchType);
        }

        private static ColorMatchingConfig GetColorConfigForShop(Shop shop, bool preferExactColorOverride)
        {
            // If caller explicitly requests exact match, use strict config
            if (preferExactColorOverride)
            {
                // Still allow fallback but require exact canonical match
                return new ColorMatchingConfig
                {
                    PreferExactColor = true,
                    AllowColorFallback = false,
                    MinTokenOverlapScore = 0.6
                };
            }

            // Use shop-specific config or default to relaxed
            if (ShopColorConfigs.TryGetValue(shop, out var config))
            {
                return config;
            }

            return ColorMatchingConfig.Relaxed;
        }

        private static List<ProductShopViewModel> FilterByColorMatch(
            IReadOnlyList<ProductShopViewModel> variants,
            string requestedColor,
            ColorMatcher matcher)
        {
            var matches = new List<ProductShopViewModel>();

            foreach (var variant in variants)
            {
                var result = matcher.Match(requestedColor, variant.Color);
                if (result.IsMatch)
                {
                    matches.Add(variant);
                }
            }

            return matches;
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
            ColorMatcher colorMatcher)
        {
            if (candidates.Count == 0)
            {
                return null;
            }

            var scored = candidates
                .Select((product, index) =>
                {
                    var colorResult = colorMatcher.Match(requestedColor, product.Color);
                    var colorScore = GetColorScore(colorResult);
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
                        GetFinalPriceValue(product),
                        colorResult.MatchType);
                })
                .OrderByDescending(x => x.TotalScore)
                .ThenBy(x => x.WarrantyDelta ?? int.MaxValue)
                .ThenBy(x => x.Price ?? long.MaxValue)
                .ThenBy(x => x.Index)
                .FirstOrDefault();

            return scored;
        }

        private static int GetColorScore(ColorMatchResult result)
        {
            if (!result.IsMatch)
            {
                return 0;
            }

            return result.MatchType switch
            {
                ColorMatchType.Canonical => 4,
                ColorMatchType.Alias => 3,
                ColorMatchType.Contains => 2,
                ColorMatchType.TokenOverlap => 1,
                ColorMatchType.Fallback => 0,
                _ => 0
            };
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
            string? requestedPartNumber,
            ColorMatchType colorMatchType)
        {
            var hasRequests = !string.IsNullOrWhiteSpace(requestedColor)
                              || warrantyMonthsRequested.HasValue
                              || !string.IsNullOrWhiteSpace(requestedPartNumber);

            if (!hasRequests)
            {
                return MatchFallback;
            }

            // Reflect the actual match type achieved
            if (selection.PartNumberScore >= 2)
            {
                return MatchPartNumber;
            }

            if (selection.ColorScore >= 4 && selection.WarrantyScore >= 2)
            {
                return MatchExactColorWarranty;
            }

            if (selection.ColorScore >= 4)
            {
                return MatchExactColor;
            }

            return colorMatchType switch
            {
                ColorMatchType.Alias => MatchAliasColor,
                ColorMatchType.Contains => MatchContainsColor,
                ColorMatchType.TokenOverlap => MatchTokenOverlap,
                ColorMatchType.Fallback => MatchSingleVariantFallback,
                _ => MatchFallback
            };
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

            return false;
        }

        private static string NormalizeToken(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private sealed record VariantScore(
            ProductShopViewModel Product,
            int Index,
            int TotalScore,
            int ColorScore,
            int WarrantyScore,
            int PartNumberScore,
            int? WarrantyDelta,
            long? Price,
            ColorMatchType MatchType = ColorMatchType.NoMatch);
    }
}
