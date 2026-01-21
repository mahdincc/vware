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
            }
            // Fallback: Extract brand from data_layer
            else if (!string.IsNullOrEmpty(product.DataLayer?.Brand))
            {
                refProduct.BrandFa = product.DataLayer.Brand;
                // Try to extract English brand from title
                refProduct.BrandEn = ExtractBrandEnFromTitle(product.TitleEn, product.DataLayer.Brand) ?? string.Empty;
                refProduct.BrandCode = NormalizeBrandCode(refProduct.BrandEn ?? refProduct.BrandFa);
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
                default:
                    // Generic extraction for unknown categories
                    var (storage, ram) = ExtractSpecs(title);
                    product.StorageGb = storage;
                    product.RamGb = ram;
                    break;
            }
        }

        private void ExtractMobileAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var (storage, ram) = ExtractSpecs(title.Length > 0 ? title : titleFa);
            product.StorageGb = storage;
            product.RamGb = ram;
        }

        private void ExtractTabletAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";
            var (storage, ram) = ExtractSpecs(combinedTitle);
            product.StorageGb = storage;
            product.RamGb = ram;

            // Screen size: "10.1 اینچ", "11 inch"
            var screenMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
            if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screenSize))
            {
                product.ScreenSizeInch = screenSize;
            }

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

            // RAM: "16GB RAM", "24GB DDR5"
            var ramMatch = Regex.Match(combinedTitle, @"(\d+)\s*GB\s*(?:DDR\d*|LPDDR\d*|RAM)", RegexOptions.IgnoreCase);
            if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram))
            {
                product.RamGb = ram;
            }

            // RAM Type: "DDR5 4800MHz", "LPDDR5 3200MHz"
            var ramTypeMatch = Regex.Match(combinedTitle, @"(DDR\d+|LPDDR\d+)(?:\s*(\d+MHz))?", RegexOptions.IgnoreCase);
            if (ramTypeMatch.Success)
            {
                product.RamType = ramTypeMatch.Groups[0].Value.Trim();
            }

            // Storage: "256GB SSD", "1TB SSD", "512GB"
            var storageMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:GB|TB)\s*(?:SSD|eMMC|NVMe)?", RegexOptions.IgnoreCase);
            if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
            {
                // Check if TB
                if (Regex.IsMatch(combinedTitle, $@"{storage}\s*TB", RegexOptions.IgnoreCase))
                {
                    storage *= 1024;
                }
                product.StorageGb = storage;
            }

            // CPU: "i7 13650HX", "Core Ultra 9 275HX", "M4", "Ryzen 7"
            var cpuMatch = Regex.Match(combinedTitle, @"(i[357][-\s]?\d+[A-Z]*|Core\s*(?:Ultra\s*)?\d+\s*\d*[A-Z]*|M\d+|Ryzen\s*\d+\s*\d*[A-Z]*|Celeron\s*[A-Z]*\d*|Athlon\s*\d+[A-Z]*)", RegexOptions.IgnoreCase);
            if (cpuMatch.Success)
            {
                product.Cpu = cpuMatch.Groups[1].Value.Trim();
            }

            // GPU: "RTX 5090 24GB", "RTX5050 8GB"
            var gpuMatch = Regex.Match(combinedTitle, @"(RTX\s*\d+(?:\s*\d+GB)?|GTX\s*\d+|Radeon\s*[A-Z]*\s*\d+)", RegexOptions.IgnoreCase);
            if (gpuMatch.Success)
            {
                product.Gpu = gpuMatch.Groups[1].Value.Trim();
            }

            // Resolution: "FHD", "QHD", "4K"
            var resMatch = Regex.Match(combinedTitle, @"\b(FHD|QHD|4K|UHD|HD)\b", RegexOptions.IgnoreCase);
            if (resMatch.Success)
            {
                product.Resolution = resMatch.Groups[1].Value.ToUpperInvariant();
            }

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

            // Power in Watts: "120W", "50 وات"
            var powerMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:W|وات|Watt)", RegexOptions.IgnoreCase);
            if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            {
                product.PowerWatt = power;
            }

            // Speaker type from title
            if (Regex.IsMatch(combinedTitle, @"قابل حمل|Portable", RegexOptions.IgnoreCase))
                product.SpeakerType = "Portable";
            else if (Regex.IsMatch(combinedTitle, @"دسکتاپ|Desktop", RegexOptions.IgnoreCase))
                product.SpeakerType = "Desktop";
            else if (Regex.IsMatch(combinedTitle, @"گیمینگ|Gaming", RegexOptions.IgnoreCase))
                product.SpeakerType = "Gaming";
            else if (Regex.IsMatch(combinedTitle, @"ساندبار|Soundbar", RegexOptions.IgnoreCase))
                product.SpeakerType = "Soundbar";
            else if (Regex.IsMatch(combinedTitle, @"بلوتوثی|Bluetooth", RegexOptions.IgnoreCase))
                product.SpeakerType = "Bluetooth";
        }

        private void ExtractAudioAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Audio type
            if (Regex.IsMatch(combinedTitle, @"TWS|True Wireless", RegexOptions.IgnoreCase))
                product.AudioType = "TWS";
            else if (Regex.IsMatch(combinedTitle, @"گیمینگ|Gaming", RegexOptions.IgnoreCase))
                product.AudioType = "Gaming";
            else if (Regex.IsMatch(combinedTitle, @"بی\s*سیم|بلوتوثی|Bluetooth|Wireless", RegexOptions.IgnoreCase))
                product.AudioType = "Bluetooth";
            else if (Regex.IsMatch(combinedTitle, @"با سیم|Wired", RegexOptions.IgnoreCase))
                product.AudioType = "Wired";
        }

        private void ExtractPowerBankAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Power in Watts: "22.5 وات", "33W"
            var powerMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:W|وات|Watt)", RegexOptions.IgnoreCase);
            if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value.Split('.')[0], out var power))
            {
                product.PowerWatt = power;
            }

            // Capacity in mAh: "20000 میلی آمپر ساعت", "10000mAh"
            var capacityMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:میلی\s*آمپر|mAh|میلی_آمپر)", RegexOptions.IgnoreCase);
            if (capacityMatch.Success && int.TryParse(capacityMatch.Groups[1].Value, out var capacity))
            {
                product.CapacityMah = capacity;
            }
        }

        private void ExtractChargerAttributes(DigikalaReferenceProduct product, string title, string titleFa, string category)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Charger type
            if (category.Equals("carcharger", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(combinedTitle, @"فندکی|Car", RegexOptions.IgnoreCase))
                product.ChargerType = "Car";
            else if (Regex.IsMatch(combinedTitle, @"دیواری|Wall", RegexOptions.IgnoreCase))
                product.ChargerType = "Wall";

            // Power in Watts: "45 وات", "25W"
            var powerMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:W|وات|Watt)", RegexOptions.IgnoreCase);
            if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            {
                product.PowerWatt = power;
            }

            // Port count: "2 پورت", "3 Port"
            var portMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:پورت|Port)", RegexOptions.IgnoreCase);
            if (portMatch.Success && int.TryParse(portMatch.Groups[1].Value, out var ports))
            {
                product.PortCount = ports;
            }
        }

        private void ExtractKeyboardAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Switch type
            if (Regex.IsMatch(combinedTitle, @"مکانیکال|Mechanical", RegexOptions.IgnoreCase))
                product.SwitchType = "Mechanical";
            else if (Regex.IsMatch(combinedTitle, @"ممبران|Membrane", RegexOptions.IgnoreCase))
                product.SwitchType = "Membrane";

            // Keyboard size
            if (Regex.IsMatch(combinedTitle, @"Full\s*Size", RegexOptions.IgnoreCase))
                product.KeyboardSize = "Full Size";
            else if (Regex.IsMatch(combinedTitle, @"Tenkeyless|TKL", RegexOptions.IgnoreCase))
                product.KeyboardSize = "TKL";
            else if (Regex.IsMatch(combinedTitle, @"60%|65%", RegexOptions.IgnoreCase))
                product.KeyboardSize = "Compact";

            // Lighting
            if (Regex.IsMatch(combinedTitle, @"RGB", RegexOptions.IgnoreCase))
                product.Lighting = "RGB";
            else if (Regex.IsMatch(combinedTitle, @"تک رنگ|Single", RegexOptions.IgnoreCase))
                product.Lighting = "Single Color";
        }

        private void ExtractSmartwatchAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Size in mm: "42 میلی متر", "46mm"
            var sizeMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:میلی\s*متر|میلی_متر|mm)", RegexOptions.IgnoreCase);
            if (sizeMatch.Success && int.TryParse(sizeMatch.Groups[1].Value, out var size))
            {
                product.SizeMm = size;
            }

            // Band type
            if (Regex.IsMatch(combinedTitle, @"سیلیکون|Silicone", RegexOptions.IgnoreCase))
                product.BandType = "Silicone";
            else if (Regex.IsMatch(combinedTitle, @"چرم|Leather", RegexOptions.IgnoreCase))
                product.BandType = "Leather";
            else if (Regex.IsMatch(combinedTitle, @"تیتانیوم|Titanium|فلز|Metal|استیل|Steel", RegexOptions.IgnoreCase))
                product.BandType = "Metal";
        }

        private void ExtractExternalHddAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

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
                }
            }

            // USB Interface: "USB Type-A 3.2", "USB 3.0"
            var usbMatch = Regex.Match(combinedTitle, @"(USB\s*(?:Type-[AC]\s*)?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
            if (usbMatch.Success)
            {
                product.UsbInterface = usbMatch.Groups[1].Value.Trim();
            }
        }

        private void ExtractConsoleAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Storage: "1 ترابایت", "512 گیگابایت"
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

            // Region: "اروپا", "Europe", "USA", "Asia"
            if (Regex.IsMatch(combinedTitle, @"اروپا|Europe", RegexOptions.IgnoreCase))
                product.Region = "Europe";
            else if (Regex.IsMatch(combinedTitle, @"آمریکا|USA|US", RegexOptions.IgnoreCase))
                product.Region = "USA";
            else if (Regex.IsMatch(combinedTitle, @"آسیا|Asia|Japan", RegexOptions.IgnoreCase))
                product.Region = "Asia";
        }

        private void ExtractCameraAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Resolution: "24 MP", "مگاپیکسل"
            var resMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:مگاپیکسل|MP)", RegexOptions.IgnoreCase);
            if (resMatch.Success && int.TryParse(resMatch.Groups[1].Value, out var resolution))
            {
                product.ResolutionMp = resolution;
            }

            // Lens: "18-55mm", "50mm F1.8"
            var lensMatch = Regex.Match(combinedTitle, @"(\d+-\d+\s*(?:mm|میلی\s*متر)|\d+\s*mm\s*F[\d.]+)", RegexOptions.IgnoreCase);
            if (lensMatch.Success)
            {
                product.LensSpec = lensMatch.Groups[1].Value.Trim();
            }
        }

        private void ExtractGoldCoinAttributes(DigikalaReferenceProduct product, string title, string titleFa)
        {
            var combinedTitle = $"{title} {titleFa}";

            // Purity: "24 عیار", "22K"
            var purityMatch = Regex.Match(combinedTitle, @"(\d+)\s*(?:عیار|K|Karat)", RegexOptions.IgnoreCase);
            if (purityMatch.Success && int.TryParse(purityMatch.Groups[1].Value, out var purity))
            {
                product.Purity = purity;
            }

            // Weight: "1 گرم", "0.5g"
            var weightMatch = Regex.Match(combinedTitle, @"(\d+(?:\.\d+)?)\s*(?:گرم|gram|g)", RegexOptions.IgnoreCase);
            if (weightMatch.Success && double.TryParse(weightMatch.Groups[1].Value, out var weight))
            {
                product.WeightGram = weight;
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
                ["انکر"] = "anker",
                ["جی بی ال"] = "jbl",
            };

            if (persianBrands.TryGetValue(brand, out var code))
                return code;

            return brand.ToLowerInvariant()
                .Replace(" ", "")
                .Replace("-", "");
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

            // Storage patterns
            var storageMatch = Regex.Match(title, @"(?:Storage|ظرفیت)\s*(\d+)\s*(?:GB|گیگ)|(\d+)\s*GB(?!\s*RAM)", RegexOptions.IgnoreCase);
            if (storageMatch.Success)
            {
                var value = storageMatch.Groups[1].Success ? storageMatch.Groups[1].Value : storageMatch.Groups[2].Value;
                if (int.TryParse(value, out var s) && s is >= 16 and <= 2048)
                {
                    storage = s;
                }
            }

            // RAM patterns
            var ramMatch = Regex.Match(title, @"(?:RAM|رم)\s*(\d+)\s*(?:GB|گیگ)|(\d+)\s*GB\s*RAM", RegexOptions.IgnoreCase);
            if (ramMatch.Success)
            {
                var value = ramMatch.Groups[1].Success ? ramMatch.Groups[1].Value : ramMatch.Groups[2].Value;
                if (int.TryParse(value, out var r) && r is >= 1 and <= 64)
                {
                    ram = r;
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
