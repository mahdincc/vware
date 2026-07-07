using System;
using System.Collections.Generic;

namespace VWare.Crawler.Service.Core.AI.Indexing
{
    /// <summary>
    /// Represents an indexed supplier product with extracted features for fast matching.
    /// </summary>
    public class SupplierProductIndex
    {
        public string Url { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Shop { get; set; } = string.Empty;

        // Common features
        public string? Brand { get; set; }
        public string? Category { get; set; }
        public string? Model { get; set; }
        public string? ModelNumber { get; set; }
        public string? Color { get; set; }

        // Mobile/Tablet specific
        public int? RamGb { get; set; }
        public int? StorageGb { get; set; }
        public string? Network { get; set; }
        public string? Variant { get; set; }

        // Accessory specific (Glass, Case, Cover)
        public string? CompatibleBrand { get; set; }
        public string? CompatibleModel { get; set; }
        public int? PackCount { get; set; }
        public string? Material { get; set; }

        // Audio specific (Headphone, Earphone)
        public string? AudioType { get; set; }
        public string? Connectivity { get; set; }

        // Watch specific
        public int? SizeMm { get; set; }

        // PowerBank specific
        public int? CapacityMah { get; set; }

        // Charger/Cable specific
        public int? Wattage { get; set; }
        public string? PortType { get; set; }
        public string? CableLength { get; set; }

        // Laptop specific
        public string? Cpu { get; set; }
        public string? Gpu { get; set; }
        public string? ScreenSize { get; set; }

        // Metadata
        public decimal? Price { get; set; }
        public bool InStock { get; set; }
        public DateTime IndexedAtUtc { get; set; } = DateTime.UtcNow;
        public double ExtractionConfidence { get; set; }

        /// <summary>
        /// Gets the lookup key for this product.
        /// For accessories, uses CompatibleBrand instead of Brand.
        /// </summary>
        public string LookupKey
        {
            get
            {
                // For accessories (glass, case), match by compatible phone brand/model
                if (IsAccessoryCategory())
                {
                    return $"{Category?.ToLowerInvariant()}|{(CompatibleBrand ?? Brand)?.ToLowerInvariant()}";
                }

                return $"{Category?.ToLowerInvariant()}|{Brand?.ToLowerInvariant()}";
            }
        }

        public string ModelKey => Model?.ToLowerInvariant() ?? string.Empty;

        public bool IsAccessoryCategory()
        {
            var cat = Category?.ToLowerInvariant();
            return cat is "glass" or "case" or "cover" or "screen-protector" or "tempered";
        }

        /// <summary>
        /// Creates a feature signature for this product.
        /// </summary>
        public string GetFeatureSignature()
        {
            var parts = new List<string>();

            if (!string.IsNullOrEmpty(Brand)) parts.Add(Brand);
            if (!string.IsNullOrEmpty(Model)) parts.Add(Model);

            var cat = Category?.ToLowerInvariant() ?? "";

            switch (cat)
            {
                case "mobile":
                case "tablet":
                    if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
                    if (RamGb.HasValue) parts.Add($"{RamGb}R");
                    if (!string.IsNullOrEmpty(Network)) parts.Add(Network);
                    if (!string.IsNullOrEmpty(Variant)) parts.Add(Variant);
                    break;

                case "glass":
                case "case":
                case "cover":
                    if (!string.IsNullOrEmpty(CompatibleBrand)) parts.Add($"for:{CompatibleBrand}");
                    if (!string.IsNullOrEmpty(CompatibleModel)) parts.Add(CompatibleModel);
                    if (PackCount.HasValue) parts.Add($"x{PackCount}");
                    if (!string.IsNullOrEmpty(Material)) parts.Add(Material);
                    break;

                case "headphone":
                case "earphone":
                    if (!string.IsNullOrEmpty(AudioType)) parts.Add(AudioType);
                    break;

                case "smartwatch":
                case "watch":
                    if (SizeMm.HasValue) parts.Add($"{SizeMm}mm");
                    break;

                case "powerbank":
                    if (CapacityMah.HasValue) parts.Add($"{CapacityMah}mAh");
                    break;

                case "charger":
                    if (Wattage.HasValue) parts.Add($"{Wattage}W");
                    if (!string.IsNullOrEmpty(PortType)) parts.Add(PortType);
                    break;

                case "laptop":
                    if (!string.IsNullOrEmpty(Cpu)) parts.Add(Cpu);
                    if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
                    if (RamGb.HasValue) parts.Add($"{RamGb}R");
                    break;
            }

            return string.Join(" ", parts);
        }
    }

    /// <summary>
    /// Collection of indexed supplier products with lookup capabilities.
    /// </summary>
    public class SupplierProductIndexCollection
    {
        public string Shop { get; set; } = string.Empty;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public int TotalUrls { get; set; }
        public int IndexedCount { get; set; }
        public int FailedCount { get; set; }
        public List<SupplierProductIndex> Products { get; set; } = new();

        // Lookup indexes built after loading
        private Dictionary<string, List<SupplierProductIndex>>? _byLookupKey;

        public void BuildIndexes()
        {
            _byLookupKey = new Dictionary<string, List<SupplierProductIndex>>(StringComparer.OrdinalIgnoreCase);

            foreach (var product in Products)
            {
                var key = product.LookupKey;
                if (!_byLookupKey.TryGetValue(key, out var list))
                {
                    list = new List<SupplierProductIndex>();
                    _byLookupKey[key] = list;
                }
                list.Add(product);
            }
        }

        public IReadOnlyList<SupplierProductIndex> FindByBrandCategory(string? category, string? brand)
        {
            if (_byLookupKey == null)
                BuildIndexes();

            var key = $"{category?.ToLowerInvariant()}|{brand?.ToLowerInvariant()}";
            return _byLookupKey!.TryGetValue(key, out var list) ? list : Array.Empty<SupplierProductIndex>();
        }

        /// <summary>
        /// Find products for accessories by compatible model.
        /// </summary>
        public IReadOnlyList<SupplierProductIndex> FindAccessoriesForModel(string? compatibleBrand, string? compatibleModel)
        {
            if (_byLookupKey == null)
                BuildIndexes();

            var results = new List<SupplierProductIndex>();

            // Search in glass, case, cover categories
            var accessoryCategories = new[] { "glass", "case", "cover" };
            foreach (var cat in accessoryCategories)
            {
                var key = $"{cat}|{compatibleBrand?.ToLowerInvariant()}";
                if (_byLookupKey!.TryGetValue(key, out var list))
                {
                    // Filter by compatible model if specified
                    foreach (var product in list)
                    {
                        if (string.IsNullOrEmpty(compatibleModel) ||
                            (product.CompatibleModel?.Contains(compatibleModel, StringComparison.OrdinalIgnoreCase) == true))
                        {
                            results.Add(product);
                        }
                    }
                }
            }

            return results;
        }

        /// <summary>
        /// Get category distribution in the index.
        /// </summary>
        public Dictionary<string, int> GetCategoryDistribution()
        {
            var distribution = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var product in Products)
            {
                var category = product.Category ?? "Unknown";
                distribution.TryGetValue(category, out var count);
                distribution[category] = count + 1;
            }

            return distribution;
        }
    }
}
