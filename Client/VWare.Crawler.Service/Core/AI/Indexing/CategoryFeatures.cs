using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VWare.Crawler.Service.Core.AI.Indexing
{
    /// <summary>
    /// Category-specific product features for accurate matching.
    /// </summary>
    public class CategoryFeatures
    {
        public string Category { get; set; } = string.Empty;
        public string? Brand { get; set; }
        public string? Model { get; set; }
        public double ExtractionConfidence { get; set; } = 5.0;

        // Mobile/Tablet specific
        public int? RamGb { get; set; }
        public int? StorageGb { get; set; }
        public string? Network { get; set; }  // 4G, 5G
        public string? Color { get; set; }
        public string? Variant { get; set; }  // Pro, Plus, Ultra, Lite

        // Glass/Case specific (accessory for a phone model)
        public string? CompatibleBrand { get; set; }
        public string? CompatibleModel { get; set; }
        public int? PackCount { get; set; }  // Pack of 2, Pack of 10
        public string? Material { get; set; }  // Tempered, Hydrogel, Silicone, Leather

        // Headphone/Earphone specific
        public string? AudioType { get; set; }  // Wireless, Wired, TWS
        public string? Connectivity { get; set; }  // Bluetooth, AUX, USB

        // Smartwatch specific
        public int? SizeMm { get; set; }  // 41mm, 45mm

        // PowerBank specific
        public int? CapacityMah { get; set; }  // 10000mAh, 20000mAh

        // Charger/Cable specific
        public int? Wattage { get; set; }  // 20W, 65W
        public string? PortType { get; set; }  // USB-C, Lightning, Micro-USB
        public string? CableLength { get; set; }  // 1m, 2m

        // Laptop specific
        public string? Cpu { get; set; }
        public string? Gpu { get; set; }
        public string? ScreenSize { get; set; }  // 14", 15.6"

        /// <summary>
        /// Creates a lookup key for matching products of the same type.
        /// </summary>
        public string GetLookupKey()
        {
            // For accessories, use compatible brand/model
            if (IsAccessoryCategory())
            {
                return $"{Category}|{CompatibleBrand ?? Brand}|{CompatibleModel ?? Model}".ToLowerInvariant();
            }

            return $"{Category}|{Brand}".ToLowerInvariant();
        }

        /// <summary>
        /// Creates a matching signature for comparison.
        /// </summary>
        public string GetMatchSignature()
        {
            var parts = new List<string>();

            if (!string.IsNullOrEmpty(Brand)) parts.Add(Brand);
            if (!string.IsNullOrEmpty(Model)) parts.Add(Model);

            switch (Category.ToLowerInvariant())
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
                    break;

                case "headphone":
                case "earphone":
                    if (!string.IsNullOrEmpty(AudioType)) parts.Add(AudioType);
                    break;

                case "smartwatch":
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

        public bool IsAccessoryCategory()
        {
            var cat = Category.ToLowerInvariant();
            return cat is "glass" or "case" or "cover" or "screen-protector" or "tempered";
        }
    }

    /// <summary>
    /// Extracts category-specific features from product titles.
    /// </summary>
    public static class CategoryFeatureExtractor
    {
        // Brand aliases (Persian -> English)
        private static readonly Dictionary<string, string> BrandAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            // Major mobile brands
            ["سامسونگ"] = "Samsung",
            ["شیائومی"] = "Xiaomi",
            ["شیاومی"] = "Xiaomi",
            ["اپل"] = "Apple",
            ["هواوی"] = "Huawei",
            ["هوآوی"] = "Huawei",
            ["آنر"] = "Honor",
            ["نوکیا"] = "Nokia",
            ["ال جی"] = "LG",
            ["سونی"] = "Sony",
            ["موتورولا"] = "Motorola",
            ["ریلمی"] = "Realme",
            ["اوپو"] = "Oppo",
            ["وان پلاس"] = "OnePlus",
            ["گوگل"] = "Google",

            // Laptop brands (Persian variations)
            ["آسوس"] = "Asus",
            ["ایسوس"] = "Asus",
            ["لنوو"] = "Lenovo",
            ["اچ پی"] = "HP",
            ["دل"] = "Dell",
            ["ایسر"] = "Acer",
            ["اِیسر"] = "Acer",
            ["ام اس آی"] = "MSI",

            // Budget/Chinese brands
            ["بلک ویو"] = "Blackview",
            ["بلکویو"] = "Blackview",
            ["تکنو"] = "Tecno",
            ["اینفینیکس"] = "Infinix",
            ["ویوو"] = "Vivo",
            ["ویو"] = "Vivo",
            ["زد تی ای"] = "ZTE",
            ["جی پلاس"] = "G-Plus",
            ["جی‌پلاس"] = "G-Plus",
            ["داکس"] = "Dox",
            ["جی ال ایکس"] = "GLX",

            // Accessory brands
            ["انکر"] = "Anker",
            ["باسئوس"] = "Baseus",
            ["جی بی ال"] = "JBL",
            ["جی‌بی‌ال"] = "JBL",
            ["گرین"] = "Green",
            ["یوگرین"] = "Ugreen",
            ["ریمکس"] = "Remax",
            ["هوکو"] = "Hoco",

            // Sub-brands (map to parent)
            ["ایرپاد"] = "AirPods",
            ["گلکسی"] = "Galaxy",
            ["ردمی"] = "Redmi",
            ["پوکو"] = "Poco",
            ["آیفون"] = "iPhone",

            // Watch brands
            ["اپل واچ"] = "Apple",
            ["گارمین"] = "Garmin",
            ["فیت بیت"] = "Fitbit",
            ["امیزفیت"] = "Amazfit",

            // Memory card brands
            ["فیلیپس"] = "Philips",
            ["سن دیسک"] = "SanDisk",
            ["سندیسک"] = "SanDisk",
            ["کینگستون"] = "Kingston",
            ["لکسار"] = "Lexar",
        };

        // Persian digits to English
        private static readonly string PersianDigits = "۰۱۲۳۴۵۶۷۸۹";

        // Digikala reference indexes by category
        private static readonly Dictionary<string, DigikalaReferenceIndex> _referenceIndexes = new(StringComparer.OrdinalIgnoreCase);
        private static IReadOnlyDictionary<string, string>? _referenceBrands;

        /// <summary>
        /// Loads a Digikala reference index for enhanced brand/model matching.
        /// </summary>
        /// <param name="category">Category name (e.g., "mobile", "tablet").</param>
        /// <param name="indexPath">Path to the reference index JSON file.</param>
        public static void LoadReference(string category, string indexPath)
        {
            if (!File.Exists(indexPath))
            {
                Console.WriteLine($"[CategoryFeatureExtractor] Reference file not found: {indexPath}");
                return;
            }

            try
            {
                var json = File.ReadAllText(indexPath);
                var index = JsonSerializer.Deserialize<DigikalaReferenceIndex>(json);
                if (index != null)
                {
                    index.BuildIndexes();
                    _referenceIndexes[category] = index;
                    Console.WriteLine($"[CategoryFeatureExtractor] Loaded reference for '{category}': {index.TotalProducts} products");

                    // Build combined brand dictionary from all loaded references
                    RebuildBrandDictionary();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CategoryFeatureExtractor] Error loading reference: {ex.Message}");
            }
        }

        /// <summary>
        /// Loads all reference indexes from a directory.
        /// Looks for files named "digikala_{category}_reference.json".
        /// </summary>
        public static void LoadAllReferences(string directory)
        {
            if (!Directory.Exists(directory))
            {
                Console.WriteLine($"[CategoryFeatureExtractor] Reference directory not found: {directory}");
                return;
            }

            var files = Directory.GetFiles(directory, "digikala_*_reference.json");
            foreach (var file in files)
            {
                // Extract category from filename: digikala_mobile_reference.json -> mobile
                var fileName = Path.GetFileNameWithoutExtension(file);
                var match = Regex.Match(fileName, @"digikala_(.+)_reference");
                if (match.Success)
                {
                    var category = match.Groups[1].Value;
                    LoadReference(category, file);
                }
            }
        }

        /// <summary>
        /// Checks if a reference index is loaded for a category.
        /// </summary>
        public static bool HasReference(string category)
        {
            return _referenceIndexes.ContainsKey(category);
        }

        /// <summary>
        /// Gets the reference index for a category.
        /// </summary>
        public static DigikalaReferenceIndex? GetReference(string category)
        {
            return _referenceIndexes.TryGetValue(category, out var index) ? index : null;
        }

        private static void RebuildBrandDictionary()
        {
            var brands = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var index in _referenceIndexes.Values)
            {
                var indexBrands = index.GetBrandDictionary();
                foreach (var brand in indexBrands)
                {
                    if (!brands.ContainsKey(brand.Key))
                    {
                        brands[brand.Key] = brand.Value;
                    }
                }
            }
            _referenceBrands = brands;
        }

        public static CategoryFeatures Extract(string title, string category)
        {
            var normalizedTitle = NormalizeText(title);
            var features = new CategoryFeatures { Category = category };

            // Extract brand (common to all categories)
            features.Brand = ExtractBrand(normalizedTitle);

            switch (category.ToLowerInvariant())
            {
                case "mobile":
                case "tablet":
                    ExtractMobileFeatures(normalizedTitle, features);
                    break;

                case "glass":
                case "case":
                case "cover":
                case "screen-protector":
                    ExtractAccessoryFeatures(normalizedTitle, features);
                    break;

                case "headphone":
                case "earphone":
                case "handsfree":
                case "speaker":
                    ExtractAudioFeatures(normalizedTitle, features);
                    break;

                case "sd-card-and-ram":
                case "memory":
                case "storage":
                    ExtractMemoryCardFeatures(normalizedTitle, features);
                    break;

                case "smartwatch":
                case "smart-watch":
                case "watch":
                    ExtractWatchFeatures(normalizedTitle, features);
                    break;

                case "powerbank":
                    ExtractPowerBankFeatures(normalizedTitle, features);
                    break;

                case "charger":
                    ExtractChargerFeatures(normalizedTitle, features);
                    break;

                case "cable":
                    ExtractCableFeatures(normalizedTitle, features);
                    break;

                case "laptop":
                    ExtractLaptopFeatures(normalizedTitle, features);
                    break;

                default:
                    // Generic extraction
                    features.Model = ExtractGenericModel(normalizedTitle, features.Brand);
                    break;
            }

            // Calculate confidence
            features.ExtractionConfidence = CalculateConfidence(features);

            return features;
        }

        private static void ExtractMobileFeatures(string title, CategoryFeatures features)
        {
            // Model patterns
            features.Model = ExtractMobileModel(title, features.Brand);

            // Storage: Multiple patterns for different formats
            // "ظرفیت 128" (Persian: capacity before number)
            // "256 گیگ", "256GB", "512 گیگابایت" (number before unit)
            // "128GB" (English format)
            var storagePatterns = new[]
            {
                @"ظرفیت\s*(\d+)",                           // ظرفیت 128
                @"(\d+)\s*(?:gb|گیگ(?:ابایت)?)\s*(?!رم)",   // 256 گیگ (not followed by رم)
                @"(\d+)\s*gb\b",                             // 256GB
                @"حافظه\s*داخلی?\s*(\d+)",                  // حافظه داخلی 128
            };

            foreach (var pattern in storagePatterns)
            {
                var storageMatch = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
                if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
                {
                    // Valid storage values
                    if (storage is 16 or 32 or 64 or 128 or 256 or 512 or 1024)
                    {
                        features.StorageGb = storage;
                        break;
                    }
                }
            }

            // RAM: Multiple patterns for different formats
            // "رم 8" (Persian: RAM before number)
            // "8 گیگ رم", "8GB RAM" (number before unit + RAM)
            // "8R" (shorthand)
            var ramPatterns = new[]
            {
                @"رم\s*(\d+)\s*(?:گیگ(?:ابایت)?)?",         // رم 8 or رم 8 گیگابایت
                @"ram\s*(\d+)",                              // RAM 8
                @"(\d+)\s*(?:gb\s*)?ram",                    // 8GB RAM or 8 RAM
                @"(\d+)\s*گیگ(?:ابایت)?\s*رم",              // 8 گیگابایت رم
                @"\b(\d+)r\b",                               // 8R (shorthand)
            };

            foreach (var pattern in ramPatterns)
            {
                var ramMatch = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
                if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram))
                {
                    // Valid RAM values for mobiles
                    if (ram is >= 2 and <= 24)
                    {
                        features.RamGb = ram;
                        break;
                    }
                }
            }

            // Network: 4G, 5G
            if (Regex.IsMatch(title, @"\b5g\b", RegexOptions.IgnoreCase))
            {
                features.Network = "5G";
            }
            else if (Regex.IsMatch(title, @"\b4g\b|lte", RegexOptions.IgnoreCase))
            {
                features.Network = "4G";
            }

            // Variant: Pro, Plus, Ultra, Lite, Max, Mini
            var variantMatch = Regex.Match(title, @"\b(pro|plus|ultra|lite|max|mini|se|fe)\b", RegexOptions.IgnoreCase);
            if (variantMatch.Success)
            {
                features.Variant = variantMatch.Groups[1].Value;
            }

            // Color
            features.Color = ExtractColor(title);
        }

        private static void ExtractAccessoryFeatures(string title, CategoryFeatures features)
        {
            // For accessories, the brand in title is usually the compatible phone brand
            features.CompatibleBrand = features.Brand;
            features.Brand = ExtractAccessoryBrand(title);  // The actual accessory brand

            // Compatible model: "Galaxy A54", "iPhone 15", "Redmi Note 13"
            features.CompatibleModel = ExtractMobileModel(title, features.CompatibleBrand);

            // Pack count: "پک 10 عددی", "Pack of 10", "10 عدد"
            var packMatch = Regex.Match(title, @"(?:پک|pack)\s*(?:of\s*)?(\d+)|(\d+)\s*(?:عدد|pcs|pieces)", RegexOptions.IgnoreCase);
            if (packMatch.Success)
            {
                var countStr = packMatch.Groups[1].Success ? packMatch.Groups[1].Value : packMatch.Groups[2].Value;
                if (int.TryParse(countStr, out var count) && count > 1)
                {
                    features.PackCount = count;
                }
            }

            // Material for glass: "tempered", "hydrogel", "ceramic"
            // Material for case: "silicone", "leather", "plastic"
            var materialMatch = Regex.Match(title, @"\b(tempered|hydrogel|ceramic|silicone|leather|plastic|tpu|hard|soft|anti.?static)\b", RegexOptions.IgnoreCase);
            if (materialMatch.Success)
            {
                features.Material = materialMatch.Groups[1].Value;
            }
        }

        private static void ExtractAudioFeatures(string title, CategoryFeatures features)
        {
            features.Model = ExtractGenericModel(title, features.Brand);

            // Audio type: wireless, wired, TWS, Bluetooth
            if (Regex.IsMatch(title, @"\b(tws|true\s*wireless|ایرپاد|airpods?)\b", RegexOptions.IgnoreCase))
            {
                features.AudioType = "TWS";
            }
            else if (Regex.IsMatch(title, @"\b(wireless|بی\s*سیم|بلوتوث|bluetooth)\b", RegexOptions.IgnoreCase))
            {
                features.AudioType = "Wireless";
            }
            else if (Regex.IsMatch(title, @"\b(wired|سیمی|aux|3\.5mm)\b", RegexOptions.IgnoreCase))
            {
                features.AudioType = "Wired";
            }

            // Connectivity
            if (Regex.IsMatch(title, @"\bbluetooth\b", RegexOptions.IgnoreCase))
            {
                features.Connectivity = "Bluetooth";
            }
        }

        private static void ExtractWatchFeatures(string title, CategoryFeatures features)
        {
            features.Model = ExtractWatchModel(title, features.Brand);

            // Size: 41mm, 45mm, 42mm, 44mm, "44 میلی متری"
            var sizePatterns = new[]
            {
                @"(\d{2})\s*mm\b",                           // 44mm
                @"(\d{2})\s*میلی\s*متر",                     // 44 میلی متر or 44 میلی متری
                @"مدل\s*(\d{2})",                            // مدل 44 (for Apple Watch)
            };

            foreach (var pattern in sizePatterns)
            {
                var sizeMatch = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
                if (sizeMatch.Success && int.TryParse(sizeMatch.Groups[1].Value, out var size))
                {
                    if (size is >= 38 and <= 52)
                    {
                        features.SizeMm = size;
                        break;
                    }
                }
            }

            features.Color = ExtractColor(title);
        }

        private static string? ExtractWatchModel(string title, string? brand)
        {
            // Apple Watch models
            if (brand?.Equals("Apple", StringComparison.OrdinalIgnoreCase) == true ||
                title.Contains("Apple Watch", StringComparison.OrdinalIgnoreCase) ||
                title.Contains("اپل واچ", StringComparison.OrdinalIgnoreCase))
            {
                // Apple Watch Series 9, Apple Watch SE 3, Apple Watch Ultra 2
                var match = Regex.Match(title, @"(?:Apple\s*Watch|اپل\s*واچ)\s*(Series\s*\d+|SE\s*\d*|Ultra\s*\d*)", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    return match.Groups[1].Value.Trim();
                }
            }

            // Samsung Galaxy Watch
            if (brand?.Equals("Samsung", StringComparison.OrdinalIgnoreCase) == true ||
                title.Contains("Galaxy Watch", StringComparison.OrdinalIgnoreCase))
            {
                var match = Regex.Match(title, @"Galaxy\s*Watch\s*(\d+|Classic|Active\s*\d*|Ultra)", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    return "Watch " + match.Groups[1].Value.Trim();
                }
            }

            // Xiaomi/Amazfit
            if (title.Contains("Amazfit", StringComparison.OrdinalIgnoreCase) ||
                title.Contains("امیزفیت", StringComparison.OrdinalIgnoreCase))
            {
                var match = Regex.Match(title, @"(?:Amazfit|امیزفیت)\s*(GTR|GTS|Bip|T-Rex|Balance|Cheetah)\s*(\d+)?(?:\s*(Pro|Ultra|Mini))?", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    var model = match.Groups[1].Value;
                    if (match.Groups[2].Success) model += " " + match.Groups[2].Value;
                    if (match.Groups[3].Success) model += " " + match.Groups[3].Value;
                    return model.Trim();
                }
            }

            return ExtractGenericModel(title, brand);
        }

        private static void ExtractMemoryCardFeatures(string title, CategoryFeatures features)
        {
            features.Model = ExtractGenericModel(title, features.Brand);

            // Capacity: 16GB, 32GB, 64GB, 128GB, 256GB, 512GB, 1TB
            var capacityPatterns = new[]
            {
                @"(\d+)\s*(?:gb|گیگ(?:ابایت)?)",         // 16GB or 16 گیگابایت
                @"ظرفیت\s*(\d+)",                        // ظرفیت 16
                @"(\d+)\s*tb",                            // 1TB
            };

            foreach (var pattern in capacityPatterns)
            {
                var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
                if (match.Success && int.TryParse(match.Groups[1].Value, out var capacity))
                {
                    // Handle TB to GB conversion
                    if (pattern.Contains("tb") && capacity is >= 1 and <= 4)
                    {
                        features.StorageGb = capacity * 1024;
                        break;
                    }
                    else if (capacity is >= 8 and <= 1024)
                    {
                        features.StorageGb = capacity;
                        break;
                    }
                }
            }

            // Memory type: microSD, SD, USB
            if (Regex.IsMatch(title, @"\bmicrosd(?:xc|hc)?\b|micro\s*sd", RegexOptions.IgnoreCase))
            {
                features.Variant = "MicroSD";
            }
            else if (Regex.IsMatch(title, @"\bsd\s*card|sdxc|sdhc\b", RegexOptions.IgnoreCase))
            {
                features.Variant = "SD";
            }
            else if (Regex.IsMatch(title, @"\busb\s*flash|flash\s*drive|فلش\s*مموری\b", RegexOptions.IgnoreCase))
            {
                features.Variant = "USB";
            }

            // Speed class: A1, A2, V30, V60, U3
            var speedMatch = Regex.Match(title, @"\b(A[12]|V[36]0|U[13]|Class\s*\d+)\b", RegexOptions.IgnoreCase);
            if (speedMatch.Success)
            {
                features.Network = speedMatch.Groups[1].Value.ToUpperInvariant();  // Reusing Network field for speed class
            }
        }

        private static void ExtractPowerBankFeatures(string title, CategoryFeatures features)
        {
            features.Model = ExtractGenericModel(title, features.Brand);

            // Capacity: 10000mAh, 20000 میلی آمپر
            var capacityMatch = Regex.Match(title, @"(\d{4,5})\s*(?:mah|میلی\s*آمپر)", RegexOptions.IgnoreCase);
            if (capacityMatch.Success && int.TryParse(capacityMatch.Groups[1].Value, out var capacity))
            {
                features.CapacityMah = capacity;
            }

            // Wattage for fast charging
            var wattMatch = Regex.Match(title, @"(\d+)\s*w(?:att)?", RegexOptions.IgnoreCase);
            if (wattMatch.Success && int.TryParse(wattMatch.Groups[1].Value, out var watt))
            {
                features.Wattage = watt;
            }
        }

        private static void ExtractChargerFeatures(string title, CategoryFeatures features)
        {
            features.Model = ExtractGenericModel(title, features.Brand);

            // Wattage: 20W, 65W, 100W
            var wattMatch = Regex.Match(title, @"(\d+)\s*w(?:att)?", RegexOptions.IgnoreCase);
            if (wattMatch.Success && int.TryParse(wattMatch.Groups[1].Value, out var watt))
            {
                features.Wattage = watt;
            }

            // Port type: USB-C, Type-C, Lightning
            if (Regex.IsMatch(title, @"\b(usb.?c|type.?c|تایپ.?سی)\b", RegexOptions.IgnoreCase))
            {
                features.PortType = "USB-C";
            }
            else if (Regex.IsMatch(title, @"\b(lightning|لایتنینگ)\b", RegexOptions.IgnoreCase))
            {
                features.PortType = "Lightning";
            }
            else if (Regex.IsMatch(title, @"\b(micro|میکرو)\b", RegexOptions.IgnoreCase))
            {
                features.PortType = "Micro-USB";
            }
        }

        private static void ExtractCableFeatures(string title, CategoryFeatures features)
        {
            features.Model = ExtractGenericModel(title, features.Brand);

            // Port type
            if (Regex.IsMatch(title, @"\b(usb.?c|type.?c|تایپ.?سی)\b", RegexOptions.IgnoreCase))
            {
                features.PortType = "USB-C";
            }
            else if (Regex.IsMatch(title, @"\b(lightning|لایتنینگ)\b", RegexOptions.IgnoreCase))
            {
                features.PortType = "Lightning";
            }
            else if (Regex.IsMatch(title, @"\b(micro|میکرو)\b", RegexOptions.IgnoreCase))
            {
                features.PortType = "Micro-USB";
            }

            // Length: 1m, 2m, 1.5 متر
            var lengthMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:m|متر|meter)", RegexOptions.IgnoreCase);
            if (lengthMatch.Success)
            {
                features.CableLength = lengthMatch.Groups[1].Value + "m";
            }
        }

        private static void ExtractLaptopFeatures(string title, CategoryFeatures features)
        {
            features.Model = ExtractGenericModel(title, features.Brand);

            // RAM
            var ramMatch = Regex.Match(title, @"(\d+)\s*(?:gb\s*ram|گیگ\s*رم)", RegexOptions.IgnoreCase);
            if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram))
            {
                features.RamGb = ram;
            }

            // Storage
            var storageMatch = Regex.Match(title, @"(\d+)\s*(?:gb|tb)\s*(?:ssd|hdd|storage|حافظه)", RegexOptions.IgnoreCase);
            if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
            {
                features.StorageGb = storage;
            }

            // CPU: i5, i7, i9, Ryzen 5, Ryzen 7
            var cpuMatch = Regex.Match(title, @"\b(i[3579]|core\s*i[3579]|ryzen\s*[3579]|m[123])\b", RegexOptions.IgnoreCase);
            if (cpuMatch.Success)
            {
                features.Cpu = cpuMatch.Groups[1].Value.ToUpperInvariant();
            }

            // Screen size: 14", 15.6"
            var screenMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:inch|اینچ|"")", RegexOptions.IgnoreCase);
            if (screenMatch.Success)
            {
                features.ScreenSize = screenMatch.Groups[1].Value + "\"";
            }
        }

        private static string? ExtractBrand(string title)
        {
            // Check reference brand dictionary first (from Digikala reference)
            if (_referenceBrands != null)
            {
                foreach (var brandEntry in _referenceBrands)
                {
                    // Check brand code (e.g., "samsung")
                    if (Regex.IsMatch(title, $@"\b{Regex.Escape(brandEntry.Key)}\b", RegexOptions.IgnoreCase))
                    {
                        return brandEntry.Value;
                    }
                    // Check brand English name
                    if (Regex.IsMatch(title, $@"\b{Regex.Escape(brandEntry.Value)}\b", RegexOptions.IgnoreCase))
                    {
                        return brandEntry.Value;
                    }
                }
            }

            // Check Persian brand names
            foreach (var alias in BrandAliases)
            {
                if (title.Contains(alias.Key, StringComparison.OrdinalIgnoreCase))
                {
                    return alias.Value;
                }
            }

            // Check English brand names
            var brands = new[] {
                // Major mobile brands
                "Samsung", "Xiaomi", "Apple", "iPhone", "Huawei", "Honor", "Nokia", "LG", "Sony",
                "Motorola", "Realme", "Oppo", "OnePlus", "Google", "Pixel", "Nothing",
                // Sub-brands
                "Poco", "Redmi", "Galaxy", "iQOO",
                // Budget/Chinese brands
                "Blackview", "Tecno", "Infinix", "Vivo", "ZTE", "Oukitel", "Doogee", "Ulefone",
                // Laptop brands
                "Asus", "Lenovo", "HP", "Dell", "Acer", "MSI", "Gigabyte",
                // Accessory brands
                "Anker", "Baseus", "JBL", "Bose", "Nillkin", "Spigen", "Green", "Ugreen",
                // Watch brands
                "Amazfit", "Garmin", "Fitbit", "Huami",
                // Memory card brands
                "Philips", "SanDisk", "Kingston", "Samsung", "Lexar",
            };

            foreach (var brand in brands)
            {
                if (Regex.IsMatch(title, $@"\b{Regex.Escape(brand)}\b", RegexOptions.IgnoreCase))
                {
                    // Normalize some brands
                    if (brand.Equals("iPhone", StringComparison.OrdinalIgnoreCase)) return "Apple";
                    if (brand.Equals("Galaxy", StringComparison.OrdinalIgnoreCase)) return "Samsung";
                    if (brand.Equals("Pixel", StringComparison.OrdinalIgnoreCase)) return "Google";
                    if (brand.Equals("Redmi", StringComparison.OrdinalIgnoreCase) ||
                        brand.Equals("Poco", StringComparison.OrdinalIgnoreCase)) return "Xiaomi";
                    return brand;
                }
            }

            return null;
        }

        private static string? ExtractAccessoryBrand(string title)
        {
            // Accessory brands
            var brands = new[] { "Nillkin", "Spigen", "Ringke", "ESR", "Baseus", "Anker", "Green", "Joyroom",
                "Rock", "Ugreen", "Remax", "Hoco", "Aukey", "Belkin", "Moshi" };

            foreach (var brand in brands)
            {
                if (Regex.IsMatch(title, $@"\b{Regex.Escape(brand)}\b", RegexOptions.IgnoreCase))
                {
                    return brand;
                }
            }

            return null;
        }

        private static string? ExtractMobileModel(string title, string? brand)
        {
            // Try reference index first for accurate model matching
            if (_referenceIndexes.TryGetValue("mobile", out var mobileRef))
            {
                // Convert brand to brand code for lookup
                var brandHint = GetBrandCodeHint(brand);
                var refMatch = mobileRef.FindBestMatch(title, brandHint);
                if (refMatch != null && !string.IsNullOrEmpty(refMatch.Model))
                {
                    return refMatch.Model;
                }
            }

            // Fallback to pattern-based extraction
            // Brand-specific model patterns
            if (brand?.Equals("Samsung", StringComparison.OrdinalIgnoreCase) == true ||
                title.Contains("Galaxy", StringComparison.OrdinalIgnoreCase))
            {
                // Galaxy S24 Ultra, Galaxy A54, Galaxy Z Fold 5
                var match = Regex.Match(title, @"Galaxy\s*(S\d+|A\d+|M\d+|Z\s*(?:Fold|Flip)\s*\d*|Note\s*\d+|Tab\s*\S+)(?:\s*(Ultra|Plus|\+|FE|Lite))?", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    var model = match.Groups[1].Value;
                    if (match.Groups[2].Success)
                    {
                        model += " " + match.Groups[2].Value.Replace("+", "Plus");
                    }
                    return model.Trim();
                }
            }

            if (brand?.Equals("Apple", StringComparison.OrdinalIgnoreCase) == true ||
                title.Contains("iPhone", StringComparison.OrdinalIgnoreCase))
            {
                // iPhone 15 Pro Max, iPhone SE
                var match = Regex.Match(title, @"iPhone\s*(\d+|SE|XR|XS|X)(?:\s*(Pro\s*Max|Pro|Plus|Mini))?", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    var model = "iPhone " + match.Groups[1].Value;
                    if (match.Groups[2].Success)
                    {
                        model += " " + match.Groups[2].Value;
                    }
                    return model.Trim();
                }
            }

            if (brand?.Equals("Xiaomi", StringComparison.OrdinalIgnoreCase) == true ||
                Regex.IsMatch(title, @"\b(Redmi|Poco|Mi)\b", RegexOptions.IgnoreCase))
            {
                // Redmi Note 13 Pro, Poco X6 Pro, Mi 14
                var match = Regex.Match(title, @"(Redmi\s*(?:Note\s*)?\d+[A-Z]*|Poco\s*[A-Z]\d+|Mi\s*\d+[A-Z]*)(?:\s*(Pro|Plus|Ultra|Lite))?", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    var model = match.Groups[1].Value;
                    if (match.Groups[2].Success)
                    {
                        model += " " + match.Groups[2].Value;
                    }
                    return model.Trim();
                }
            }

            if (brand?.Equals("Huawei", StringComparison.OrdinalIgnoreCase) == true)
            {
                var match = Regex.Match(title, @"(Nova\s*\d+|P\d+|Mate\s*\d+)(?:\s*(Pro|Lite|Plus))?", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    var model = match.Groups[1].Value;
                    if (match.Groups[2].Success)
                    {
                        model += " " + match.Groups[2].Value;
                    }
                    return model.Trim();
                }
            }

            // Generic model extraction
            return ExtractGenericModel(title, brand);
        }

        /// <summary>
        /// Converts English brand name to brand code for reference lookup.
        /// </summary>
        private static string? GetBrandCodeHint(string? brand)
        {
            if (string.IsNullOrEmpty(brand)) return null;

            // Common brand name to code mappings
            var brandToCode = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Samsung"] = "samsung",
                ["Xiaomi"] = "xiaomi",
                ["Apple"] = "apple",
                ["Huawei"] = "huawei",
                ["Honor"] = "honor",
                ["Realme"] = "realme",
                ["Oppo"] = "oppo",
                ["OnePlus"] = "oneplus",
                ["Google"] = "google",
                ["Nokia"] = "nokia",
                ["Motorola"] = "motorola",
                ["Sony"] = "sony",
                ["LG"] = "lg",
                ["Vivo"] = "vivo",
                ["ZTE"] = "zte",
                ["Tecno"] = "tecno",
                ["Infinix"] = "infinix",
                ["Poco"] = "xiaomi",  // Poco is part of Xiaomi
                ["Redmi"] = "xiaomi", // Redmi is part of Xiaomi
                ["Nothing"] = "nothing",
                ["Blackview"] = "blackview",
            };

            return brandToCode.TryGetValue(brand, out var code) ? code : brand.ToLowerInvariant();
        }

        private static string? ExtractGenericModel(string title, string? brand)
        {
            if (string.IsNullOrEmpty(brand)) return null;

            // Try to find model after brand name
            var pattern = $@"{Regex.Escape(brand)}\s+([A-Z]?\d+[A-Z]*(?:\s*(?:Pro|Plus|Ultra|Lite|Max|Mini|SE|FE))?)";
            var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Groups[1].Value.Trim();
            }

            return null;
        }

        private static string? ExtractColor(string title)
        {
            var colorPatterns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["مشکی"] = "Black",
                ["سفید"] = "White",
                ["آبی"] = "Blue",
                ["سبز"] = "Green",
                ["قرمز"] = "Red",
                ["طلایی"] = "Gold",
                ["نقره‌ای"] = "Silver",
                ["بنفش"] = "Purple",
                ["صورتی"] = "Pink",
                ["خاکستری"] = "Gray",
                ["نارنجی"] = "Orange",
                ["زرد"] = "Yellow",
                ["black"] = "Black",
                ["white"] = "White",
                ["blue"] = "Blue",
                ["green"] = "Green",
                ["red"] = "Red",
                ["gold"] = "Gold",
                ["silver"] = "Silver",
                ["purple"] = "Purple",
                ["pink"] = "Pink",
                ["gray"] = "Gray",
                ["grey"] = "Gray",
            };

            foreach (var color in colorPatterns)
            {
                if (title.Contains(color.Key, StringComparison.OrdinalIgnoreCase))
                {
                    return color.Value;
                }
            }

            return null;
        }

        private static string NormalizeText(string text)
        {
            // Convert Persian digits to English
            var sb = new StringBuilder(text);
            for (var i = 0; i < PersianDigits.Length; i++)
            {
                sb.Replace(PersianDigits[i], (char)('0' + i));
            }

            // Normalize whitespace
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        private static double CalculateConfidence(CategoryFeatures features)
        {
            var score = 5.0;

            if (!string.IsNullOrEmpty(features.Brand)) score += 1.5;
            if (!string.IsNullOrEmpty(features.Model)) score += 2.0;

            switch (features.Category.ToLowerInvariant())
            {
                case "mobile":
                case "tablet":
                    if (features.StorageGb.HasValue) score += 0.5;
                    if (features.RamGb.HasValue) score += 0.5;
                    break;

                case "glass":
                case "case":
                    if (!string.IsNullOrEmpty(features.CompatibleModel)) score += 1.5;
                    break;

                case "powerbank":
                    if (features.CapacityMah.HasValue) score += 1.0;
                    break;

                case "charger":
                    if (features.Wattage.HasValue) score += 0.5;
                    if (!string.IsNullOrEmpty(features.PortType)) score += 0.5;
                    break;
            }

            return Math.Min(10.0, score);
        }
    }
}
