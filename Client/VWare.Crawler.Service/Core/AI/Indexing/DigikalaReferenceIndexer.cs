using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.Core.AI.Indexing
{
    /// <summary>
    /// Builds a reference index from Digikala's search API.
    /// This index contains standardized product models that can be used
    /// to identify products from other suppliers.
    /// </summary>
    public class DigikalaReferenceIndexer
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<DigikalaReferenceIndexer> _logger;

        private const string BaseUrl = "https://api.digikala.com/v1/categories";
        private const int DelayBetweenRequestsMs = 500;
        private const int MaxRetries = 3;

        // Category mappings
        private static readonly Dictionary<string, string> CategorySlugs = new(StringComparer.OrdinalIgnoreCase)
        {
            // Mobile & Tablets
            ["Mobile"] = "mobile-phone",
            ["Tablet"] = "tablet-ebook-reader",

            // Computers
            ["Laptop"] = "notebook-netbook-ultrabook",
            ["Keyboard"] = "keyboard",
            ["ExternalHDD"] = "external-hard-disk",

            // Wearables & Audio
            ["Smartwatch"] = "wearable-gadget",
            ["Headphone"] = "headphone",
            ["Earphone"] = "bluetooth-headphone",
            ["Speaker"] = "speaker",

            // Accessories & Chargers
            ["PowerBank"] = "power-bank",
            ["Charger"] = "mobile-charger",
            ["CarCharger"] = "car-charger",
            ["Cable"] = "charging-cable",
            ["Case"] = "mobile-phone-case",
            ["Glass"] = "screen-protector",

            // Other Electronics
            ["Camera"] = "camera",
            ["Console"] = "station-gaming-consoles",
            ["GoldCoin"] = "gold-coin-bullion-molten-gold",
        };

        public DigikalaReferenceIndexer(HttpClient httpClient, ILogger<DigikalaReferenceIndexer> logger)
        {
            _httpClient = httpClient;
            _logger = logger;

            // Configure HttpClient
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            _httpClient.DefaultRequestHeaders.Add("X-Web-Client", "desktop");
            _httpClient.DefaultRequestHeaders.Add("X-Web-Client-Id", "web");
            _httpClient.DefaultRequestHeaders.Add("Referer", "https://www.digikala.com/");
        }

        /// <summary>
        /// Builds a reference index for the specified category.
        /// </summary>
        public async Task<DigikalaReferenceIndex> BuildIndexAsync(
            string category,
            int? maxPages = null,
            string? outputPath = null,
            CancellationToken cancellationToken = default)
        {
            var categorySlug = GetCategorySlug(category);
            if (string.IsNullOrEmpty(categorySlug))
            {
                _logger.LogError("Unknown category: {Category}. Available: {Available}",
                    category, string.Join(", ", CategorySlugs.Keys));
                throw new ArgumentException($"Unknown category: {category}");
            }

            _logger.LogInformation("Building Digikala reference index for category: {Category} ({Slug})",
                category, categorySlug);

            var index = new DigikalaReferenceIndex
            {
                Category = category
            };

            // Fetch first page to get total pages
            var firstPage = await FetchPageAsync(categorySlug, 1, cancellationToken);
            if (firstPage?.Data?.Pager == null)
            {
                _logger.LogError("Failed to fetch first page for category: {Category}", category);
                return index;
            }

            var totalPages = firstPage.Data.Pager.TotalPages;
            var pagesToFetch = maxPages.HasValue ? Math.Min(maxPages.Value, totalPages) : totalPages;

            index.TotalProducts = firstPage.Data.Pager.TotalItems;
            index.TotalPages = totalPages;

            _logger.LogInformation("Found {Total} products across {Pages} pages. Fetching {Fetch} pages.",
                index.TotalProducts, totalPages, pagesToFetch);

            // Process first page
            ProcessPage(firstPage, index);

            // Fetch remaining pages
            for (var page = 2; page <= pagesToFetch; page++)
            {
                if (cancellationToken.IsCancellationRequested)
                    break;

                await Task.Delay(DelayBetweenRequestsMs, cancellationToken);

                var pageData = await FetchPageAsync(categorySlug, page, cancellationToken);
                if (pageData != null)
                {
                    ProcessPage(pageData, index);
                }

                if (page % 10 == 0)
                {
                    _logger.LogInformation("Progress: {Page}/{Total} pages ({Products} products)",
                        page, pagesToFetch, index.Products.Count);
                }
            }

            // Build lookup indexes
            index.BuildIndexes();

            _logger.LogInformation("=== Digikala Reference Index Complete ===");
            _logger.LogInformation("Category: {Category}", category);
            _logger.LogInformation("Total Products: {Count}", index.Products.Count);
            _logger.LogInformation("Unique Brands: {Count}", index.GetBrandDictionary().Count);

            // Save to file if path provided
            if (!string.IsNullOrEmpty(outputPath))
            {
                await SaveIndexAsync(index, outputPath);
            }

            return index;
        }

        /// <summary>
        /// Builds reference indexes for all supported categories.
        /// </summary>
        public async Task<Dictionary<string, DigikalaReferenceIndex>> BuildAllCategoriesAsync(
            int? maxPagesPerCategory = null,
            string? outputDirectory = null,
            CancellationToken cancellationToken = default)
        {
            var result = new Dictionary<string, DigikalaReferenceIndex>();

            foreach (var category in CategorySlugs.Keys)
            {
                if (cancellationToken.IsCancellationRequested)
                    break;

                try
                {
                    var outputPath = string.IsNullOrEmpty(outputDirectory)
                        ? null
                        : Path.Combine(outputDirectory, $"digikala_{category.ToLowerInvariant()}_reference.json");

                    var index = await BuildIndexAsync(category, maxPagesPerCategory, outputPath, cancellationToken);
                    result[category] = index;

                    // Delay between categories to be respectful
                    await Task.Delay(2000, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to build index for category: {Category}", category);
                }
            }

            return result;
        }

        private async Task<DigikalaSearchResponse?> FetchPageAsync(
            string categorySlug, int page, CancellationToken cancellationToken)
        {
            var url = $"{BaseUrl}/{categorySlug}/search/?page={page}";

            for (var attempt = 1; attempt <= MaxRetries; attempt++)
            {
                try
                {
                    var response = await _httpClient.GetAsync(url, cancellationToken);
                    if (!response.IsSuccessStatusCode)
                    {
                        _logger.LogWarning("HTTP {Status} for page {Page}", response.StatusCode, page);
                        if ((int)response.StatusCode == 429) // Too Many Requests
                        {
                            await Task.Delay(5000 * attempt, cancellationToken);
                            continue;
                        }
                        return null;
                    }

                    var json = await response.Content.ReadAsStringAsync(cancellationToken);
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };
                    return JsonSerializer.Deserialize<DigikalaSearchResponse>(json, options);
                }
                catch (Exception ex) when (attempt < MaxRetries)
                {
                    _logger.LogWarning(ex, "Attempt {Attempt} failed for page {Page}", attempt, page);
                    await Task.Delay(1000 * attempt, cancellationToken);
                }
            }

            return null;
        }

        private void ProcessPage(DigikalaSearchResponse response, DigikalaReferenceIndex index)
        {
            if (response.Data?.Products == null) return;

            foreach (var product in response.Data.Products)
            {
                var refProduct = ExtractReferenceProduct(product, index.Category);
                if (refProduct != null)
                {
                    index.Products.Add(refProduct);
                }
            }
        }

        private DigikalaReferenceProduct? ExtractReferenceProduct(DigikalaSearchProduct product, string category)
        {
            if (string.IsNullOrEmpty(product.TitleEn) && string.IsNullOrEmpty(product.TitleFa))
                return null;

            var refProduct = new DigikalaReferenceProduct
            {
                ProductId = product.Id,
                TitleFa = product.TitleFa ?? string.Empty,
                TitleEn = product.TitleEn ?? string.Empty,
                CategoryCode = category,
                Url = product.Url?.Uri != null
                    ? $"https://www.digikala.com{product.Url.Uri}"
                    : string.Empty
            };

            // Extract brand from Brand field (API provides structured brand info)
            if (product.Brand != null)
            {
                refProduct.BrandCode = product.Brand.Code ?? string.Empty;
                refProduct.BrandFa = product.Brand.TitleFa ?? string.Empty;
                refProduct.BrandEn = product.Brand.TitleEn ?? string.Empty;

                // Fix: If BrandCode is empty but we have BrandFa or BrandEn, normalize it
                if (string.IsNullOrEmpty(refProduct.BrandCode))
                {
                    refProduct.BrandCode = NormalizeBrandCode(
                        !string.IsNullOrEmpty(refProduct.BrandEn) ? refProduct.BrandEn : refProduct.BrandFa);
                }
            }
            // Fallback: Extract brand from data_layer
            else if (!string.IsNullOrEmpty(product.DataLayer?.Brand))
            {
                refProduct.BrandFa = product.DataLayer.Brand;
                // Try to extract English brand from title
                refProduct.BrandEn = ExtractBrandEnFromTitle(product.TitleEn, product.DataLayer.Brand) ?? string.Empty;
                refProduct.BrandCode = NormalizeBrandCode(
                    !string.IsNullOrEmpty(refProduct.BrandEn) ? refProduct.BrandEn : refProduct.BrandFa);
            }

            // Extract category info from data_layer
            if (product.DataLayer != null)
            {
                refProduct.CategorySlug = product.DataLayer.Category ?? string.Empty;
                refProduct.SubCategory = product.DataLayer.ItemCategory2;
                refProduct.SubCategory2 = product.DataLayer.ItemCategory3;
            }

            // Extract price from default_variant
            refProduct.PriceRials = product.GetSellingPrice();
            refProduct.Status = product.Status ?? product.GetVariantStatus();

            // Extract rating
            if (product.Rating != null)
            {
                refProduct.Rating = product.Rating.Rate;
                refProduct.ReviewCount = product.Rating.Count;
            }

            // Extract main image URL
            if (product.Images?.Main?.Url != null && product.Images.Main.Url.Count > 0)
            {
                refProduct.ImageUrl = product.Images.Main.Url[0];
            }

            // Extract model from title
            refProduct.Model = ExtractModel(product.TitleEn, product.TitleFa, refProduct.BrandEn, refProduct.BrandFa, category);
            refProduct.Variant = ExtractVariant(product.TitleEn ?? product.TitleFa ?? string.Empty);

            // Extract category-specific attributes from title
            var title = product.TitleEn ?? product.TitleFa ?? string.Empty;
            var titleFa = product.TitleFa ?? string.Empty;
            ExtractCategorySpecificAttributes(refProduct, title, titleFa, category);

            return refProduct;
        }

        private void ExtractCategorySpecificAttributes(DigikalaReferenceProduct product, string title, string titleFa, string category)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Extract common fields
            product.PartNumber = ExtractPartNumber(combinedTitle, category);
            product.Color = ExtractColor(combinedTitle);

            switch (category.ToLowerInvariant())
            {
                case "mobile":
                    ExtractMobileAttributes(product, title, titleFa);
                    break;
                case "tablet":
                    ExtractTabletAttributes(product, title, titleFa);
                    break;
                case "laptop":
                    ExtractLaptopAttributes(product, title, titleFa);
                    break;
                case "speaker":
                    ExtractSpeakerAttributes(product, title, titleFa);
                    break;
                case "headphone":
                case "earphone":
                    ExtractAudioAttributes(product, title, titleFa);
                    break;
                case "powerbank":
                    ExtractPowerBankAttributes(product, title, titleFa);
                    break;
                case "charger":
                case "carcharger":
                    ExtractChargerAttributes(product, title, titleFa, category);
                    break;
                case "keyboard":
                    ExtractKeyboardAttributes(product, title, titleFa);
                    break;
                case "smartwatch":
                    ExtractSmartwatchAttributes(product, title, titleFa);
                    break;
                case "externalhdd":
                    ExtractExternalHddAttributes(product, title, titleFa);
                    break;
                case "console":
                    ExtractConsoleAttributes(product, title, titleFa);
                    break;
                case "camera":
                    ExtractCameraAttributes(product, title, titleFa);
                    break;
                case "goldcoin":
                    ExtractGoldCoinAttributes(product, title, titleFa);
                    break;
                case "cable":
                    ExtractCableAttributes(product, title, titleFa);
                    break;
                case "case":
                case "glass":
                    ExtractAccessoryAttributes(product, title, titleFa, category);
                    break;
                default:
                    // Generic extraction for unknown categories
                    var (storage, ram) = ExtractSpecs(title);
                    product.StorageGb = storage;
                    product.RamGb = ram;
                    break;
            }

            // Calculate category confidence
            product.CategoryConfidence = CalculateCategoryConfidence(product, combinedTitle, category);
        }

        /// <summary>
        /// Extracts part number from title based on category patterns.
        /// </summary>
        private string? ExtractPartNumber(string title, string category)
        {
            // Category-specific part number patterns
            var patterns = category.ToLowerInvariant() switch
            {
                "laptop" => new[]
                {
                    @"\b([A-Z]\d{3}[A-Z]{2}-[A-Z0-9]+)\b",  // E410KA-CL464
                    @"\b(G\d{3}[A-Z]{2}-[A-Z0-9]+)\b",      // G835LX-S9109
                    @"\b(MW\d{3})\b",                        // Apple MW123
                    @"\b([A-Z]{2,3}\d{4,}[A-Z]*)\b",         // Generic alphanumeric
                },
                "console" => new[]
                {
                    @"\b(CFI-\d{4}[A-Z]?)\b",               // PS5 CFI-2016A
                    @"\b(\d{4}[AB])\b",                      // 2016A, 2116B
                },
                "powerbank" => new[]
                {
                    @"\b(RPP[-]?\d+)\b",                     // Remax RPP-990
                    @"\b(PB\d{4}[A-Z]*)\b",                  // Xiaomi PB2030MI
                    @"\b(PPB\d+)\b",                         // Proone PPB5113
                    @"\b(P\d{5}[A-Z]+)\b",                   // ADATA P20000QCD
                },
                "charger" or "carcharger" => new[]
                {
                    @"\b(EP-TA\d+)\b",                       // Samsung EP-TA800
                    @"\b(T\d{4})\b",                         // Samsung T2510
                    @"\b(CA-\d+)\b",                         // Vunk CA-45
                    @"\b(LC[-]?[A-Z]\d+)\b",                 // LC-U2
                },
                "headphone" or "earphone" => new[]
                {
                    @"\b(A\d{4}[A-Z]?)\b",                   // Anker A3213
                    @"\b([A-Z]{2,3}\d{3,4})\b",              // Generic model codes
                },
                "speaker" => new[]
                {
                    @"\b(GTS[-]?\d+)\b",                     // GTS-1360
                    @"\b(GS\s*\d+)\b",                       // TSCO GS 2076
                    @"\b(A\d{2}X\d)\b",                      // Anker A31X1
                },
                "externalhdd" => new[]
                {
                    @"\b(HD\d{3}[A-Z]?)\b",                  // ADATA HD710, HD770G
                    @"\b(A\d{2})\b",                         // Silicon Power A80
                },
                _ => new[]
                {
                    @"\b([A-Z]{2,3}[-]?\d{3,5}[A-Z]*)\b",   // Generic alphanumeric pattern
                }
            };

            foreach (var pattern in patterns)
            {
                var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    return match.Groups[1].Value.ToUpperInvariant();
                }
            }

            return null;
        }

        /// <summary>
        /// Extracts color from title.
        /// </summary>
        private string? ExtractColor(string title)
        {
            var colorPatterns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Persian colors (common first)
                ["مشکی"] = "Black", ["سیاه"] = "Black", ["مشکی مات"] = "Matte Black",
                ["سفید"] = "White", ["سفید صدفی"] = "Pearl White",
                ["آبی"] = "Blue", ["نیلی"] = "Blue", ["آبی کبود"] = "Dark Blue", ["آبی آسمانی"] = "Sky Blue",
                ["سبز"] = "Green", ["سبز زیتونی"] = "Olive", ["یشمی"] = "Jade",
                ["قرمز"] = "Red", ["قرمز متالیک"] = "Metallic Red",
                ["طلایی"] = "Gold", ["رز گلد"] = "Rose Gold", ["رزگلد"] = "Rose Gold",
                ["نقره‌ای"] = "Silver", ["نقره ای"] = "Silver", ["نقره‌ای متالیک"] = "Silver",
                ["بنفش"] = "Purple", ["یاسی"] = "Lavender", ["ارغوانی"] = "Purple",
                ["صورتی"] = "Pink", ["گلبهی"] = "Coral",
                ["خاکستری"] = "Gray", ["دودی"] = "Smoke", ["تیتانیوم"] = "Titanium",
                ["نارنجی"] = "Orange",
                ["زرد"] = "Yellow", ["لیمویی"] = "Lemon",
                ["کرم"] = "Cream", ["کرمی"] = "Cream", ["بژ"] = "Beige",
                ["سرمه‌ای"] = "Navy", ["سرمه ای"] = "Navy",
                ["قهوه‌ای"] = "Brown", ["قهوه ای"] = "Brown",
                ["بژ"] = "Beige",
                ["فیروزه‌ای"] = "Turquoise", ["فیروزه ای"] = "Turquoise",
                ["زغالی"] = "Charcoal",
                ["برنز"] = "Bronze", ["برنزی"] = "Bronze",
                ["آلبالویی"] = "Cherry",
                // English colors
                ["black"] = "Black", ["phantom black"] = "Phantom Black", ["midnight black"] = "Midnight Black",
                ["white"] = "White", ["pearl white"] = "Pearl White",
                ["blue"] = "Blue", ["deep blue"] = "Deep Blue", ["sky blue"] = "Sky Blue",
                ["green"] = "Green", ["mint"] = "Mint", ["sage"] = "Sage", ["olive"] = "Olive",
                ["red"] = "Red", ["burgundy"] = "Burgundy",
                ["gold"] = "Gold", ["rose gold"] = "Rose Gold",
                ["silver"] = "Silver", ["chrome"] = "Chrome",
                ["purple"] = "Purple", ["lavender"] = "Lavender", ["violet"] = "Violet",
                ["pink"] = "Pink", ["coral"] = "Coral",
                ["gray"] = "Gray", ["grey"] = "Gray", ["space gray"] = "Space Gray", ["space grey"] = "Space Gray",
                ["orange"] = "Orange",
                ["yellow"] = "Yellow",
                ["navy"] = "Navy",
                ["midnight"] = "Midnight",
                ["starlight"] = "Starlight",
                ["graphite"] = "Graphite",
                ["titanium"] = "Titanium", ["natural titanium"] = "Natural Titanium",
                ["bronze"] = "Bronze",
                ["cream"] = "Cream", ["beige"] = "Beige",
                ["brown"] = "Brown",
                ["burgundy"] = "Burgundy",
                ["charcoal"] = "Charcoal",
            };

            // Try to find color in title - check longer patterns first
            var sortedColors = colorPatterns.OrderByDescending(c => c.Key.Length);
            foreach (var color in sortedColors)
            {
                // Use word boundary for English colors, simple contains for Persian
                if (Regex.IsMatch(color.Key, @"^[a-zA-Z\s]+$"))
                {
                    // English - use word boundary
                    if (Regex.IsMatch(title, $@"\b{Regex.Escape(color.Key)}\b", RegexOptions.IgnoreCase))
                        return color.Value;
                }
                else
                {
                    // Persian - simple contains
                    if (title.Contains(color.Key, StringComparison.OrdinalIgnoreCase))
                        return color.Value;
                }
            }

            return null;
        }

        /// <summary>
        /// Calculates category confidence based on agreement between category indicators.
        /// </summary>
        private CategoryConfidence CalculateCategoryConfidence(DigikalaReferenceProduct product, string title, string assignedCategory)
        {
            var categorySlug = product.CategorySlug?.ToLowerInvariant() ?? string.Empty;
            var titleLower = title.ToLowerInvariant();

            // Define expected keywords for each category
            var categoryKeywords = assignedCategory.ToLowerInvariant() switch
            {
                "mobile" => new[] { "mobile", "phone", "گوشی", "موبایل", "smartphone" },
                "tablet" => new[] { "tablet", "تبلت", "ipad" },
                "laptop" => new[] { "laptop", "notebook", "لپ تاپ", "لپتاپ", "ultrabook" },
                "smartwatch" => new[] { "watch", "ساعت", "band", "مچ بند", "wearable" },
                "headphone" => new[] { "headphone", "headset", "هدفون", "هدست" },
                "earphone" => new[] { "earphone", "earbuds", "handsfree", "هندزفری", "ایرپاد", "buds" },
                "speaker" => new[] { "speaker", "اسپیکر", "بلندگو" },
                "powerbank" => new[] { "powerbank", "power bank", "پاوربانک", "شارژر همراه" },
                "charger" => new[] { "charger", "شارژر", "آداپتور", "adapter" },
                "carcharger" => new[] { "car charger", "فندکی", "car" },
                "keyboard" => new[] { "keyboard", "کیبورد" },
                "externalhdd" => new[] { "external", "هارد", "hard disk", "hdd", "ssd" },
                "console" => new[] { "playstation", "xbox", "nintendo", "کنسول", "console" },
                "camera" => new[] { "camera", "دوربین" },
                "goldcoin" => new[] { "gold", "طلا", "سکه", "coin", "شمش" },
                "cable" => new[] { "cable", "کابل" },
                "case" => new[] { "case", "cover", "کیف", "قاب" },
                "glass" => new[] { "glass", "protector", "محافظ", "گلس" },
                _ => Array.Empty<string>()
            };

            // Check for contamination indicators
            var contaminationKeywords = assignedCategory.ToLowerInvariant() switch
            {
                "smartwatch" => new[] { "pedometer", "گام شمار", "قدم شمار", "medical", "پزشکی" },
                "camera" => new[] { "microscope", "میکروسکوپ", "telescope", "تلسکوپ", "binocular" },
                "charger" => new[] { "powerbank", "پاوربانک" },
                "tablet" => new[] { "digital paper", "کاغذ دیجیتال", "e-ink", "writing tablet" },
                _ => Array.Empty<string>()
            };

            // Count matches
            var keywordMatches = categoryKeywords.Count(k =>
                titleLower.Contains(k) || categorySlug.Contains(k));

            var contaminationMatches = contaminationKeywords.Count(k =>
                titleLower.Contains(k) || categorySlug.Contains(k));

            // Determine confidence
            if (contaminationMatches > 0)
            {
                return CategoryConfidence.Low;
            }

            if (keywordMatches >= 2)
            {
                return CategoryConfidence.High;
            }

            if (keywordMatches == 1)
            {
                return CategoryConfidence.Medium;
            }

            // Check if slug matches expected category
            var expectedSlugs = GetExpectedSlugs(assignedCategory);
            if (expectedSlugs.Any(s => categorySlug.Contains(s)))
            {
                return CategoryConfidence.High;
            }

            return CategoryConfidence.Medium;
        }

        private static string[] GetExpectedSlugs(string category)
        {
            return category.ToLowerInvariant() switch
            {
                "mobile" => new[] { "mobile-phone", "smartphone" },
                "tablet" => new[] { "tablet", "ipad" },
                "laptop" => new[] { "notebook", "laptop", "ultrabook" },
                "smartwatch" => new[] { "wearable", "smart-watch", "smartwatch" },
                "headphone" => new[] { "headphone" },
                "earphone" => new[] { "bluetooth-headphone", "earphone", "handsfree" },
                "speaker" => new[] { "speaker" },
                "powerbank" => new[] { "power-bank" },
                "charger" => new[] { "mobile-charger", "charger" },
                "carcharger" => new[] { "car-charger" },
                "keyboard" => new[] { "keyboard" },
                "externalhdd" => new[] { "external-hard-disk", "external-ssd" },
                "console" => new[] { "gaming-console", "station-gaming" },
                "camera" => new[] { "camera", "digital-camera" },
                "goldcoin" => new[] { "gold-coin", "bullion" },
                "cable" => new[] { "charging-cable", "cable" },
                "case" => new[] { "mobile-phone-case", "case" },
                "glass" => new[] { "screen-protector", "glass" },
                _ => Array.Empty<string>()
            };
        }

        private void ExtractMobileAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            var (storage, ram) = ExtractSpecs(combinedTitle);
            product.StorageGb = storage;
            product.RamGb = ram;

            // Network (4G/5G) - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"\b5G\b", RegexOptions.IgnoreCase))
                product.Network = "5G";
            else if (Regex.IsMatch(combinedTitle, @"\b4G\b|LTE", RegexOptions.IgnoreCase))
                product.Network = "4G";

            // SIM count
            if (Regex.IsMatch(combinedTitle, @"دو سیم|Dual SIM|2 SIM", RegexOptions.IgnoreCase))
                product.SimCount = "Dual";
            else if (Regex.IsMatch(combinedTitle, @"تک سیم|Single SIM", RegexOptions.IgnoreCase))
                product.SimCount = "Single";

            // Chipset (Soft)
            var chipsetMatch = Regex.Match(combinedTitle, @"(Snapdragon\s*\d+|Dimensity\s*\d+|Exynos\s*\d+|A\d+\s*Bionic|Helio\s*[A-Z]\d+)", RegexOptions.IgnoreCase);
            if (chipsetMatch.Success)
            {
                product.Chipset = chipsetMatch.Groups[1].Value.Trim();
            }

            // Battery capacity (Soft)
            var batteryMatch = Regex.Match(combinedTitle, @"(\d{4,5})\s*(?:mAh|میلی\s*آمپر)", RegexOptions.IgnoreCase);
            if (batteryMatch.Success && int.TryParse(batteryMatch.Groups[1].Value, out var battery))
            {
                product.BatteryCapacityMah = battery;
            }

            // Screen size (Soft)
            var screenMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
            if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screenSize))
            {
                product.ScreenSizeInch = screenSize;
            }
        }

        private void ExtractTabletAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";
            var (storage, ram) = ExtractSpecs(combinedTitle);
            product.StorageGb = storage;
            product.RamGb = ram;

            // DeviceKind discriminator (required)
            if (Regex.IsMatch(combinedTitle, @"e-?ink|کاغذ\s*دیجیتال|digital\s*paper", RegexOptions.IgnoreCase))
                product.DeviceKind = "DigitalPaper";
            else if (Regex.IsMatch(combinedTitle, @"e-?reader|کتابخوان", RegexOptions.IgnoreCase))
                product.DeviceKind = "EReader";
            else if (Regex.IsMatch(combinedTitle, @"writing\s*tablet|تخته\s*نوشتن|طراحی", RegexOptions.IgnoreCase))
                product.DeviceKind = "WritingTablet";
            else
                product.DeviceKind = "Tablet";

            // Screen size: "10.1 اینچ", "11 inch"
            var screenMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
            if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screenSize))
            {
                product.ScreenSizeInch = screenSize;
            }

            // ScreenTech (E-ink/LCD/OLED)
            if (Regex.IsMatch(combinedTitle, @"e-?ink|ای\s*اینک", RegexOptions.IgnoreCase))
                product.ScreenTech = "E-ink";
            else if (Regex.IsMatch(combinedTitle, @"OLED|اولد|AMOLED", RegexOptions.IgnoreCase))
                product.ScreenTech = "OLED";
            else if (Regex.IsMatch(combinedTitle, @"LCD|IPS", RegexOptions.IgnoreCase))
                product.ScreenTech = "LCD";

            // HasStylus
            product.HasStylus = Regex.IsMatch(combinedTitle, @"stylus|قلم|pencil|S Pen", RegexOptions.IgnoreCase);

            // Network (WiFi/LTE)
            if (Regex.IsMatch(combinedTitle, @"LTE|4G|5G|سیم\s*کارت", RegexOptions.IgnoreCase))
                product.Network = "LTE";
            else if (Regex.IsMatch(combinedTitle, @"WiFi\s*Only|وای\s*فای", RegexOptions.IgnoreCase))
                product.Network = "WiFi";

            // Camera resolution: "رزولوشن 13 مگاپیکسل", "13 MP"
            var resMatch = Regex.Match(combinedTitle, @"(?:رزولوشن|resolution)?\s*(\d+)\s*(?:مگاپیکسل|MP)", RegexOptions.IgnoreCase);
            if (resMatch.Success && int.TryParse(resMatch.Groups[1].Value, out var resolution))
            {
                product.ResolutionMp = resolution;
            }
        }

        private void ExtractLaptopAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Screen size
            var screenMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
            if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screenSize))
            {
                product.ScreenSizeInch = screenSize;
            }

            // RAM: Look for patterns like "8GB DDR5", "16GB LPDDR5", "32GB RAM"
            // Must be followed by DDR/LPDDR/RAM to distinguish from storage
            var ramMatch = Regex.Match(combinedTitle, @"(\d+)\s*GB\s*(DDR\d*|LPDDR\d*|RAM)", RegexOptions.IgnoreCase);
            if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram) && ram <= 128)
            {
                product.RamGb = ram;
            }

            // RAM Type: "DDR5 4800MHz", "LPDDR5 3200MHz"
            var ramTypeMatch = Regex.Match(combinedTitle, @"((?:LP)?DDR\d+)(?:\s*(\d+MHz))?", RegexOptions.IgnoreCase);
            if (ramTypeMatch.Success)
            {
                product.RamType = ramTypeMatch.Groups[0].Value.Trim();
            }

            // Storage: Look for patterns like "512GB SSD", "1TB NVMe", "64GB eMMC"
            // Must be followed by SSD/NVMe/eMMC/HDD OR be large values (256GB+) without DDR
            // First try explicit storage type patterns
            var explicitStorageMatch = Regex.Match(combinedTitle, @"(\d+)\s*(GB|TB)\s*(SSD|eMMC|NVMe|HDD)", RegexOptions.IgnoreCase);
            if (explicitStorageMatch.Success && int.TryParse(explicitStorageMatch.Groups[1].Value, out var explicitStorage))
            {
                if (explicitStorageMatch.Groups[2].Value.Equals("TB", StringComparison.OrdinalIgnoreCase))
                    explicitStorage *= 1024;
                product.StorageGb = explicitStorage;
                product.StorageType = explicitStorageMatch.Groups[3].Value.ToUpperInvariant();
            }
            else
            {
                // Fallback: Look for large GB values not followed by DDR (likely storage)
                var fallbackStorageMatch = Regex.Match(combinedTitle, @"(\d+)\s*(GB|TB)(?!\s*(?:DDR|LPDDR|RAM))", RegexOptions.IgnoreCase);
                if (fallbackStorageMatch.Success && int.TryParse(fallbackStorageMatch.Groups[1].Value, out var fallbackStorage))
                {
                    if (fallbackStorageMatch.Groups[2].Value.Equals("TB", StringComparison.OrdinalIgnoreCase))
                        fallbackStorage *= 1024;
                    // Only use as storage if it's a typical storage size (64+) and larger than RAM
                    if (fallbackStorage >= 64 && (product.RamGb == null || fallbackStorage > product.RamGb * 4))
                    {
                        product.StorageGb = fallbackStorage;
                    }
                }

                // Detect storage type from context
                if (product.StorageGb != null)
                {
                    if (Regex.IsMatch(combinedTitle, @"\bSSD\b", RegexOptions.IgnoreCase))
                        product.StorageType = "SSD";
                    else if (Regex.IsMatch(combinedTitle, @"\bNVMe\b", RegexOptions.IgnoreCase))
                        product.StorageType = "NVMe";
                    else if (Regex.IsMatch(combinedTitle, @"\beMMC\b", RegexOptions.IgnoreCase))
                        product.StorageType = "eMMC";
                    else if (Regex.IsMatch(combinedTitle, @"\bHDD\b", RegexOptions.IgnoreCase))
                        product.StorageType = "HDD";
                }
            }

            // StorageInterface (NVMe/SATA/eMMC)
            if (Regex.IsMatch(combinedTitle, @"NVMe|PCIe", RegexOptions.IgnoreCase))
                product.StorageInterface = "NVMe";
            else if (Regex.IsMatch(combinedTitle, @"SATA", RegexOptions.IgnoreCase))
                product.StorageInterface = "SATA";

            // CPU: "i7 13650HX", "Core Ultra 9 275HX", "M4", "Ryzen 7"
            var cpuMatch = Regex.Match(combinedTitle, @"(i[357][-\s]?\d+[A-Z]*|Core\s*(?:Ultra\s*)?\d+\s*\d*[A-Z]*|M\d+(?:\s*Pro)?(?:\s*Max)?|Ryzen\s*\d+\s*\d*[A-Z]*|Celeron\s*[A-Z]*\d*|Athlon\s*\d+[A-Z]*|Pentium\s*[A-Z]*\d*)", RegexOptions.IgnoreCase);
            if (cpuMatch.Success)
            {
                product.Cpu = cpuMatch.Groups[1].Value.Trim();
            }

            // GPU: "RTX 5090 24GB", "RTX5050 8GB"
            var gpuMatch = Regex.Match(combinedTitle, @"(RTX\s*\d+(?:\s*\d+GB)?|GTX\s*\d+|Radeon\s*[A-Z]*\s*\d+|Intel\s*(?:UHD|Iris)?\s*Graphics)", RegexOptions.IgnoreCase);
            if (gpuMatch.Success)
            {
                product.Gpu = gpuMatch.Groups[1].Value.Trim();
            }

            // Resolution: "FHD", "QHD", "4K"
            var resMatch = Regex.Match(combinedTitle, @"\b(FHD|QHD|4K|UHD|HD|WQXGA|OLED)\b", RegexOptions.IgnoreCase);
            if (resMatch.Success)
            {
                product.Resolution = resMatch.Groups[1].Value.ToUpperInvariant();
            }

            // Panel Type (IPS/TN/OLED)
            if (Regex.IsMatch(combinedTitle, @"\bOLED\b", RegexOptions.IgnoreCase))
                product.PanelType = "OLED";
            else if (Regex.IsMatch(combinedTitle, @"\bIPS\b", RegexOptions.IgnoreCase))
                product.PanelType = "IPS";
            else if (Regex.IsMatch(combinedTitle, @"\bTN\b", RegexOptions.IgnoreCase))
                product.PanelType = "TN";
            else if (Regex.IsMatch(combinedTitle, @"\bVA\b", RegexOptions.IgnoreCase))
                product.PanelType = "VA";

            // Refresh Rate: "144Hz", "240Hz"
            var refreshMatch = Regex.Match(combinedTitle, @"(\d+)\s*Hz", RegexOptions.IgnoreCase);
            if (refreshMatch.Success && int.TryParse(refreshMatch.Groups[1].Value, out var refresh))
            {
                product.RefreshRateHz = refresh;
            }
        }

        private void ExtractSpeakerAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // SpeakerKind discriminator (required)
            if (Regex.IsMatch(combinedTitle, @"ساندبار|Soundbar", RegexOptions.IgnoreCase))
            {
                product.SpeakerKind = "Soundbar";
                product.SpeakerType = "Soundbar";
            }
            else if (Regex.IsMatch(combinedTitle, @"Party|پارتی", RegexOptions.IgnoreCase))
            {
                product.SpeakerKind = "PartySpeaker";
                product.SpeakerType = "Party";
            }
            else if (Regex.IsMatch(combinedTitle, @"Smart|هوشمند|Alexa|Google", RegexOptions.IgnoreCase))
            {
                product.SpeakerKind = "SmartSpeaker";
                product.SpeakerType = "Smart";
            }
            else if (Regex.IsMatch(combinedTitle, @"دسکتاپ|Desktop|PC Speaker|گیمینگ|Gaming", RegexOptions.IgnoreCase))
            {
                product.SpeakerKind = "PCSpeaker";
                product.SpeakerType = Regex.IsMatch(combinedTitle, @"گیمینگ|Gaming", RegexOptions.IgnoreCase) ? "Gaming" : "Desktop";
            }
            else if (Regex.IsMatch(combinedTitle, @"Bookshelf|رومیزی", RegexOptions.IgnoreCase))
            {
                product.SpeakerKind = "Bookshelf";
                product.SpeakerType = "Bookshelf";
            }
            else
            {
                product.SpeakerKind = "PortableBluetooth";
                product.SpeakerType = Regex.IsMatch(combinedTitle, @"بلوتوثی|Bluetooth", RegexOptions.IgnoreCase) ? "Bluetooth" : "Portable";
            }

            // ConnectionType
            if (Regex.IsMatch(combinedTitle, @"Bluetooth|بلوتوث", RegexOptions.IgnoreCase))
                product.ConnectionType = "Bluetooth";
            else if (Regex.IsMatch(combinedTitle, @"WiFi|وای\s*فای", RegexOptions.IgnoreCase))
                product.ConnectionType = "WiFi";
            else if (Regex.IsMatch(combinedTitle, @"AUX|جک|3\.5mm", RegexOptions.IgnoreCase))
                product.ConnectionType = "AUX";
            else if (Regex.IsMatch(combinedTitle, @"USB", RegexOptions.IgnoreCase))
                product.ConnectionType = "USB";

            // Power in Watts: "120W", "50 وات" - use PowerRmsWatt
            var powerMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:W|وات|Watt)", RegexOptions.IgnoreCase);
            if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            {
                product.PowerRmsWatt = power;
                product.PowerWatt = power; // Legacy
            }

            // Battery capacity for portable speakers
            var batteryMatch = Regex.Match(combinedTitle, @"(\d{3,5})\s*(?:mAh|میلی\s*آمپر)", RegexOptions.IgnoreCase);
            if (batteryMatch.Success && int.TryParse(batteryMatch.Groups[1].Value, out var battery))
            {
                product.SpeakerBatteryMah = battery;
            }

            // Water resistance
            product.IsWaterResistant = Regex.IsMatch(combinedTitle, @"IP\d+|ضد\s*آب|Water\s*Resist", RegexOptions.IgnoreCase);

            // Has microphone (for karaoke)
            product.HasMicrophone = Regex.IsMatch(combinedTitle, @"میکروفون|Microphone|Mic|کارائوکه|Karaoke", RegexOptions.IgnoreCase);
        }

        private void ExtractAudioAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // AudioDeviceKind discriminator (required)
            if (Regex.IsMatch(combinedTitle, @"TWS|True Wireless|ایرپاد|AirPods|Buds", RegexOptions.IgnoreCase))
            {
                product.AudioDeviceKind = "TWS";
                product.AudioType = "TWS";
            }
            else if (Regex.IsMatch(combinedTitle, @"Neckband|گردنی|دور گردن", RegexOptions.IgnoreCase))
            {
                product.AudioDeviceKind = "Neckband";
                product.AudioType = "Bluetooth";
            }
            else if (Regex.IsMatch(combinedTitle, @"Over\s*Ear|دور گوش|فول\s*سایز", RegexOptions.IgnoreCase))
            {
                product.AudioDeviceKind = "OverEar";
                product.AudioType = Regex.IsMatch(combinedTitle, @"گیمینگ|Gaming", RegexOptions.IgnoreCase) ? "Gaming" : "Bluetooth";
            }
            else if (Regex.IsMatch(combinedTitle, @"On\s*Ear", RegexOptions.IgnoreCase))
            {
                product.AudioDeviceKind = "OnEar";
                product.AudioType = "Bluetooth";
            }
            else if (Regex.IsMatch(combinedTitle, @"گیمینگ|Gaming|Headset", RegexOptions.IgnoreCase))
            {
                product.AudioDeviceKind = "GamingHeadset";
                product.AudioType = "Gaming";
            }
            else if (Regex.IsMatch(combinedTitle, @"با سیم|Wired|سیمی", RegexOptions.IgnoreCase))
            {
                product.AudioDeviceKind = "WiredEarphone";
                product.AudioType = "Wired";
            }
            else
            {
                product.AudioDeviceKind = "TWS"; // Default for bluetooth earphones
                product.AudioType = "Bluetooth";
            }

            // ConnectionType (Hard Reject)
            if (Regex.IsMatch(combinedTitle, @"با سیم|Wired|سیمی", RegexOptions.IgnoreCase))
            {
                product.ConnectionType = "Wired";

                // ConnectorType for wired (Hard Reject)
                if (Regex.IsMatch(combinedTitle, @"USB-C|تایپ\s*سی|Type-C", RegexOptions.IgnoreCase))
                    product.ConnectorType = "USB-C";
                else if (Regex.IsMatch(combinedTitle, @"Lightning|لایتنینگ", RegexOptions.IgnoreCase))
                    product.ConnectorType = "Lightning";
                else if (Regex.IsMatch(combinedTitle, @"3\.5\s*mm|جک|AUX", RegexOptions.IgnoreCase))
                    product.ConnectorType = "3.5mm";
            }
            else if (Regex.IsMatch(combinedTitle, @"2\.4\s*GHz|دانگل|Dongle", RegexOptions.IgnoreCase))
            {
                product.ConnectionType = "2.4GHz";
            }
            else
            {
                product.ConnectionType = "Bluetooth";
            }

            // Bluetooth version
            var btMatch = Regex.Match(combinedTitle, @"Bluetooth\s*(\d+\.\d+)", RegexOptions.IgnoreCase);
            if (btMatch.Success)
            {
                product.BluetoothVersion = btMatch.Groups[1].Value;
            }

            // ANC
            product.HasANC = Regex.IsMatch(combinedTitle, @"ANC|Noise Cancel|نویز کنسل|حذف نویز|Active Noise", RegexOptions.IgnoreCase);

            // Microphone
            product.HasMicrophone = Regex.IsMatch(combinedTitle, @"میکروفون|Microphone|Mic|هندزفری|Handsfree", RegexOptions.IgnoreCase);

            // Audio codec (Soft)
            if (Regex.IsMatch(combinedTitle, @"LDAC", RegexOptions.IgnoreCase))
                product.AudioCodec = "LDAC";
            else if (Regex.IsMatch(combinedTitle, @"aptX", RegexOptions.IgnoreCase))
                product.AudioCodec = "aptX";
            else if (Regex.IsMatch(combinedTitle, @"AAC", RegexOptions.IgnoreCase))
                product.AudioCodec = "AAC";

            // Battery life hours
            var batteryMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:ساعت|hour|h)\s*(?:battery|باتری)?", RegexOptions.IgnoreCase);
            if (batteryMatch.Success && int.TryParse(batteryMatch.Groups[1].Value, out var hours) && hours <= 100)
            {
                product.BatteryLifeHours = hours;
            }
        }

        private void ExtractPowerBankAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // ChargingMode discriminator (required)
            if (Regex.IsMatch(combinedTitle, @"MagSafe|مگ\s*سیف", RegexOptions.IgnoreCase))
                product.ChargingMode = "MagSafeCompatible";
            else if (Regex.IsMatch(combinedTitle, @"Wireless|بی\s*سیم|Qi", RegexOptions.IgnoreCase))
                product.ChargingMode = "WirelessQi";
            else
                product.ChargingMode = "WiredOnly";

            // Max output power in Watts: "22.5 وات", "33W"
            var powerMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:W|وات|Watt)", RegexOptions.IgnoreCase);
            if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value.Split('.')[0], out var power))
            {
                product.MaxOutputWatt = power;
                product.PowerWatt = power; // Legacy
            }

            // Capacity in mAh: "20000 میلی آمپر ساعت", "10000mAh" - Hard Reject
            var capacityMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:میلی\s*آمپر|mAh|میلی_آمپر)", RegexOptions.IgnoreCase);
            if (capacityMatch.Success && int.TryParse(capacityMatch.Groups[1].Value, out var capacity))
            {
                product.CapacityMah = capacity;
            }

            // PortTypes (USB-A, USB-C)
            var portTypes = new List<string>();
            if (Regex.IsMatch(combinedTitle, @"USB-A|USB\s*Type-A", RegexOptions.IgnoreCase))
                portTypes.Add("USB-A");
            if (Regex.IsMatch(combinedTitle, @"USB-C|Type-C|تایپ\s*سی", RegexOptions.IgnoreCase))
                portTypes.Add("USB-C");
            if (portTypes.Count > 0)
                product.PortTypes = string.Join(",", portTypes);

            // ProtocolSupport (PD/QC)
            var protocols = new List<string>();
            if (Regex.IsMatch(combinedTitle, @"PD|Power Delivery", RegexOptions.IgnoreCase))
                protocols.Add("PD");
            if (Regex.IsMatch(combinedTitle, @"QC|Quick Charge", RegexOptions.IgnoreCase))
                protocols.Add("QC");
            if (Regex.IsMatch(combinedTitle, @"PPS", RegexOptions.IgnoreCase))
                protocols.Add("PPS");
            if (protocols.Count > 0)
                product.ProtocolSupport = string.Join(",", protocols);

            // Port count
            var portMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:پورت|Port)", RegexOptions.IgnoreCase);
            if (portMatch.Success && int.TryParse(portMatch.Groups[1].Value, out var ports))
            {
                product.PortCount = ports;
            }
        }

        private void ExtractChargerAttributes(DigikalaReferenceProduct product, string title, string titleFa, string category)
        {
            var combinedTitle = $"{title} {titleFa}";

            // ChargerKind discriminator (required)
            if (category.Equals("carcharger", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(combinedTitle, @"فندکی|Car\s*Charger", RegexOptions.IgnoreCase))
            {
                product.ChargerKind = "CarCharger";
                product.ChargerType = "Car";
            }
            else if (Regex.IsMatch(combinedTitle, @"Wireless|بی\s*سیم|Qi", RegexOptions.IgnoreCase))
            {
                product.ChargerKind = "WirelessCharger";
                product.ChargerType = "Wireless";
            }
            else if (Regex.IsMatch(combinedTitle, @"GaN|گان", RegexOptions.IgnoreCase))
            {
                product.ChargerKind = "GaNCharger";
                product.ChargerType = "Wall";
            }
            else if (Regex.IsMatch(combinedTitle, @"Hub|هاب|\d+\s*Port", RegexOptions.IgnoreCase))
            {
                product.ChargerKind = "MultiPortHub";
                product.ChargerType = "Wall";
            }
            else
            {
                product.ChargerKind = "WallCharger";
                product.ChargerType = "Wall";
            }

            // Max output power in Watts: "45 وات", "25W" - Hard Reject
            var powerMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:W|وات|Watt)", RegexOptions.IgnoreCase);
            if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            {
                product.MaxOutputWatt = power;
                product.PowerWatt = power; // Legacy
            }

            // Port count: "2 پورت", "3 Port" - Hard Reject
            var portMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:پورت|Port)", RegexOptions.IgnoreCase);
            if (portMatch.Success && int.TryParse(portMatch.Groups[1].Value, out var ports))
            {
                product.PortCount = ports;
            }

            // PortTypes (USB-A, USB-C)
            var portTypes = new List<string>();
            if (Regex.IsMatch(combinedTitle, @"USB-A|USB\s*Type-A", RegexOptions.IgnoreCase))
                portTypes.Add("USB-A");
            if (Regex.IsMatch(combinedTitle, @"USB-C|Type-C|تایپ\s*سی", RegexOptions.IgnoreCase))
                portTypes.Add("USB-C");
            if (portTypes.Count > 0)
                product.PortTypes = string.Join(",", portTypes);

            // ProtocolSupport (PD/QC/PPS)
            var protocols = new List<string>();
            if (Regex.IsMatch(combinedTitle, @"PD|Power Delivery", RegexOptions.IgnoreCase))
                protocols.Add("PD");
            if (Regex.IsMatch(combinedTitle, @"QC|Quick Charge", RegexOptions.IgnoreCase))
                protocols.Add("QC");
            if (Regex.IsMatch(combinedTitle, @"PPS", RegexOptions.IgnoreCase))
                protocols.Add("PPS");
            if (protocols.Count > 0)
                product.ProtocolSupport = string.Join(",", protocols);

            // PlugType (EU/UK/US) - Soft
            if (Regex.IsMatch(combinedTitle, @"اروپا|EU|European", RegexOptions.IgnoreCase))
                product.PlugType = "EU";
            else if (Regex.IsMatch(combinedTitle, @"UK|British|انگلیسی", RegexOptions.IgnoreCase))
                product.PlugType = "UK";
            else if (Regex.IsMatch(combinedTitle, @"US|American|آمریکایی", RegexOptions.IgnoreCase))
                product.PlugType = "US";

            // CableIncluded
            product.CableIncluded = Regex.IsMatch(combinedTitle, @"همراه\s*کابل|with cable|کابل\s*دار", RegexOptions.IgnoreCase);
        }

        private void ExtractKeyboardAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // PeripheralType discriminator (required)
            if (Regex.IsMatch(combinedTitle, @"ماوس|Mouse", RegexOptions.IgnoreCase) &&
                !Regex.IsMatch(combinedTitle, @"کیبورد|Keyboard", RegexOptions.IgnoreCase))
            {
                product.PeripheralType = "Mouse";
            }
            else if (Regex.IsMatch(combinedTitle, @"Combo|ست|کیبورد.*ماوس|ماوس.*کیبورد", RegexOptions.IgnoreCase))
            {
                product.PeripheralType = "Combo";
            }
            else
            {
                product.PeripheralType = "Keyboard";
            }

            // ConnectionType (Hard Reject)
            if (Regex.IsMatch(combinedTitle, @"بلوتوث|Bluetooth", RegexOptions.IgnoreCase))
                product.ConnectionType = "Bluetooth";
            else if (Regex.IsMatch(combinedTitle, @"2\.4\s*GHz|Wireless|بی\s*سیم", RegexOptions.IgnoreCase))
                product.ConnectionType = "Wireless2.4";
            else
                product.ConnectionType = "Wired";

            // Switch type
            if (Regex.IsMatch(combinedTitle, @"مکانیکال|Mechanical", RegexOptions.IgnoreCase))
                product.SwitchType = "Mechanical";
            else if (Regex.IsMatch(combinedTitle, @"ممبران|Membrane", RegexOptions.IgnoreCase))
                product.SwitchType = "Membrane";

            // Keyboard size
            if (Regex.IsMatch(combinedTitle, @"Full\s*Size|فول\s*سایز", RegexOptions.IgnoreCase))
                product.KeyboardSize = "Full";
            else if (Regex.IsMatch(combinedTitle, @"Tenkeyless|TKL", RegexOptions.IgnoreCase))
                product.KeyboardSize = "TKL";
            else if (Regex.IsMatch(combinedTitle, @"60%|65%|75%", RegexOptions.IgnoreCase))
                product.KeyboardSize = "Compact";

            // Layout (Soft)
            if (Regex.IsMatch(combinedTitle, @"فارسی|Persian|FA", RegexOptions.IgnoreCase))
                product.Layout = "FA";
            else if (Regex.IsMatch(combinedTitle, @"عربی|Arabic|AR", RegexOptions.IgnoreCase))
                product.Layout = "AR";
            else if (Regex.IsMatch(combinedTitle, @"US|انگلیسی|English", RegexOptions.IgnoreCase))
                product.Layout = "US";

            // Lighting
            if (Regex.IsMatch(combinedTitle, @"RGB", RegexOptions.IgnoreCase))
                product.Lighting = "RGB";
            else if (Regex.IsMatch(combinedTitle, @"تک رنگ|Single|Backlit", RegexOptions.IgnoreCase))
                product.Lighting = "Single";

            // Mouse DPI (if Mouse or Combo)
            if (product.PeripheralType == "Mouse" || product.PeripheralType == "Combo")
            {
                var dpiMatch = Regex.Match(combinedTitle, @"(\d{3,5})\s*DPI", RegexOptions.IgnoreCase);
                if (dpiMatch.Success && int.TryParse(dpiMatch.Groups[1].Value, out var dpi))
                {
                    product.DpiMax = dpi;
                }
            }
        }

        private void ExtractSmartwatchAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // WearableKind discriminator (required)
            if (Regex.IsMatch(combinedTitle, @"گام\s*شمار|قدم\s*شمار|Pedometer", RegexOptions.IgnoreCase))
                product.WearableKind = "Pedometer";
            else if (Regex.IsMatch(combinedTitle, @"مچ\s*بند|Fitness\s*Band|Smart\s*Band", RegexOptions.IgnoreCase))
                product.WearableKind = "FitnessBand";
            else if (Regex.IsMatch(combinedTitle, @"Smart\s*Ring|انگشتر", RegexOptions.IgnoreCase))
                product.WearableKind = "SmartRing";
            else if (Regex.IsMatch(combinedTitle, @"پزشکی|Medical", RegexOptions.IgnoreCase))
                product.WearableKind = "MedicalWearable";
            else
                product.WearableKind = "Smartwatch";

            // Case Size in mm: "42 میلی متر", "46mm"
            var sizeMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:میلی\s*متر|میلی_متر|mm)", RegexOptions.IgnoreCase);
            if (sizeMatch.Success && int.TryParse(sizeMatch.Groups[1].Value, out var size))
            {
                product.CaseSizeMm = size;
                product.SizeMm = size; // Legacy
            }

            // CompatibleOS
            if (Regex.IsMatch(combinedTitle, @"Apple|آیفون|iPhone|iOS", RegexOptions.IgnoreCase) &&
                !Regex.IsMatch(combinedTitle, @"Android|اندروید", RegexOptions.IgnoreCase))
                product.CompatibleOS = "iOS";
            else if (Regex.IsMatch(combinedTitle, @"Android|اندروید", RegexOptions.IgnoreCase) &&
                     !Regex.IsMatch(combinedTitle, @"Apple|آیفون|iOS", RegexOptions.IgnoreCase))
                product.CompatibleOS = "Android";
            else
                product.CompatibleOS = "Both";

            // WatchConnectivity
            if (Regex.IsMatch(combinedTitle, @"LTE|سلولار|Cellular", RegexOptions.IgnoreCase))
                product.WatchConnectivity = "LTE";
            else if (Regex.IsMatch(combinedTitle, @"WiFi|GPS", RegexOptions.IgnoreCase))
                product.WatchConnectivity = "WiFi";
            else
                product.WatchConnectivity = "Bluetooth";

            // Band type
            if (Regex.IsMatch(combinedTitle, @"سیلیکون|Silicone", RegexOptions.IgnoreCase))
                product.BandType = "Silicone";
            else if (Regex.IsMatch(combinedTitle, @"چرم|Leather", RegexOptions.IgnoreCase))
                product.BandType = "Leather";
            else if (Regex.IsMatch(combinedTitle, @"تیتانیوم|Titanium|فلز|Metal|استیل|Steel", RegexOptions.IgnoreCase))
                product.BandType = "Metal";
            else if (Regex.IsMatch(combinedTitle, @"Nylon|نایلون|Fabric|پارچه", RegexOptions.IgnoreCase))
                product.BandType = "Fabric";

            // Water resistance
            var waterMatch = Regex.Match(combinedTitle, @"(IP\d+|\d+\s*ATM|ضد\s*آب)", RegexOptions.IgnoreCase);
            if (waterMatch.Success)
            {
                product.WaterResistanceRating = waterMatch.Groups[1].Value.Trim();
            }

            // GPS
            product.HasGPS = Regex.IsMatch(combinedTitle, @"GPS|جی\s*پی\s*اس", RegexOptions.IgnoreCase);

            // NFC
            product.HasNFC = Regex.IsMatch(combinedTitle, @"NFC|ان\s*اف\s*سی", RegexOptions.IgnoreCase);

            // Screen size
            var screenMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
            if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screenSize))
            {
                product.ScreenSizeInch = screenSize;
            }
        }

        private void ExtractExternalHddAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // DriveType discriminator (HDD/SSD) - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"\bSSD\b|Solid State", RegexOptions.IgnoreCase))
                product.DriveType = "SSD";
            else
                product.DriveType = "HDD";

            // Capacity in TB: "یک ترابایت", "2TB", "دو ترابایت"
            var persianNumbers = new Dictionary<string, double>
            {
                ["یک"] = 1, ["دو"] = 2, ["سه"] = 3, ["چهار"] = 4, ["پنج"] = 5
            };

            foreach (var pn in persianNumbers)
            {
                if (Regex.IsMatch(combinedTitle, $@"{pn.Key}\s*ترابایت", RegexOptions.IgnoreCase))
                {
                    product.CapacityTb = pn.Value;
                    product.CapacityGb = (int)(pn.Value * 1024);
                    break;
                }
            }

            // Numeric TB
            if (!product.CapacityTb.HasValue)
            {
                var tbMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:TB|ترابایت)", RegexOptions.IgnoreCase);
                if (tbMatch.Success && double.TryParse(tbMatch.Groups[1].Value, out var tb))
                {
                    product.CapacityTb = tb;
                    product.CapacityGb = (int)(tb * 1024);
                }
            }

            // Numeric GB (for smaller drives)
            if (!product.CapacityGb.HasValue)
            {
                var gbMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:GB|گیگابایت)", RegexOptions.IgnoreCase);
                if (gbMatch.Success && int.TryParse(gbMatch.Groups[1].Value, out var gb))
                {
                    product.CapacityGb = gb;
                }
            }

            // USB Interface: "USB Type-A 3.2", "USB 3.0", "USB-C" - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"USB-C|Type-C|تایپ\s*سی", RegexOptions.IgnoreCase))
                product.UsbInterface = "USB-C";
            else
            {
                var usbMatch = Regex.Match(combinedTitle, @"USB\s*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
                if (usbMatch.Success)
                {
                    product.UsbInterface = $"USB {usbMatch.Groups[1].Value}";
                }
            }

            // FormFactor (2.5"/3.5")
            if (Regex.IsMatch(combinedTitle, @"2\.5|دو و نیم", RegexOptions.IgnoreCase))
                product.FormFactor = "2.5";
            else if (Regex.IsMatch(combinedTitle, @"3\.5|سه و نیم", RegexOptions.IgnoreCase))
                product.FormFactor = "3.5";

            // IsRugged
            product.IsRugged = Regex.IsMatch(combinedTitle, @"ضربه|Rugged|Shock|ضد\s*ضربه|Armor", RegexOptions.IgnoreCase);
        }

        private void ExtractConsoleAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // ConsoleModelFamily - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"PS5\s*Pro|پی\s*اس\s*5\s*پرو", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "PS5 Pro";
            else if (Regex.IsMatch(combinedTitle, @"PS5\s*Slim|پی\s*اس\s*5\s*اسلیم", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "PS5 Slim";
            else if (Regex.IsMatch(combinedTitle, @"PS5|PlayStation\s*5|پلی\s*استیشن\s*5", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "PS5";
            else if (Regex.IsMatch(combinedTitle, @"PS4\s*Pro", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "PS4 Pro";
            else if (Regex.IsMatch(combinedTitle, @"PS4\s*Slim", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "PS4 Slim";
            else if (Regex.IsMatch(combinedTitle, @"PS4|PlayStation\s*4", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "PS4";
            else if (Regex.IsMatch(combinedTitle, @"Xbox\s*Series\s*X", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "Xbox Series X";
            else if (Regex.IsMatch(combinedTitle, @"Xbox\s*Series\s*S", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "Xbox Series S";
            else if (Regex.IsMatch(combinedTitle, @"Switch\s*OLED", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "Switch OLED";
            else if (Regex.IsMatch(combinedTitle, @"Switch|نینتندو\s*سوییچ", RegexOptions.IgnoreCase))
                product.ConsoleModelFamily = "Switch";

            // Edition (Digital/Disc) - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"Digital|دیجیتال", RegexOptions.IgnoreCase))
                product.Edition = "Digital";
            else if (Regex.IsMatch(combinedTitle, @"Disc|دیسک|Standard", RegexOptions.IgnoreCase))
                product.Edition = "Disc";

            // ModelNumber (CFI-xxxx)
            var modelMatch = Regex.Match(combinedTitle, @"(CFI-\d{4}[A-Z]?|\d{4}[AB])", RegexOptions.IgnoreCase);
            if (modelMatch.Success)
            {
                product.ModelNumber = modelMatch.Groups[1].Value.ToUpperInvariant();
            }

            // Storage: "1 ترابایت", "512 گیگابایت" - Hard Reject
            var tbMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:TB|ترابایت)", RegexOptions.IgnoreCase);
            if (tbMatch.Success && int.TryParse(tbMatch.Groups[1].Value, out var tb))
            {
                product.StorageGb = tb * 1024;
            }
            else
            {
                var gbMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:GB|گیگابایت)", RegexOptions.IgnoreCase);
                if (gbMatch.Success && int.TryParse(gbMatch.Groups[1].Value, out var gb))
                {
                    product.StorageGb = gb;
                }
            }

            // Region: "اروپا", "Europe", "USA", "Asia" - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"اروپا|Europe|CUH-7\d{3}B", RegexOptions.IgnoreCase))
                product.Region = "Europe";
            else if (Regex.IsMatch(combinedTitle, @"آمریکا|USA|US|CUH-7\d{3}A", RegexOptions.IgnoreCase))
                product.Region = "USA";
            else if (Regex.IsMatch(combinedTitle, @"آسیا|Asia|Japan|CUH-7\d{3}C", RegexOptions.IgnoreCase))
                product.Region = "Asia";

            // BundleContents (Soft)
            if (Regex.IsMatch(combinedTitle, @"Bundle|باندل|Pack|پک", RegexOptions.IgnoreCase))
            {
                // Extract what's in the bundle
                var bundleMatch = Regex.Match(combinedTitle, @"(?:Bundle|باندل|Pack|پک)\s*(?:با|with)?\s*(.+?)(?:\s*-|$)", RegexOptions.IgnoreCase);
                if (bundleMatch.Success)
                {
                    product.BundleContents = bundleMatch.Groups[1].Value.Trim();
                }
            }
        }

        private void ExtractCameraAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // ImagingDeviceKind discriminator (required)
            if (Regex.IsMatch(combinedTitle, @"میکروسکوپ|Microscope", RegexOptions.IgnoreCase))
                product.ImagingDeviceKind = "Microscope";
            else if (Regex.IsMatch(combinedTitle, @"تلسکوپ|Telescope", RegexOptions.IgnoreCase))
                product.ImagingDeviceKind = "Telescope";
            else if (Regex.IsMatch(combinedTitle, @"دوربین\s*دوچشمی|Binocular", RegexOptions.IgnoreCase))
                product.ImagingDeviceKind = "Binocular";
            else if (Regex.IsMatch(combinedTitle, @"CCTV|مدار\s*بسته|Security|نظارتی", RegexOptions.IgnoreCase))
                product.ImagingDeviceKind = "CCTV";
            else if (Regex.IsMatch(combinedTitle, @"Action|اکشن|GoPro|ورزشی", RegexOptions.IgnoreCase))
                product.ImagingDeviceKind = "ActionCam";
            else if (Regex.IsMatch(combinedTitle, @"Mirrorless|بدون\s*آینه", RegexOptions.IgnoreCase))
                product.ImagingDeviceKind = "Mirrorless";
            else if (Regex.IsMatch(combinedTitle, @"DSLR|دی\s*اس\s*ال\s*آر", RegexOptions.IgnoreCase))
                product.ImagingDeviceKind = "DSLR";
            else if (Regex.IsMatch(combinedTitle, @"Compact|کامپکت|Point|Shoot", RegexOptions.IgnoreCase))
                product.ImagingDeviceKind = "Compact";
            else
                product.ImagingDeviceKind = "DSLR"; // Default for cameras

            // Resolution: "24 MP", "مگاپیکسل" (Soft)
            var resMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:مگاپیکسل|MP)", RegexOptions.IgnoreCase);
            if (resMatch.Success && int.TryParse(resMatch.Groups[1].Value, out var resolution))
            {
                product.ResolutionMp = resolution;
            }

            // Lens: "18-55mm", "50mm F1.8" (Soft)
            var lensMatch = Regex.Match(combinedTitle, @"(\d+-\d+\s*(?:mm|میلی\s*متر)|\d+\s*mm\s*F[\d.]+)", RegexOptions.IgnoreCase);
            if (lensMatch.Success)
            {
                product.LensSpec = lensMatch.Groups[1].Value.Trim();
            }

            // SensorType (Soft to Hard)
            if (Regex.IsMatch(combinedTitle, @"Full\s*Frame|فول\s*فریم", RegexOptions.IgnoreCase))
                product.SensorType = "Full Frame";
            else if (Regex.IsMatch(combinedTitle, @"APS-C|کراپ", RegexOptions.IgnoreCase))
                product.SensorType = "APS-C";
            else if (Regex.IsMatch(combinedTitle, @"Micro\s*Four\s*Third|MFT", RegexOptions.IgnoreCase))
                product.SensorType = "MFT";

            // MountType (Soft)
            if (Regex.IsMatch(combinedTitle, @"Canon\s*EF|کانن\s*EF", RegexOptions.IgnoreCase))
                product.MountType = "Canon EF";
            else if (Regex.IsMatch(combinedTitle, @"Canon\s*RF", RegexOptions.IgnoreCase))
                product.MountType = "Canon RF";
            else if (Regex.IsMatch(combinedTitle, @"Sony\s*E|سونی\s*E", RegexOptions.IgnoreCase))
                product.MountType = "Sony E";
            else if (Regex.IsMatch(combinedTitle, @"Nikon\s*Z|نیکون\s*Z", RegexOptions.IgnoreCase))
                product.MountType = "Nikon Z";
            else if (Regex.IsMatch(combinedTitle, @"Nikon\s*F|نیکون\s*F", RegexOptions.IgnoreCase))
                product.MountType = "Nikon F";

            // VideoResolution (Soft)
            if (Regex.IsMatch(combinedTitle, @"8K", RegexOptions.IgnoreCase))
                product.VideoResolution = "8K";
            else if (Regex.IsMatch(combinedTitle, @"4K|UHD", RegexOptions.IgnoreCase))
                product.VideoResolution = "4K";
            else if (Regex.IsMatch(combinedTitle, @"1080|FHD", RegexOptions.IgnoreCase))
                product.VideoResolution = "1080p";

            // OpticalZoom (Soft)
            var zoomMatch = Regex.Match(combinedTitle, @"(\d+)[xX]\s*(?:Zoom|زوم)?", RegexOptions.IgnoreCase);
            if (zoomMatch.Success)
            {
                product.OpticalZoom = $"{zoomMatch.Groups[1].Value}x";
            }

            // MagnificationRange for microscopes (Soft)
            if (product.ImagingDeviceKind == "Microscope")
            {
                var magMatch = Regex.Match(combinedTitle, @"(\d+)[xX][-–](\d+)[xX]|(\d+)[xX]", RegexOptions.IgnoreCase);
                if (magMatch.Success)
                {
                    product.MagnificationRange = magMatch.Value;
                }
            }
        }

        private void ExtractGoldCoinAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // AssetKind discriminator (required)
            if (Regex.IsMatch(combinedTitle, @"سکه|Coin", RegexOptions.IgnoreCase))
                product.AssetKind = "Coin";
            else if (Regex.IsMatch(combinedTitle, @"شمش|Bar|Bullion", RegexOptions.IgnoreCase))
                product.AssetKind = "Bar";
            else if (Regex.IsMatch(combinedTitle, @"آب\s*شده|مذاب|Melted|گرمی", RegexOptions.IgnoreCase))
                product.AssetKind = "MeltedGold";
            else
                product.AssetKind = "Coin"; // Default

            // CoinType (Quarter/Half/Full) - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"ربع|Quarter", RegexOptions.IgnoreCase))
                product.CoinType = "Quarter";
            else if (Regex.IsMatch(combinedTitle, @"نیم|Half", RegexOptions.IgnoreCase))
                product.CoinType = "Half";
            else if (Regex.IsMatch(combinedTitle, @"تمام|Full", RegexOptions.IgnoreCase))
                product.CoinType = "Full";
            else if (Regex.IsMatch(combinedTitle, @"گرمی|Gram", RegexOptions.IgnoreCase))
                product.CoinType = "Gram";

            // Design (Old/New) - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"طرح\s*قدیم|Old\s*Design", RegexOptions.IgnoreCase))
                product.Design = "Old";
            else if (Regex.IsMatch(combinedTitle, @"طرح\s*جدید|New\s*Design|امامی", RegexOptions.IgnoreCase))
                product.Design = "New";

            // MintYearType - Hard Reject
            var yearMatch = Regex.Match(combinedTitle, @"(قبل\s*از\s*\d{4}|پیش\s*فروش|\d{4})", RegexOptions.IgnoreCase);
            if (yearMatch.Success)
            {
                product.MintYearType = yearMatch.Groups[1].Value.Trim();
            }

            // Issuer - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"بهار\s*آزادی|Bahar\s*Azadi", RegexOptions.IgnoreCase))
                product.Issuer = "BaharAzadi";
            else if (Regex.IsMatch(combinedTitle, @"امامی|Emami", RegexOptions.IgnoreCase))
                product.Issuer = "Emami";
            else if (Regex.IsMatch(combinedTitle, @"پارسیان|Parsian", RegexOptions.IgnoreCase))
                product.Issuer = "Parsian";

            // Purity: "24 عیار", "22K" - Hard Reject if present
            var purityMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:عیار|K|Karat)", RegexOptions.IgnoreCase);
            if (purityMatch.Success && int.TryParse(purityMatch.Groups[1].Value, out var purity))
            {
                product.Purity = purity;
            }

            // Weight: "1 گرم", "0.5g" - Hard Reject if present
            var weightMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:گرم|gram|g)\b", RegexOptions.IgnoreCase);
            if (weightMatch.Success && double.TryParse(weightMatch.Groups[1].Value, out var weight))
            {
                product.WeightGram = weight;
            }

            // OfferType (Cash/Installment) - NOT for identity, metadata only
            if (Regex.IsMatch(combinedTitle, @"اقساط|Installment|قسطی", RegexOptions.IgnoreCase))
                product.OfferType = "Installment";
            else
                product.OfferType = "Cash";
        }

        private void ExtractCableAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // CableKind discriminator (required)
            if (Regex.IsMatch(combinedTitle, @"HDMI|DisplayPort|DP|VGA", RegexOptions.IgnoreCase))
                product.CableKind = "VideoCable";
            else if (Regex.IsMatch(combinedTitle, @"AUX|Audio|3\.5mm|صدا|اسپیکر", RegexOptions.IgnoreCase))
                product.CableKind = "AudioCable";
            else if (Regex.IsMatch(combinedTitle, @"Data|دیتا|انتقال", RegexOptions.IgnoreCase))
                product.CableKind = "DataCable";
            else
                product.CableKind = "ChargeCable";

            // ConnectorA (first connector mentioned) - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"USB-A|USB\s*Type-A", RegexOptions.IgnoreCase))
                product.ConnectorA = "USB-A";
            else if (Regex.IsMatch(combinedTitle, @"HDMI", RegexOptions.IgnoreCase))
                product.ConnectorA = "HDMI";
            else if (Regex.IsMatch(combinedTitle, @"DisplayPort|DP", RegexOptions.IgnoreCase))
                product.ConnectorA = "DisplayPort";

            // ConnectorB (second connector mentioned) - Hard Reject
            if (Regex.IsMatch(combinedTitle, @"USB-C|Type-C|تایپ\s*سی", RegexOptions.IgnoreCase))
                product.ConnectorB = "USB-C";
            else if (Regex.IsMatch(combinedTitle, @"Lightning|لایتنینگ", RegexOptions.IgnoreCase))
                product.ConnectorB = "Lightning";
            else if (Regex.IsMatch(combinedTitle, @"Micro\s*USB|میکرو", RegexOptions.IgnoreCase))
                product.ConnectorB = "MicroUSB";

            // LengthCm - Hard Reject
            var lengthMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:متر|m|meter)", RegexOptions.IgnoreCase);
            if (lengthMatch.Success && double.TryParse(lengthMatch.Groups[1].Value, out var meters))
            {
                product.LengthCm = (int)(meters * 100);
            }
            else
            {
                var cmMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:سانتی|cm|سانتی\s*متر)", RegexOptions.IgnoreCase);
                if (cmMatch.Success && int.TryParse(cmMatch.Groups[1].Value, out var cm))
                {
                    product.LengthCm = cm;
                }
            }

            // MaxPowerWatt (Soft)
            var powerMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:W|وات)", RegexOptions.IgnoreCase);
            if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            {
                product.MaxPowerWatt = power;
            }

            // MaxCurrentA (Soft)
            var ampMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:A|آمپر)", RegexOptions.IgnoreCase);
            if (ampMatch.Success && double.TryParse(ampMatch.Groups[1].Value, out var amps))
            {
                product.MaxCurrentA = amps;
            }

            // DataRate (Soft)
            if (Regex.IsMatch(combinedTitle, @"USB\s*3\.2|10Gbps", RegexOptions.IgnoreCase))
                product.DataRate = "USB 3.2";
            else if (Regex.IsMatch(combinedTitle, @"USB\s*3\.0|5Gbps", RegexOptions.IgnoreCase))
                product.DataRate = "USB 3.0";
            else if (Regex.IsMatch(combinedTitle, @"USB\s*2\.0|480Mbps", RegexOptions.IgnoreCase))
                product.DataRate = "USB 2.0";

            // VideoStandard for video cables - Hard Reject if video cable
            if (product.CableKind == "VideoCable")
            {
                if (Regex.IsMatch(combinedTitle, @"HDMI\s*2\.1", RegexOptions.IgnoreCase))
                    product.VideoStandard = "HDMI 2.1";
                else if (Regex.IsMatch(combinedTitle, @"HDMI\s*2\.0", RegexOptions.IgnoreCase))
                    product.VideoStandard = "HDMI 2.0";
                else if (Regex.IsMatch(combinedTitle, @"DP\s*1\.4|DisplayPort\s*1\.4", RegexOptions.IgnoreCase))
                    product.VideoStandard = "DP 1.4";
            }
        }

        private void ExtractAccessoryAttributes(DigikalaReferenceProduct product, string title, string titleFa, string category)
        {
            var combinedTitle = $"{title} {titleFa}";

            // AccessoryKind discriminator (required)
            if (category.Equals("glass", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(combinedTitle, @"گلس|Glass|محافظ\s*صفحه|Screen\s*Protector", RegexOptions.IgnoreCase))
            {
                product.AccessoryKind = "Glass";

                // GlassType - Hard Reject
                if (Regex.IsMatch(combinedTitle, @"Privacy|حریم|ضد\s*نگاه", RegexOptions.IgnoreCase))
                    product.GlassType = "Privacy";
                else if (Regex.IsMatch(combinedTitle, @"Matte|مات|ضد\s*انعکاس", RegexOptions.IgnoreCase))
                    product.GlassType = "Matte";
                else if (Regex.IsMatch(combinedTitle, @"Full\s*Cover|تمام\s*صفحه", RegexOptions.IgnoreCase))
                    product.GlassType = "FullCover";
                else
                    product.GlassType = "Tempered";
            }
            else if (Regex.IsMatch(combinedTitle, @"Lens|لنز", RegexOptions.IgnoreCase))
            {
                product.AccessoryKind = "LensProtector";
            }
            else if (Regex.IsMatch(combinedTitle, @"Skin|اسکین|برچسب", RegexOptions.IgnoreCase))
            {
                product.AccessoryKind = "Skin";
            }
            else
            {
                product.AccessoryKind = "Case";

                // CaseType - Hard Reject for cases
                if (Regex.IsMatch(combinedTitle, @"Silicone|سیلیکون", RegexOptions.IgnoreCase))
                    product.CaseType = "Silicone";
                else if (Regex.IsMatch(combinedTitle, @"TPU|ژله\s*ای", RegexOptions.IgnoreCase))
                    product.CaseType = "TPU";
                else if (Regex.IsMatch(combinedTitle, @"Wallet|کیفی|فلیپ", RegexOptions.IgnoreCase))
                    product.CaseType = "Wallet";
                else if (Regex.IsMatch(combinedTitle, @"Hard|سخت|پلاستیک", RegexOptions.IgnoreCase))
                    product.CaseType = "Hard";
            }

            // CompatibleDeviceModel - Hard Reject
            // Try to extract device model from title
            var devicePatterns = new[]
            {
                @"iPhone\s*\d+\s*(?:Pro\s*Max|Pro|Plus|Mini)?",
                @"Galaxy\s*[AS]\d+\s*(?:Ultra|Plus|\+|FE)?",
                @"Redmi\s*(?:Note\s*)?\d+\s*(?:Pro|Plus)?",
                @"Poco\s*[A-Z]?\d+\s*(?:Pro)?",
                @"iPad\s*(?:Pro|Air|Mini)?\s*\d*",
            };

            foreach (var pattern in devicePatterns)
            {
                var deviceMatch = Regex.Match(combinedTitle, pattern, RegexOptions.IgnoreCase);
                if (deviceMatch.Success)
                {
                    product.CompatibleDeviceModel = deviceMatch.Value.Trim();
                    break;
                }
            }

            // Coverage (Full/Partial) - Soft
            if (Regex.IsMatch(combinedTitle, @"Full|تمام|کامل", RegexOptions.IgnoreCase))
                product.Coverage = "Full";
            else if (Regex.IsMatch(combinedTitle, @"Partial|نیمه", RegexOptions.IgnoreCase))
                product.Coverage = "Partial";

            // HasMagSafe - Soft
            product.HasMagSafe = Regex.IsMatch(combinedTitle, @"MagSafe|مگ\s*سیف", RegexOptions.IgnoreCase);

            // Material - Soft
            if (Regex.IsMatch(combinedTitle, @"چرم|Leather", RegexOptions.IgnoreCase))
                product.Material = "Leather";
            else if (Regex.IsMatch(combinedTitle, @"فلز|Metal|آلومینیوم|Aluminum", RegexOptions.IgnoreCase))
                product.Material = "Metal";
            else if (Regex.IsMatch(combinedTitle, @"پارچه|Fabric|Cloth", RegexOptions.IgnoreCase))
                product.Material = "Fabric";

            // PackCount (for multi-pack)
            var packMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:عدد|Pack|عددی|تایی)", RegexOptions.IgnoreCase);
            if (packMatch.Success && int.TryParse(packMatch.Groups[1].Value, out var count))
            {
                product.PackCount = count;
            }
        }

        private string? ExtractBrandEnFromTitle(string? titleEn, string brandFa)
        {
            if (string.IsNullOrEmpty(titleEn)) return null;

            // Common brands to look for at the start of title
            var brands = new[]
            {
                "Samsung", "Apple", "Xiaomi", "Huawei", "Honor", "Nokia", "Sony", "LG",
                "Motorola", "Realme", "Oppo", "OnePlus", "Google", "Asus", "Lenovo",
                "Redmi", "Poco", "Vivo", "ZTE", "Blackview", "Tecno", "Infinix",
                "Nothing", "HP", "Dell", "Acer", "MSI", "Anker", "Baseus", "JBL",
                "Amazfit", "Garmin", "Fitbit", "Cypher", "GLX", "Dox", "G-Plus"
            };

            foreach (var brand in brands)
            {
                if (titleEn.StartsWith(brand, StringComparison.OrdinalIgnoreCase) ||
                    Regex.IsMatch(titleEn, $@"\b{Regex.Escape(brand)}\b", RegexOptions.IgnoreCase))
                {
                    return brand;
                }
            }

            return null;
        }

        private string NormalizeBrandCode(string brand)
        {
            if (string.IsNullOrEmpty(brand)) return string.Empty;

            // Persian to English brand mapping
            var persianBrands = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Major phone brands
                ["سامسونگ"] = "samsung",
                ["اپل"] = "apple",
                ["شیائومی"] = "xiaomi",
                ["هواوی"] = "huawei",
                ["آنر"] = "honor",
                ["نوکیا"] = "nokia",
                ["سونی"] = "sony",
                ["ال جی"] = "lg",
                ["موتورولا"] = "motorola",
                ["ریلمی"] = "realme",
                ["اوپو"] = "oppo",
                ["وان پلاس"] = "oneplus",
                ["گوگل"] = "google",
                ["ایسوس"] = "asus",
                ["لنوو"] = "lenovo",
                ["بلک ویو"] = "blackview",
                ["تکنو"] = "tecno",
                ["اینفینیکس"] = "infinix",
                ["ویوو"] = "vivo",
                ["جی پلاس"] = "gplus",
                ["سایفر"] = "cypher",
                // Accessory brands
                ["انکر"] = "anker",
                ["جی بی ال"] = "jbl",
                ["ریمکس"] = "remax",
                ["بیسوس"] = "baseus",
                ["یوسمز"] = "usams",
                ["اوریکو"] = "orico",
                ["گرین"] = "green",
                ["مک دودو"] = "mcdodo",
                ["هوکو"] = "hoco",
                ["راک"] = "rock",
                ["نیلکین"] = "nillkin",
                ["اسپیگن"] = "spigen",
                ["یو گرین"] = "ugreen",
                // Storage/PC brands
                ["ای دیتا"] = "adata",
                ["وسترن دیجیتال"] = "wd",
                ["سیگیت"] = "seagate",
                ["سن دیسک"] = "sandisk",
                ["ترنسند"] = "transcend",
                ["کینگستون"] = "kingston",
                ["سامسونگ"] = "samsung",
                // Watch/Wearable brands
                ["شیائومی"] = "xiaomi",
                ["هایلو"] = "haylou",
                ["ام آی"] = "mi",
                ["امیزفیت"] = "amazfit",
                ["گارمین"] = "garmin",
                ["فیتبیت"] = "fitbit",
                // Generic/Local brands
                ["متفرقه"] = "generic",
                ["هانوفر"] = "hanoofer",
                ["داکس"] = "dox",
                ["جی ال ایکس"] = "glx",
                // Gold/Coin brands
                ["طلای ترنم"] = "taranomgold",
                ["زر پایتخت"] = "zarpayetakht",
                ["پارسیان"] = "parsian",
            };

            if (persianBrands.TryGetValue(brand, out var code))
                return code;

            // Try partial match for compound Persian names
            foreach (var (persian, english) in persianBrands)
            {
                if (brand.Contains(persian))
                    return english;
            }

            return brand.ToLowerInvariant()
                .Replace(" ", "")
                .Replace("-", "")
                .Replace("‌", ""); // Remove Persian zero-width non-joiner
        }

        private string ExtractModel(string? titleEn, string? titleFa, string? brandEn, string? brandFa, string category)
        {
            var title = titleEn ?? titleFa ?? string.Empty;
            var brand = brandEn ?? brandFa ?? string.Empty;

            if (string.IsNullOrEmpty(title)) return string.Empty;

            // Remove brand from start of title
            if (!string.IsNullOrEmpty(brand))
            {
                title = Regex.Replace(title, $@"^{Regex.Escape(brand)}\s*", "", RegexOptions.IgnoreCase);
            }

            // Category-specific model extraction
            switch (category.ToLowerInvariant())
            {
                case "mobile":
                    return ExtractMobileModel(title);
                case "laptop":
                    return ExtractLaptopModel(title);
                case "smartwatch":
                    return ExtractWatchModel(title);
                default:
                    return ExtractGenericModel(title);
            }
        }

        private string ExtractMobileModel(string title)
        {
            // Patterns for common mobile models
            var patterns = new[]
            {
                // Galaxy patterns
                @"(Galaxy\s*(?:S|A|M|Z\s*(?:Fold|Flip)|Note|Tab)\s*\d+[A-Z]*(?:\s*(?:FE|Ultra|Plus|\+|Lite|Pro|5G))*)",
                // iPhone patterns
                @"(iPhone\s*(?:\d+|SE|XR|XS|X)(?:\s*(?:Pro\s*Max|Pro|Plus|Mini))?)",
                // Xiaomi/Redmi/Poco patterns
                @"((?:Redmi\s*(?:Note\s*)?\d+[A-Z]*|Poco\s*[A-Z]\d+[A-Z]*|Mi\s*\d+[A-Z]*)(?:\s*(?:Pro|Plus|Ultra|Lite|5G))*)",
                // Generic model: alphanumeric sequence after removing specs
                @"^([A-Z][A-Za-z0-9\-\s]+?)(?:\s+(?:Dual|Storage|Memory|RAM|\d+\s*GB))",
            };

            foreach (var pattern in patterns)
            {
                var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    return CleanModel(match.Groups[1].Value);
                }
            }

            // Fallback: take first part before common suffixes
            var fallbackMatch = Regex.Match(title, @"^(.+?)\s+(?:Dual\s*SIM|Storage|Memory|\d+\s*GB)", RegexOptions.IgnoreCase);
            if (fallbackMatch.Success)
            {
                return CleanModel(fallbackMatch.Groups[1].Value);
            }

            return CleanModel(title.Split(new[] { " Storage", " Memory", " Dual", " RAM" }, StringSplitOptions.None)[0]);
        }

        private string ExtractLaptopModel(string title)
        {
            // Common laptop model patterns
            var patterns = new[]
            {
                @"((?:Vivobook|ZenBook|ROG|TUF|IdeaPad|ThinkPad|Pavilion|Envy|Inspiron|XPS|MacBook)\s*[A-Za-z0-9\-\s]+?)(?:\s+(?:i[357]|Ryzen|Core|Intel|AMD|\d+GB))",
                @"^(.+?)\s+(?:i[357]|Ryzen|Core|Intel|AMD|\d+GB)",
            };

            foreach (var pattern in patterns)
            {
                var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    return CleanModel(match.Groups[1].Value);
                }
            }

            return CleanModel(title.Split(new[] { " Intel", " AMD", " Core" }, StringSplitOptions.None)[0]);
        }

        private string ExtractWatchModel(string title)
        {
            var patterns = new[]
            {
                @"((?:Watch|واچ)\s*(?:Series\s*\d+|SE\s*\d*|Ultra\s*\d*|GT\s*\d*|GTS?\s*\d*))",
                @"(GTR\s*\d*|GTS\s*\d*|Bip\s*[A-Z]*|T-Rex\s*\d*)",
            };

            foreach (var pattern in patterns)
            {
                var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    return CleanModel(match.Groups[1].Value);
                }
            }

            return CleanModel(title.Split(new[] { " mm", " میلی" }, StringSplitOptions.None)[0]);
        }

        private string ExtractGenericModel(string title)
        {
            // Take the first meaningful part before common suffixes
            var match = Regex.Match(title, @"^([A-Za-z0-9][A-Za-z0-9\-\s]+?)(?:\s+(?:Pack|Pack\s*of|\d+\s*(?:mAh|W|mm|GB|TB)))", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return CleanModel(match.Groups[1].Value);
            }

            // Take first 3-4 words
            var words = title.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return CleanModel(string.Join(" ", words.Take(4)));
        }

        private string CleanModel(string model)
        {
            // Remove leading/trailing spaces and normalize
            model = Regex.Replace(model.Trim(), @"\s+", " ");
            // Remove trailing common words
            model = Regex.Replace(model, @"\s*(Mobile|Phone|Smartphone|Tablet|Laptop)$", "", RegexOptions.IgnoreCase);
            return model.Trim();
        }

        private string? ExtractVariant(string title)
        {
            var match = Regex.Match(title, @"\b(Pro\s*Max|Ultra|Pro|Plus|Lite|FE|SE|Mini|Max)\b", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value : null;
        }

        private (int? storage, int? ram) ExtractSpecs(string title)
        {
            int? storage = null;
            int? ram = null;

            // Priority 1: Explicit "Storage X GB" or "ظرفیت X گیگ" patterns
            var explicitStorageMatch = Regex.Match(title, @"(?:Storage|ظرفیت)\s*(\d+)\s*(?:GB|گیگابایت|گیگ)", RegexOptions.IgnoreCase);
            if (explicitStorageMatch.Success && int.TryParse(explicitStorageMatch.Groups[1].Value, out var explicitStorage))
            {
                if (explicitStorage is >= 8 and <= 2048)
                    storage = explicitStorage;
            }

            // Priority 2: Explicit "RAM X GB" or "رم X گیگ" patterns
            var explicitRamMatch = Regex.Match(title, @"(?:RAM|رم)\s*(\d+)\s*(?:GB|گیگابایت|گیگ)|(\d+)\s*(?:GB|گیگابایت|گیگ)\s*(?:RAM|رم)", RegexOptions.IgnoreCase);
            if (explicitRamMatch.Success)
            {
                var value = explicitRamMatch.Groups[1].Success ? explicitRamMatch.Groups[1].Value : explicitRamMatch.Groups[2].Value;
                if (int.TryParse(value, out var r) && r is >= 1 and <= 64)
                    ram = r;
            }

            // Priority 3: Pattern like "64GB and RAM 4GB" or "128/8" or "Storage 256GB and RAM 8GB"
            var combinedMatch = Regex.Match(title, @"(\d+)\s*(?:GB|گیگابایت|گیگ)(?:\s+(?:و|and)\s+|\s*/\s*)(?:RAM|رم)\s*(\d+)", RegexOptions.IgnoreCase);
            if (combinedMatch.Success)
            {
                if (int.TryParse(combinedMatch.Groups[1].Value, out var s) && s is >= 8 and <= 2048)
                    storage ??= s;
                if (int.TryParse(combinedMatch.Groups[2].Value, out var r) && r is >= 1 and <= 64)
                    ram ??= r;
            }

            // Priority 4: Common mobile pattern "Storage 64 گیگابایت و رم 4 گیگابایت"
            var persianPattern = Regex.Match(title, @"ظرفیت\s*(\d+)\s*(?:گیگابایت|گیگ).*?رم\s*(\d+)\s*(?:گیگابایت|گیگ)", RegexOptions.IgnoreCase);
            if (persianPattern.Success)
            {
                if (int.TryParse(persianPattern.Groups[1].Value, out var s) && s is >= 8 and <= 2048)
                    storage ??= s;
                if (int.TryParse(persianPattern.Groups[2].Value, out var r) && r is >= 1 and <= 64)
                    ram ??= r;
            }

            // Priority 5: Fallback - find all GB values and use heuristics
            if (storage == null || ram == null)
            {
                var allGbMatches = Regex.Matches(title, @"(\d+)\s*(?:GB|گیگابایت|گیگ)", RegexOptions.IgnoreCase);
                var gbValues = allGbMatches.Select(m => int.TryParse(m.Groups[1].Value, out var v) ? v : 0)
                    .Where(v => v > 0)
                    .Distinct()
                    .OrderByDescending(v => v)
                    .ToList();

                foreach (var val in gbValues)
                {
                    // Storage is typically 32, 64, 128, 256, 512, 1024
                    if (storage == null && val is >= 32 and <= 2048 && (val == 32 || val == 64 || val == 128 || val == 256 || val == 512 || val == 1024))
                        storage = val;
                    // RAM is typically 2, 3, 4, 6, 8, 12, 16
                    else if (ram == null && val is >= 2 and <= 64 && (val <= 16 || val == 32 || val == 64))
                        ram ??= val;
                }
            }

            return (storage, ram);
        }

        private string? GetCategorySlug(string category)
        {
            if (CategorySlugs.TryGetValue(category, out var slug))
                return slug;

            // Try direct match
            if (CategorySlugs.Values.Contains(category, StringComparer.OrdinalIgnoreCase))
                return category.ToLowerInvariant();

            return null;
        }

        public async Task SaveIndexAsync(DigikalaReferenceIndex index, string outputPath)
        {
            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            var json = JsonSerializer.Serialize(index, options);
            await File.WriteAllTextAsync(outputPath, json);

            _logger.LogInformation("Index saved to: {Path}", outputPath);
        }

        public async Task<DigikalaReferenceIndex?> LoadIndexAsync(string inputPath)
        {
            if (!File.Exists(inputPath))
            {
                _logger.LogWarning("Index file not found: {Path}", inputPath);
                return null;
            }

            var json = await File.ReadAllTextAsync(inputPath);
            var index = JsonSerializer.Deserialize<DigikalaReferenceIndex>(json);

            if (index != null)
            {
                index.BuildIndexes();
                _logger.LogInformation("Index loaded from {Path}: {Count} products", inputPath, index.Products.Count);
            }

            return index;
        }

        /// <summary>
        /// Gets supported category names.
        /// </summary>
        public static IReadOnlyCollection<string> GetSupportedCategories() => CategorySlugs.Keys;
    }
}
