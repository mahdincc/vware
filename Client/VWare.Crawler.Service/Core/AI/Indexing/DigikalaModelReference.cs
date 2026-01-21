using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VWare.Crawler.Service.Core.AI.Indexing
{
    /// <summary>
    /// Represents a product from Digikala's reference dataset with category-specific attributes.
    /// </summary>
    public class DigikalaReferenceProduct
    {
        public int ProductId { get; set; }

        /// <summary>Persian title from Digikala.</summary>
        public string TitleFa { get; set; } = string.Empty;

        /// <summary>English title from Digikala.</summary>
        public string TitleEn { get; set; } = string.Empty;

        /// <summary>Brand code extracted from URL (e.g., "samsung", "xiaomi", "maya-maahak").</summary>
        public string BrandCode { get; set; } = string.Empty;

        /// <summary>Brand name in Persian.</summary>
        public string BrandFa { get; set; } = string.Empty;

        /// <summary>Brand name in English.</summary>
        public string BrandEn { get; set; } = string.Empty;

        /// <summary>Category slug from URL (e.g., "mobile-phone", "gold-coin-bullion-molten-gold").</summary>
        public string CategorySlug { get; set; } = string.Empty;

        /// <summary>Category code from data_layer (e.g., "mobile-phone").</summary>
        public string CategoryCode { get; set; } = string.Empty;

        /// <summary>Sub-category from data_layer item_category2.</summary>
        public string? SubCategory { get; set; }

        /// <summary>Sub-category from data_layer item_category3.</summary>
        public string? SubCategory2 { get; set; }

        /// <summary>Extracted model name (e.g., "Galaxy S24 Ultra", "iPhone 15 Pro").</summary>
        public string Model { get; set; } = string.Empty;

        /// <summary>Model variant (e.g., "Pro", "Ultra", "Lite").</summary>
        public string? Variant { get; set; }

        /// <summary>Product URL on Digikala.</summary>
        public string Url { get; set; } = string.Empty;

        /// <summary>Selling price in Rials.</summary>
        public long? PriceRials { get; set; }

        /// <summary>Product status (e.g., "marketable", "out_of_stock").</summary>
        public string? Status { get; set; }

        /// <summary>Rating score (0-100).</summary>
        public double? Rating { get; set; }

        /// <summary>Number of reviews.</summary>
        public int? ReviewCount { get; set; }

        /// <summary>Main product image URL.</summary>
        public string? ImageUrl { get; set; }

        #region Mobile/Tablet/Laptop Attributes
        /// <summary>Storage capacity in GB (Mobile, Tablet, Laptop, Console).</summary>
        public int? StorageGb { get; set; }

        /// <summary>RAM in GB (Mobile, Tablet, Laptop).</summary>
        public int? RamGb { get; set; }

        /// <summary>Screen size in inches (Tablet, Laptop).</summary>
        public double? ScreenSizeInch { get; set; }
        #endregion

        #region Laptop-specific Attributes
        /// <summary>CPU model (Laptop). E.g., "Core i7 13650HX", "M4"</summary>
        public string? Cpu { get; set; }

        /// <summary>GPU model (Laptop). E.g., "RTX 5090 24GB"</summary>
        public string? Gpu { get; set; }

        /// <summary>Display refresh rate in Hz (Laptop).</summary>
        public int? RefreshRateHz { get; set; }

        /// <summary>Display resolution (Laptop). E.g., "FHD", "QHD", "4K"</summary>
        public string? Resolution { get; set; }

        /// <summary>RAM type (Laptop). E.g., "DDR5 4800MHz"</summary>
        public string? RamType { get; set; }
        #endregion

        #region Speaker/Audio Attributes
        /// <summary>Power output in Watts (Speaker).</summary>
        public int? PowerWatt { get; set; }

        /// <summary>Speaker type (Speaker). E.g., "Portable", "Desktop", "Gaming", "Soundbar"</summary>
        public string? SpeakerType { get; set; }

        /// <summary>Headphone/Earphone type. E.g., "Bluetooth", "Wired", "Gaming", "TWS"</summary>
        public string? AudioType { get; set; }
        #endregion

        #region PowerBank/Charger Attributes
        /// <summary>Battery capacity in mAh (PowerBank).</summary>
        public int? CapacityMah { get; set; }

        /// <summary>Charger type. E.g., "Wall", "Car"</summary>
        public string? ChargerType { get; set; }

        /// <summary>Number of charging ports (Charger).</summary>
        public int? PortCount { get; set; }
        #endregion

        #region Keyboard Attributes
        /// <summary>Keyboard switch type. E.g., "Mechanical", "Membrane"</summary>
        public string? SwitchType { get; set; }

        /// <summary>Keyboard size. E.g., "Full Size", "Tenkeyless", "60%"</summary>
        public string? KeyboardSize { get; set; }

        /// <summary>Lighting type. E.g., "RGB", "Single Color", "None"</summary>
        public string? Lighting { get; set; }
        #endregion

        #region Smartwatch Attributes
        /// <summary>Watch/Band size in mm (Smartwatch).</summary>
        public int? SizeMm { get; set; }

        /// <summary>Band type. E.g., "Silicone", "Leather", "Metal"</summary>
        public string? BandType { get; set; }
        #endregion

        #region ExternalHDD Attributes
        /// <summary>Storage capacity in TB (ExternalHDD).</summary>
        public double? CapacityTb { get; set; }

        /// <summary>USB interface type. E.g., "USB Type-A 3.2", "USB-C"</summary>
        public string? UsbInterface { get; set; }
        #endregion

        #region Camera Attributes
        /// <summary>Camera resolution in megapixels (Camera, Tablet).</summary>
        public int? ResolutionMp { get; set; }

        /// <summary>Lens specification. E.g., "18-55mm", "50mm F1.8"</summary>
        public string? LensSpec { get; set; }
        #endregion

        #region Console Attributes
        /// <summary>Console region. E.g., "Europe", "USA", "Asia"</summary>
        public string? Region { get; set; }
        #endregion

        #region GoldCoin Attributes
        /// <summary>Gold weight in grams.</summary>
        public double? WeightGram { get; set; }

        /// <summary>Gold purity (Ayar). E.g., 24, 22, 18</summary>
        public int? Purity { get; set; }
        #endregion

        /// <summary>
        /// Creates a normalized lookup key for matching.
        /// Format: "brand|model" in lowercase.
        /// </summary>
        public string GetLookupKey()
        {
            return $"{BrandCode}|{NormalizeModel(Model)}".ToLowerInvariant();
        }

        /// <summary>
        /// Creates a spec signature for matching products with same specs.
        /// Category-aware signature generation.
        /// </summary>
        public string GetSpecSignature()
        {
            var parts = new List<string>();

            // Common attributes
            if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
            if (RamGb.HasValue) parts.Add($"{RamGb}R");

            // Laptop/Tablet
            if (ScreenSizeInch.HasValue) parts.Add($"{ScreenSizeInch}\"");

            // PowerBank
            if (CapacityMah.HasValue) parts.Add($"{CapacityMah}mAh");

            // Charger/PowerBank
            if (PowerWatt.HasValue) parts.Add($"{PowerWatt}W");

            // Smartwatch
            if (SizeMm.HasValue) parts.Add($"{SizeMm}mm");

            // ExternalHDD
            if (CapacityTb.HasValue) parts.Add($"{CapacityTb}TB");

            // GoldCoin
            if (WeightGram.HasValue) parts.Add($"{WeightGram}g");
            if (Purity.HasValue) parts.Add($"{Purity}K");

            return string.Join("-", parts);
        }

        private static string NormalizeModel(string model)
        {
            if (string.IsNullOrEmpty(model)) return string.Empty;
            // Remove extra spaces and normalize
            var normalized = Regex.Replace(model.Trim(), @"\s+", " ");
            return normalized.ToLowerInvariant();
        }
    }

    /// <summary>
    /// Collection of Digikala reference products with lookup capabilities.
    /// </summary>
    public class DigikalaReferenceIndex
    {
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public string Category { get; set; } = string.Empty;
        public int TotalProducts { get; set; }
        public int TotalPages { get; set; }
        public List<DigikalaReferenceProduct> Products { get; set; } = new();

        // Lookup indexes
        private Dictionary<string, List<DigikalaReferenceProduct>>? _byBrand;
        private Dictionary<string, DigikalaReferenceProduct>? _byLookupKey;
        private Dictionary<string, List<DigikalaReferenceProduct>>? _byModelToken;

        /// <summary>
        /// Builds internal lookup indexes for fast searching.
        /// </summary>
        public void BuildIndexes()
        {
            _byBrand = new Dictionary<string, List<DigikalaReferenceProduct>>(StringComparer.OrdinalIgnoreCase);
            _byLookupKey = new Dictionary<string, DigikalaReferenceProduct>(StringComparer.OrdinalIgnoreCase);
            _byModelToken = new Dictionary<string, List<DigikalaReferenceProduct>>(StringComparer.OrdinalIgnoreCase);

            foreach (var product in Products)
            {
                // Index by brand
                if (!string.IsNullOrEmpty(product.BrandCode))
                {
                    if (!_byBrand.TryGetValue(product.BrandCode, out var brandList))
                    {
                        brandList = new List<DigikalaReferenceProduct>();
                        _byBrand[product.BrandCode] = brandList;
                    }
                    brandList.Add(product);
                }

                // Index by lookup key (brand|model)
                var lookupKey = product.GetLookupKey();
                if (!_byLookupKey.ContainsKey(lookupKey))
                {
                    _byLookupKey[lookupKey] = product;
                }

                // Index by model tokens for fuzzy matching
                var modelTokens = ExtractModelTokens(product.Model);
                foreach (var token in modelTokens)
                {
                    if (!_byModelToken.TryGetValue(token, out var tokenList))
                    {
                        tokenList = new List<DigikalaReferenceProduct>();
                        _byModelToken[token] = tokenList;
                    }
                    tokenList.Add(product);
                }
            }
        }

        /// <summary>
        /// Finds a product by exact brand and model match.
        /// </summary>
        public DigikalaReferenceProduct? FindExact(string brandCode, string model)
        {
            EnsureIndexes();
            var key = $"{brandCode}|{model}".ToLowerInvariant();
            return _byLookupKey!.TryGetValue(key, out var product) ? product : null;
        }

        /// <summary>
        /// Finds all products for a brand.
        /// </summary>
        public IReadOnlyList<DigikalaReferenceProduct> FindByBrand(string brandCode)
        {
            EnsureIndexes();
            return _byBrand!.TryGetValue(brandCode, out var list) ? list : Array.Empty<DigikalaReferenceProduct>();
        }

        /// <summary>
        /// Finds products matching a model token (for fuzzy matching).
        /// </summary>
        public IReadOnlyList<DigikalaReferenceProduct> FindByModelToken(string token)
        {
            EnsureIndexes();
            return _byModelToken!.TryGetValue(token, out var list) ? list : Array.Empty<DigikalaReferenceProduct>();
        }

        /// <summary>
        /// Finds the best matching product for a given title.
        /// </summary>
        public DigikalaReferenceProduct? FindBestMatch(string title, string? brandHint = null)
        {
            EnsureIndexes();

            var titleLower = title.ToLowerInvariant();
            var tokens = ExtractModelTokens(title);

            DigikalaReferenceProduct? bestMatch = null;
            int bestScore = 0;

            // If brand hint provided, narrow search
            IEnumerable<DigikalaReferenceProduct> candidates;
            if (!string.IsNullOrEmpty(brandHint) && _byBrand!.TryGetValue(brandHint, out var brandProducts))
            {
                candidates = brandProducts;
            }
            else
            {
                // Search by tokens
                var tokenCandidates = new HashSet<DigikalaReferenceProduct>();
                foreach (var token in tokens.Take(5)) // Limit to top 5 tokens
                {
                    if (_byModelToken!.TryGetValue(token, out var tokenProducts))
                    {
                        foreach (var p in tokenProducts.Take(50)) // Limit per token
                        {
                            tokenCandidates.Add(p);
                        }
                    }
                }
                candidates = tokenCandidates;
            }

            foreach (var product in candidates)
            {
                var score = CalculateMatchScore(title, titleLower, product);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestMatch = product;
                }
            }

            // Require minimum score
            return bestScore >= 3 ? bestMatch : null;
        }

        /// <summary>
        /// Gets all unique brands in the index.
        /// </summary>
        public IReadOnlyDictionary<string, string> GetBrandDictionary()
        {
            return Products
                .Where(p => !string.IsNullOrEmpty(p.BrandCode) && !string.IsNullOrEmpty(p.BrandEn))
                .GroupBy(p => p.BrandCode.ToLowerInvariant())
                .ToDictionary(
                    g => g.Key,
                    g => g.First().BrandEn,
                    StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Gets all unique models for a brand.
        /// </summary>
        public IReadOnlyList<string> GetModelsForBrand(string brandCode)
        {
            EnsureIndexes();
            if (!_byBrand!.TryGetValue(brandCode, out var products))
                return Array.Empty<string>();

            return products
                .Select(p => p.Model)
                .Where(m => !string.IsNullOrEmpty(m))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(m => m)
                .ToList();
        }

        private void EnsureIndexes()
        {
            if (_byBrand == null || _byLookupKey == null || _byModelToken == null)
            {
                BuildIndexes();
            }
        }

        private static List<string> ExtractModelTokens(string model)
        {
            if (string.IsNullOrEmpty(model)) return new List<string>();

            // Extract significant tokens (alphanumeric sequences)
            var matches = Regex.Matches(model, @"[A-Za-z]+\d+[A-Za-z]*|\d+[A-Za-z]+|[A-Za-z]{2,}|\d+");
            return matches
                .Select(m => m.Value.ToLowerInvariant())
                .Where(t => t.Length >= 2)
                .Distinct()
                .ToList();
        }

        private static int CalculateMatchScore(string title, string titleLower, DigikalaReferenceProduct product)
        {
            int score = 0;

            // Check brand match
            if (!string.IsNullOrEmpty(product.BrandEn) &&
                titleLower.Contains(product.BrandEn.ToLowerInvariant()))
            {
                score += 2;
            }
            else if (!string.IsNullOrEmpty(product.BrandFa) &&
                     title.Contains(product.BrandFa))
            {
                score += 2;
            }

            // Check model match
            if (!string.IsNullOrEmpty(product.Model))
            {
                var modelLower = product.Model.ToLowerInvariant();
                if (titleLower.Contains(modelLower))
                {
                    score += 5;
                }
                else
                {
                    // Check model tokens
                    var modelTokens = ExtractModelTokens(product.Model);
                    var matchedTokens = modelTokens.Count(t => titleLower.Contains(t));
                    score += matchedTokens;
                }
            }

            // Check specs match
            if (product.StorageGb.HasValue)
            {
                var storagePattern = $@"\b{product.StorageGb}\s*(?:gb|گیگ)";
                if (Regex.IsMatch(title, storagePattern, RegexOptions.IgnoreCase))
                {
                    score += 1;
                }
            }

            if (product.RamGb.HasValue)
            {
                var ramPattern = $@"(?:ram|رم)\s*{product.RamGb}|{product.RamGb}\s*(?:gb\s*)?(?:ram|رم)";
                if (Regex.IsMatch(title, ramPattern, RegexOptions.IgnoreCase))
                {
                    score += 1;
                }
            }

            return score;
        }
    }
}
