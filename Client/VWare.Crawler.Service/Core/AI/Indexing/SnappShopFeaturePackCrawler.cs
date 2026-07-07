using System.Text.Json;
using System.Text.RegularExpressions;
using Domains.ViewModels;
using VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Core.AI.Indexing;

/// <summary>
/// SnappShop product representation with extracted features for Digikala matching.
/// </summary>
public class SnappShopProduct
{
    /// <summary>SnappShop product ID.</summary>
    public string ProductId { get; set; } = string.Empty;

    /// <summary>Row number in Robot sheet (if applicable).</summary>
    public int? RowNumber { get; set; }

    /// <summary>SnappShop public link.</summary>
    public string Link { get; set; } = string.Empty;

    /// <summary>SnappShop edit link.</summary>
    public string? EditLink { get; set; }

    /// <summary>Product title (Persian).</summary>
    public string TitleFa { get; set; } = string.Empty;

    /// <summary>Product title (English).</summary>
    public string? TitleEn { get; set; }

    /// <summary>Brand name.</summary>
    public string? Brand { get; set; }

    /// <summary>Normalized brand code.</summary>
    public string BrandCode { get; set; } = string.Empty;

    /// <summary>Category from SnappShop.</summary>
    public string? Category { get; set; }

    /// <summary>Normalized category code.</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Color/variant.</summary>
    public string? Color { get; set; }

    /// <summary>Guarantee/warranty info.</summary>
    public string? Guarantee { get; set; }

    /// <summary>Part number/SKU.</summary>
    public string? PartNumber { get; set; }

    /// <summary>Extracted model name.</summary>
    public string? Model { get; set; }

    /// <summary>Price in Tomans.</summary>
    public long? Price { get; set; }

    /// <summary>Feature pack with extracted attributes.</summary>
    public BaseFeaturePack? FeaturePack { get; set; }

    /// <summary>Extraction confidence (0-100).</summary>
    public int ExtractionConfidence { get; set; }

    /// <summary>Extraction warnings.</summary>
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Result of matching a SnappShop product to Digikala reference products.
/// </summary>
public class SnappShopMatchResult
{
    public SnappShopProduct SnappShopProduct { get; set; } = null!;

    /// <summary>Best match from Digikala.</summary>
    public MatchResult? BestMatch { get; set; }

    /// <summary>Top N matches from Digikala.</summary>
    public List<MatchResult> TopMatches { get; set; } = new();

    /// <summary>Digikala product URL if matched.</summary>
    public string? DigikalaUrl => BestMatch?.MatchedProduct?.Url;

    /// <summary>Digikala DKP (product code) if matched.</summary>
    public string? DigikalaDkp { get; set; }

    /// <summary>Match confidence level.</summary>
    public MatchConfidence Confidence => BestMatch?.Confidence ?? MatchConfidence.None;

    /// <summary>Match score (0-100).</summary>
    public int Score => BestMatch?.Score ?? 0;

    /// <summary>Is this a confident match ready for automation?</summary>
    public bool IsConfidentMatch => BestMatch?.IsConfidentMatch == true;

    /// <summary>Is this a probable match for manual review?</summary>
    public bool IsProbableMatch => BestMatch?.IsProbableMatch == true;

    /// <summary>Summary of the match for display.</summary>
    public string Summary => BestMatch?.Explanation ?? "No match found";
}

/// <summary>
/// Batch result for processing multiple SnappShop products.
/// </summary>
public class SnappShopBatchResult
{
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
    public int TotalProducts { get; set; }
    public int ConfidentMatches { get; set; }
    public int ProbableMatches { get; set; }
    public int NoMatches { get; set; }
    public int Errors { get; set; }
    public List<SnappShopMatchResult> Results { get; set; } = new();

    public double ConfidentMatchRate => TotalProducts > 0 ? (double)ConfidentMatches / TotalProducts * 100 : 0;
    public double ProbableMatchRate => TotalProducts > 0 ? (double)ProbableMatches / TotalProducts * 100 : 0;
}

/// <summary>
/// Powerful SnappShop Feature Pack Crawler for matching SnappShop products to Digikala references.
/// Uses two-layer matching (BaseMatch + VariantMatch) with category-specific feature packs.
/// </summary>
public class SnappShopFeaturePackCrawler
{
    private readonly ProductMatcher _matcher;
    private readonly SupplierProductIndexer _supplierIndexer;
    private readonly Dictionary<string, string> _categoryMappings;

    public SnappShopFeaturePackCrawler(ProductMatcher matcher)
    {
        _matcher = matcher ?? throw new ArgumentNullException(nameof(matcher));
        _supplierIndexer = new SupplierProductIndexer(matcher);
        _categoryMappings = BuildCategoryMappings();
    }

    #region Extraction Methods

    /// <summary>
    /// Extracts features from a RobotDataModelRow (Google Sheet row).
    /// </summary>
    public SnappShopProduct ExtractFromRobotRow(RobotDataModelRow row)
    {
        var product = new SnappShopProduct
        {
            ProductId = row.SnappShopId ?? string.Empty,
            RowNumber = row.RowNumber,
            Link = row.SnappShopLink ?? string.Empty,
            TitleFa = row.SnappShopName ?? string.Empty,
            Color = row.SnappShopColor,
            Guarantee = row.SnappShopGuarantee,
        };

        ExtractFeatures(product);
        return product;
    }

    /// <summary>
    /// Extracts features from a ProductShopViewModel.
    /// </summary>
    public SnappShopProduct ExtractFromViewModel(ProductShopViewModel viewModel)
    {
        var product = new SnappShopProduct
        {
            Link = viewModel.Link ?? string.Empty,
            TitleFa = viewModel.Name ?? string.Empty,
            TitleEn = viewModel.EnName,
            Brand = viewModel.Brand,
            Category = viewModel.Category,
            Color = viewModel.Color,
            Guarantee = viewModel.Warranty ?? viewModel.Guarantee,
            PartNumber = viewModel.PartNumber,
            Price = viewModel.Price > 0 ? viewModel.Price : null,
        };

        ExtractFeatures(product);
        return product;
    }

    /// <summary>
    /// Extracts features from raw SnappShop data.
    /// </summary>
    public SnappShopProduct ExtractFromRaw(
        string productId,
        string link,
        string titleFa,
        string? titleEn = null,
        string? brand = null,
        string? category = null,
        string? color = null,
        string? guarantee = null,
        string? partNumber = null)
    {
        var product = new SnappShopProduct
        {
            ProductId = productId,
            Link = link,
            TitleFa = titleFa,
            TitleEn = titleEn,
            Brand = brand,
            Category = category,
            Color = color,
            Guarantee = guarantee,
            PartNumber = partNumber,
        };

        ExtractFeatures(product);
        return product;
    }

    /// <summary>
    /// Extracts features from JSON (e.g., SnappShop API response).
    /// </summary>
    public SnappShopProduct? ExtractFromJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var product = new SnappShopProduct
            {
                ProductId = GetJsonString(root, "id", "productId", "product_id") ?? string.Empty,
                Link = GetJsonString(root, "url", "link", "publicUrl") ?? string.Empty,
                EditLink = GetJsonString(root, "editUrl", "edit_url", "editLink"),
                TitleFa = GetJsonString(root, "title", "name", "titleFa", "title_fa") ?? string.Empty,
                TitleEn = GetJsonString(root, "titleEn", "title_en", "enName"),
                Brand = GetJsonString(root, "brand", "brandName"),
                Category = GetJsonString(root, "category", "categoryName"),
                Color = GetJsonString(root, "color", "colorName", "variant"),
                Guarantee = GetJsonString(root, "warranty", "guarantee"),
                PartNumber = GetJsonString(root, "sku", "partNumber", "mpn"),
                Price = GetJsonLong(root, "price", "finalPrice"),
            };

            ExtractFeatures(product);
            return product;
        }
        catch (Exception ex)
        {
            return new SnappShopProduct
            {
                Warnings = { $"JSON parse error: {ex.Message}" }
            };
        }
    }

    #endregion

    #region Matching Methods

    /// <summary>
    /// Matches a single SnappShop product against Digikala references.
    /// </summary>
    public SnappShopMatchResult Match(SnappShopProduct product)
    {
        var result = new SnappShopMatchResult { SnappShopProduct = product };

        if (product.FeaturePack == null)
        {
            return result;
        }

        result.BestMatch = _matcher.FindBestMatch(product.FeaturePack);
        result.TopMatches = _matcher.FindAllMatches(product.FeaturePack, 5);

        // Extract DKP from Digikala URL
        if (result.BestMatch?.MatchedProduct?.Url != null)
        {
            result.DigikalaDkp = ExtractDkp(result.BestMatch.MatchedProduct.Url);
        }

        return result;
    }

    /// <summary>
    /// Extracts features and matches in one step.
    /// </summary>
    public SnappShopMatchResult ExtractAndMatch(RobotDataModelRow row)
    {
        var product = ExtractFromRobotRow(row);
        return Match(product);
    }

    /// <summary>
    /// Extracts features and matches from ProductShopViewModel.
    /// </summary>
    public SnappShopMatchResult ExtractAndMatch(ProductShopViewModel viewModel)
    {
        var product = ExtractFromViewModel(viewModel);
        return Match(product);
    }

    /// <summary>
    /// Processes a batch of RobotDataModelRows.
    /// </summary>
    public SnappShopBatchResult ProcessBatch(IEnumerable<RobotDataModelRow> rows, int? maxProducts = null)
    {
        var result = new SnappShopBatchResult();
        var rowList = maxProducts.HasValue ? rows.Take(maxProducts.Value).ToList() : rows.ToList();

        foreach (var row in rowList)
        {
            result.TotalProducts++;

            try
            {
                var matchResult = ExtractAndMatch(row);
                result.Results.Add(matchResult);

                if (matchResult.IsConfidentMatch)
                    result.ConfidentMatches++;
                else if (matchResult.IsProbableMatch)
                    result.ProbableMatches++;
                else
                    result.NoMatches++;
            }
            catch
            {
                result.Errors++;
            }
        }

        return result;
    }

    /// <summary>
    /// Processes a batch of ProductShopViewModels.
    /// </summary>
    public SnappShopBatchResult ProcessBatch(IEnumerable<ProductShopViewModel> viewModels, int? maxProducts = null)
    {
        var result = new SnappShopBatchResult();
        var vmList = maxProducts.HasValue ? viewModels.Take(maxProducts.Value).ToList() : viewModels.ToList();

        foreach (var vm in vmList)
        {
            result.TotalProducts++;

            try
            {
                var matchResult = ExtractAndMatch(vm);
                result.Results.Add(matchResult);

                if (matchResult.IsConfidentMatch)
                    result.ConfidentMatches++;
                else if (matchResult.IsProbableMatch)
                    result.ProbableMatches++;
                else
                    result.NoMatches++;
            }
            catch
            {
                result.Errors++;
            }
        }

        return result;
    }

    #endregion

    #region Feature Extraction

    private void ExtractFeatures(SnappShopProduct product)
    {
        var combinedTitle = $"{product.TitleEn} {product.TitleFa}".Trim();

        // Detect category
        if (string.IsNullOrEmpty(product.CategoryCode))
        {
            product.CategoryCode = DetectCategory(combinedTitle, product.Category);
        }

        // Extract brand
        if (string.IsNullOrEmpty(product.Brand))
        {
            product.Brand = ExtractBrand(combinedTitle);
        }
        product.BrandCode = NormalizeBrandCode(product.Brand ?? string.Empty);

        // Extract model
        product.Model = ExtractModel(combinedTitle, product.Brand, product.CategoryCode);

        // Extract part number if not provided
        if (string.IsNullOrEmpty(product.PartNumber))
        {
            product.PartNumber = ExtractPartNumber(combinedTitle, product.CategoryCode);
        }

        // Extract color if not provided
        if (string.IsNullOrEmpty(product.Color))
        {
            product.Color = ExtractColor(combinedTitle);
        }

        // Create feature pack
        if (FeaturePackFactory.IsSupported(product.CategoryCode))
        {
            try
            {
                product.FeaturePack = CreateFeaturePack(product, combinedTitle);
                product.ExtractionConfidence = CalculateConfidence(product);
            }
            catch (Exception ex)
            {
                product.Warnings.Add($"FeaturePack creation failed: {ex.Message}");
            }
        }
        else
        {
            product.Warnings.Add($"Unsupported category: {product.CategoryCode}");
        }
    }

    private BaseFeaturePack CreateFeaturePack(SnappShopProduct product, string combinedTitle)
    {
        var pack = FeaturePackFactory.Create(product.CategoryCode);

        // Set common fields
        pack.Url = product.Link;
        pack.BrandCode = product.BrandCode;
        pack.BrandFa = product.Brand ?? string.Empty;
        pack.Model = product.Model ?? string.Empty;
        pack.PartNumber = product.PartNumber;
        pack.Color = product.Color;
        pack.TitleFa = product.TitleFa;
        pack.TitleEn = product.TitleEn ?? string.Empty;
        pack.CategoryCode = product.CategoryCode;

        // Category-specific extraction
        switch (pack)
        {
            case MobileFeaturePack mobile:
                ExtractMobileFeatures(mobile, combinedTitle);
                break;
            case LaptopFeaturePack laptop:
                ExtractLaptopFeatures(laptop, combinedTitle);
                break;
            case TabletFeaturePack tablet:
                ExtractTabletFeatures(tablet, combinedTitle);
                break;
            case SmartwatchFeaturePack smartwatch:
                ExtractSmartwatchFeatures(smartwatch, combinedTitle);
                break;
            case HeadphoneFeaturePack headphone:
                ExtractHeadphoneFeatures(headphone, combinedTitle);
                break;
            case PowerBankFeaturePack powerbank:
                ExtractPowerBankFeatures(powerbank, combinedTitle);
                break;
            case ConsoleFeaturePack console:
                ExtractConsoleFeatures(console, combinedTitle);
                break;
            case GoldCoinFeaturePack goldcoin:
                ExtractGoldCoinFeatures(goldcoin, combinedTitle);
                break;
            case ExternalHddFeaturePack externalhdd:
                ExtractExternalHddFeatures(externalhdd, combinedTitle);
                break;
            case ChargerFeaturePack charger:
                ExtractChargerFeatures(charger, combinedTitle);
                break;
            case CableFeaturePack cable:
                ExtractCableFeatures(cable, combinedTitle);
                break;
            case SpeakerFeaturePack speaker:
                ExtractSpeakerFeatures(speaker, combinedTitle);
                break;
            case KeyboardMouseFeaturePack keyboardMouse:
                ExtractKeyboardMouseFeatures(keyboardMouse, combinedTitle);
                break;
            case CameraFeaturePack camera:
                ExtractCameraFeatures(camera, combinedTitle);
                break;
            case CaseGlassFeaturePack caseGlass:
                ExtractCaseGlassFeatures(caseGlass, combinedTitle);
                break;
        }

        return pack;
    }

    #endregion

    #region Category-Specific Extraction

    private void ExtractMobileFeatures(MobileFeaturePack pack, string title)
    {
        var (storage, ram) = ExtractStorageAndRam(title);
        pack.StorageGb = storage;
        pack.RamGb = ram;

        // Network
        if (Regex.IsMatch(title, @"\b5G\b", RegexOptions.IgnoreCase))
            pack.Network = "5G";
        else if (Regex.IsMatch(title, @"\b4G\b|LTE", RegexOptions.IgnoreCase))
            pack.Network = "4G";

        // SIM count
        if (Regex.IsMatch(title, @"دو\s*سیم|Dual\s*SIM|2\s*SIM", RegexOptions.IgnoreCase))
            pack.SimCount = "Dual";
        else if (Regex.IsMatch(title, @"تک\s*سیم|Single\s*SIM", RegexOptions.IgnoreCase))
            pack.SimCount = "Single";

        // Region
        var regionMatch = Regex.Match(title, @"\b(Global|Vietnam|China|India|EU|USA|UAE|ویتنام|چین|هند)\b", RegexOptions.IgnoreCase);
        if (regionMatch.Success)
            pack.Region = NormalizeRegion(regionMatch.Value);
    }

    private void ExtractLaptopFeatures(LaptopFeaturePack pack, string title)
    {
        // RAM
        var ramMatch = Regex.Match(title, @"(\d+)\s*(?:GB|گیگابایت)\s*(?:RAM|رم)|(?:RAM|رم)\s*(\d+)\s*(?:GB|گیگابایت)", RegexOptions.IgnoreCase);
        if (ramMatch.Success)
        {
            var val = ramMatch.Groups[1].Success ? ramMatch.Groups[1].Value : ramMatch.Groups[2].Value;
            if (int.TryParse(val, out var ram) && ram is >= 1 and <= 128)
                pack.RamGb = ram;
        }

        // Storage
        var storageMatch = Regex.Match(title, @"(\d+)\s*(GB|TB)\s*(SSD|eMMC|NVMe|HDD)?", RegexOptions.IgnoreCase);
        if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
        {
            if (storageMatch.Groups[2].Value.Equals("TB", StringComparison.OrdinalIgnoreCase))
                storage *= 1024;
            if (storage >= 64)
            {
                pack.StorageGb = storage;
                if (storageMatch.Groups[3].Success)
                    pack.StorageType = storageMatch.Groups[3].Value.ToUpperInvariant();
            }
        }

        // CPU
        var cpuMatch = Regex.Match(title, @"(i[357][-\s]?\d+[A-Z]*|Core\s*(?:Ultra\s*)?\d+|M\d+(?:\s*Pro)?(?:\s*Max)?|Ryzen\s*\d+\s*\d*[A-Z]*|Celeron|Pentium)", RegexOptions.IgnoreCase);
        if (cpuMatch.Success)
            pack.Cpu = cpuMatch.Value.Trim();

        // GPU
        var gpuMatch = Regex.Match(title, @"(RTX\s*\d+|GTX\s*\d+|Radeon\s*[A-Z]*\s*\d+|MX\d+)", RegexOptions.IgnoreCase);
        if (gpuMatch.Success)
            pack.Gpu = gpuMatch.Value.Trim();

        // Screen size
        var screenMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
        if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screen))
            pack.ScreenSizeInch = screen;
    }

    private void ExtractTabletFeatures(TabletFeaturePack pack, string title)
    {
        var (storage, ram) = ExtractStorageAndRam(title);
        pack.StorageGb = storage;
        pack.RamGb = ram;

        // Device kind
        pack.DeviceKind = Regex.IsMatch(title, @"e-?reader|کتابخوان", RegexOptions.IgnoreCase) ? "EReader" : "Tablet";

        // Network
        if (Regex.IsMatch(title, @"LTE|4G|5G|سیم\s*کارت", RegexOptions.IgnoreCase))
            pack.Network = "LTE";
        else if (Regex.IsMatch(title, @"WiFi", RegexOptions.IgnoreCase))
            pack.Network = "WiFi";
    }

    private void ExtractSmartwatchFeatures(SmartwatchFeaturePack pack, string title)
    {
        var sizeMatch = Regex.Match(title, @"(\d{2})\s*(?:mm|میلی)", RegexOptions.IgnoreCase);
        if (sizeMatch.Success && int.TryParse(sizeMatch.Groups[1].Value, out var size))
            pack.CaseSizeMm = size;

        pack.WearableKind = Regex.IsMatch(title, @"band|مچ\s*بند|فیتنس", RegexOptions.IgnoreCase) ? "FitnessBand" : "Smartwatch";

        if (Regex.IsMatch(title, @"LTE|سیم\s*کارت", RegexOptions.IgnoreCase))
            pack.Connectivity = "LTE";
        else if (Regex.IsMatch(title, @"GPS", RegexOptions.IgnoreCase))
            pack.Connectivity = "GPS";
        else
            pack.Connectivity = "Bluetooth";
    }

    private void ExtractHeadphoneFeatures(HeadphoneFeaturePack pack, string title)
    {
        if (Regex.IsMatch(title, @"TWS|ایرباد|AirPods|Buds", RegexOptions.IgnoreCase))
            pack.AudioDeviceKind = "TWS";
        else if (Regex.IsMatch(title, @"Neckband|دورگردنی", RegexOptions.IgnoreCase))
            pack.AudioDeviceKind = "Neckband";
        else if (Regex.IsMatch(title, @"Over\s*Ear|روگوشی", RegexOptions.IgnoreCase))
            pack.AudioDeviceKind = "OverEar";
        else if (Regex.IsMatch(title, @"Gaming|گیمینگ", RegexOptions.IgnoreCase))
            pack.AudioDeviceKind = "GamingHeadset";
        else
            pack.AudioDeviceKind = "TWS";

        if (Regex.IsMatch(title, @"Bluetooth|بلوتوث|Wireless|بی\s*سیم", RegexOptions.IgnoreCase))
            pack.ConnectionType = "Bluetooth";
        else if (Regex.IsMatch(title, @"Wired|سیمی", RegexOptions.IgnoreCase))
            pack.ConnectionType = "Wired";

        pack.HasANC = Regex.IsMatch(title, @"ANC|Noise\s*Cancell|نویز\s*کنسل", RegexOptions.IgnoreCase);
    }

    private void ExtractPowerBankFeatures(PowerBankFeaturePack pack, string title)
    {
        var capacityMatch = Regex.Match(title, @"(\d{4,6})\s*(?:mAh|میلی\s*آمپر)", RegexOptions.IgnoreCase);
        if (capacityMatch.Success && int.TryParse(capacityMatch.Groups[1].Value, out var capacity))
            pack.CapacityMah = capacity;

        var powerMatch = Regex.Match(title, @"(\d{2,3})\s*(?:W|وات)", RegexOptions.IgnoreCase);
        if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            pack.MaxOutputWatt = power;

        if (Regex.IsMatch(title, @"MagSafe|مگ\s*سیف", RegexOptions.IgnoreCase))
            pack.ChargingMode = "MagSafeCompatible";
        else if (Regex.IsMatch(title, @"Wireless|بی\s*سیم|Qi", RegexOptions.IgnoreCase))
            pack.ChargingMode = "WirelessQi";
        else
            pack.ChargingMode = "WiredOnly";
    }

    private void ExtractConsoleFeatures(ConsoleFeaturePack pack, string title)
    {
        if (Regex.IsMatch(title, @"PS5\s*Pro|پی\s*اس\s*5\s*پرو", RegexOptions.IgnoreCase))
            pack.ConsoleModelFamily = "PS5 Pro";
        else if (Regex.IsMatch(title, @"PS5\s*Slim", RegexOptions.IgnoreCase))
            pack.ConsoleModelFamily = "PS5 Slim";
        else if (Regex.IsMatch(title, @"PS5|PlayStation\s*5|پی\s*اس\s*5|پلی\s*استیشن\s*5", RegexOptions.IgnoreCase))
            pack.ConsoleModelFamily = "PS5";
        else if (Regex.IsMatch(title, @"PS4|PlayStation\s*4|پی\s*اس\s*4", RegexOptions.IgnoreCase))
            pack.ConsoleModelFamily = "PS4";
        else if (Regex.IsMatch(title, @"Xbox\s*Series\s*X", RegexOptions.IgnoreCase))
            pack.ConsoleModelFamily = "Xbox Series X";
        else if (Regex.IsMatch(title, @"Xbox\s*Series\s*S", RegexOptions.IgnoreCase))
            pack.ConsoleModelFamily = "Xbox Series S";
        else if (Regex.IsMatch(title, @"Nintendo\s*Switch", RegexOptions.IgnoreCase))
            pack.ConsoleModelFamily = "Nintendo Switch";

        if (Regex.IsMatch(title, @"Digital|دیجیتال", RegexOptions.IgnoreCase))
            pack.Edition = "Digital";
        else if (Regex.IsMatch(title, @"Disc|دیسک", RegexOptions.IgnoreCase))
            pack.Edition = "Disc";

        var storageMatch = Regex.Match(title, @"(\d+)\s*(?:TB|ترابایت)", RegexOptions.IgnoreCase);
        if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var tb))
            pack.StorageGb = tb * 1024;

        if (Regex.IsMatch(title, @"Europe|اروپا|EU|Region\s*2", RegexOptions.IgnoreCase))
            pack.Region = "Europe";
        else if (Regex.IsMatch(title, @"USA|آمریکا|Region\s*1", RegexOptions.IgnoreCase))
            pack.Region = "USA";
        else if (Regex.IsMatch(title, @"Asia|آسیا|Region\s*3", RegexOptions.IgnoreCase))
            pack.Region = "Asia";
    }

    private void ExtractGoldCoinFeatures(GoldCoinFeaturePack pack, string title)
    {
        if (Regex.IsMatch(title, @"شمش|Bar|Bullion", RegexOptions.IgnoreCase))
            pack.AssetKind = "Bar";
        else if (Regex.IsMatch(title, @"آب\s*شده|Melted", RegexOptions.IgnoreCase))
            pack.AssetKind = "MeltedGold";
        else
            pack.AssetKind = "Coin";

        if (Regex.IsMatch(title, @"تمام\s*سکه|Full\s*Coin", RegexOptions.IgnoreCase))
            pack.CoinType = "Full";
        else if (Regex.IsMatch(title, @"نیم\s*سکه|Half", RegexOptions.IgnoreCase))
            pack.CoinType = "Half";
        else if (Regex.IsMatch(title, @"ربع\s*سکه|Quarter", RegexOptions.IgnoreCase))
            pack.CoinType = "Quarter";
        else if (Regex.IsMatch(title, @"گرمی", RegexOptions.IgnoreCase))
            pack.CoinType = "Gram";

        if (Regex.IsMatch(title, @"طرح\s*قدیم|Old", RegexOptions.IgnoreCase))
            pack.Design = "Old";
        else if (Regex.IsMatch(title, @"طرح\s*جدید|New|امامی", RegexOptions.IgnoreCase))
            pack.Design = "New";

        if (Regex.IsMatch(title, @"بهار\s*آزادی|Bahar", RegexOptions.IgnoreCase))
            pack.Issuer = "BaharAzadi";
        else if (Regex.IsMatch(title, @"پارسیان|Parsian", RegexOptions.IgnoreCase))
            pack.Issuer = "Parsian";
    }

    private void ExtractExternalHddFeatures(ExternalHddFeaturePack pack, string title)
    {
        pack.DriveType = Regex.IsMatch(title, @"\bSSD\b", RegexOptions.IgnoreCase) ? "SSD" : "HDD";

        var tbMatch = Regex.Match(title, @"(\d+)\s*(?:TB|ترابایت)", RegexOptions.IgnoreCase);
        if (tbMatch.Success && double.TryParse(tbMatch.Groups[1].Value, out var tb))
        {
            pack.CapacityTb = tb;
            pack.CapacityGb = (int)(tb * 1024);
        }
        else
        {
            var gbMatch = Regex.Match(title, @"(\d{3,4})\s*(?:GB|گیگابایت)", RegexOptions.IgnoreCase);
            if (gbMatch.Success && int.TryParse(gbMatch.Groups[1].Value, out var gb))
            {
                pack.CapacityGb = gb;
                pack.CapacityTb = gb / 1024.0;
            }
        }

        if (Regex.IsMatch(title, @"USB\s*3\.2|USB-C|Type-C", RegexOptions.IgnoreCase))
            pack.UsbInterface = "USB 3.2";
        else if (Regex.IsMatch(title, @"USB\s*3", RegexOptions.IgnoreCase))
            pack.UsbInterface = "USB 3.0";
    }

    private void ExtractChargerFeatures(ChargerFeaturePack pack, string title)
    {
        if (Regex.IsMatch(title, @"Car|فندکی|خودرو", RegexOptions.IgnoreCase))
            pack.ChargerKind = "CarCharger";
        else if (Regex.IsMatch(title, @"Wireless|بی\s*سیم", RegexOptions.IgnoreCase))
            pack.ChargerKind = "WirelessCharger";
        else
            pack.ChargerKind = "WallCharger";

        pack.IsGaN = Regex.IsMatch(title, @"GaN", RegexOptions.IgnoreCase);

        var powerMatch = Regex.Match(title, @"(\d{2,3})\s*(?:W|وات)", RegexOptions.IgnoreCase);
        if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            pack.PowerWatt = power;
    }

    private void ExtractCableFeatures(CableFeaturePack pack, string title)
    {
        pack.CableKind = Regex.IsMatch(title, @"Data|دیتا", RegexOptions.IgnoreCase) ? "DataCable" : "ChargingCable";

        if (Regex.IsMatch(title, @"Lightning|لایتنینگ", RegexOptions.IgnoreCase))
            pack.ConnectorEnd = "Lightning";
        else if (Regex.IsMatch(title, @"Type-C|USB-C|تایپ\s*سی", RegexOptions.IgnoreCase))
            pack.ConnectorEnd = "USB-C";
        else if (Regex.IsMatch(title, @"Micro|میکرو", RegexOptions.IgnoreCase))
            pack.ConnectorEnd = "MicroUSB";

        var lengthMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:m|متر|meter)", RegexOptions.IgnoreCase);
        if (lengthMatch.Success && double.TryParse(lengthMatch.Groups[1].Value, out var length))
            pack.LengthM = length;
    }

    private void ExtractSpeakerFeatures(SpeakerFeaturePack pack, string title)
    {
        if (Regex.IsMatch(title, @"Soundbar|ساندبار", RegexOptions.IgnoreCase))
            pack.SpeakerKind = "Soundbar";
        else if (Regex.IsMatch(title, @"Party|پارتی", RegexOptions.IgnoreCase))
            pack.SpeakerKind = "PartyBox";
        else
            pack.SpeakerKind = "PortableSpeaker";

        var powerMatch = Regex.Match(title, @"(\d{1,3})\s*(?:W|وات)", RegexOptions.IgnoreCase);
        if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            pack.PowerWatt = power;
    }

    private void ExtractKeyboardMouseFeatures(KeyboardMouseFeaturePack pack, string title)
    {
        if (Regex.IsMatch(title, @"Mouse|موس|ماوس", RegexOptions.IgnoreCase))
            pack.InputDeviceKind = "Mouse";
        else if (Regex.IsMatch(title, @"Combo|ست|کیبورد\s*و\s*موس", RegexOptions.IgnoreCase))
            pack.InputDeviceKind = "Combo";
        else
            pack.InputDeviceKind = "Keyboard";

        if (Regex.IsMatch(title, @"Wireless|بی\s*سیم|2\.4\s*GHz", RegexOptions.IgnoreCase))
            pack.ConnectionType = "Wireless";
        else if (Regex.IsMatch(title, @"Bluetooth|بلوتوث", RegexOptions.IgnoreCase))
            pack.ConnectionType = "Bluetooth";
        else
            pack.ConnectionType = "Wired";

        pack.IsMechanical = Regex.IsMatch(title, @"Mechanical|مکانیکال", RegexOptions.IgnoreCase);
    }

    private void ExtractCameraFeatures(CameraFeaturePack pack, string title)
    {
        if (Regex.IsMatch(title, @"DSLR", RegexOptions.IgnoreCase))
            pack.CameraKind = "DSLR";
        else if (Regex.IsMatch(title, @"Mirrorless|بدون\s*آینه", RegexOptions.IgnoreCase))
            pack.CameraKind = "Mirrorless";
        else if (Regex.IsMatch(title, @"Action|اکشن|GoPro", RegexOptions.IgnoreCase))
            pack.CameraKind = "ActionCam";
        else
            pack.CameraKind = "Compact";

        pack.BodyOnly = Regex.IsMatch(title, @"Body\s*Only|بدون\s*لنز|بادی", RegexOptions.IgnoreCase);
    }

    private void ExtractCaseGlassFeatures(CaseGlassFeaturePack pack, string title)
    {
        pack.AccessoryKind = Regex.IsMatch(title, @"Glass|گلس|محافظ\s*صفحه", RegexOptions.IgnoreCase) ? "Glass" : "Case";

        if (Regex.IsMatch(title, @"Silicone|سیلیکون", RegexOptions.IgnoreCase))
            pack.Material = "Silicone";
        else if (Regex.IsMatch(title, @"Leather|چرم", RegexOptions.IgnoreCase))
            pack.Material = "Leather";
        else if (Regex.IsMatch(title, @"TPU", RegexOptions.IgnoreCase))
            pack.Material = "TPU";

        var deviceMatch = Regex.Match(title, @"(?:برای|for|مناسب)\s+(.+?)(?:\s*-|$)", RegexOptions.IgnoreCase);
        if (deviceMatch.Success)
            pack.CompatibleModel = deviceMatch.Groups[1].Value.Trim();
    }

    #endregion

    #region Helper Methods

    private (int? storage, int? ram) ExtractStorageAndRam(string title)
    {
        int? storage = null;
        int? ram = null;

        // Pattern 1: "128GB / 8GB RAM" or "256 گیگ و رم 12"
        var combinedMatch = Regex.Match(title, @"(\d+)\s*(?:GB|گیگابایت|گیگ)(?:\s+(?:و|and|/)\s+|\s*/\s*)(?:RAM|رم)?\s*(\d+)", RegexOptions.IgnoreCase);
        if (combinedMatch.Success)
        {
            if (int.TryParse(combinedMatch.Groups[1].Value, out var st) && st is >= 8 and <= 2048)
                storage = st;
            if (int.TryParse(combinedMatch.Groups[2].Value, out var r) && r is >= 1 and <= 64)
                ram = r;
        }

        // Pattern 2: Explicit "Storage 256GB"
        if (storage == null)
        {
            var storageMatch = Regex.Match(title, @"(?:Storage|ظرفیت|حافظه)\s*[:]*\s*(\d+)\s*(?:GB|گیگابایت|گیگ)", RegexOptions.IgnoreCase);
            if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var s) && s is >= 8 and <= 2048)
                storage = s;
        }

        // Pattern 3: Explicit "RAM 8GB"
        if (ram == null)
        {
            var ramMatch = Regex.Match(title, @"(?:RAM|رم)\s*[:]*\s*(\d+)\s*(?:GB|گیگابایت|گیگ)|(\d+)\s*(?:GB|گیگابایت|گیگ)\s*(?:RAM|رم)", RegexOptions.IgnoreCase);
            if (ramMatch.Success)
            {
                var val = ramMatch.Groups[1].Success ? ramMatch.Groups[1].Value : ramMatch.Groups[2].Value;
                if (int.TryParse(val, out var r) && r is >= 1 and <= 64)
                    ram = r;
            }
        }

        // Pattern 4: Standalone numbers with GB (heuristic)
        if (storage == null || ram == null)
        {
            var gbMatches = Regex.Matches(title, @"(\d+)\s*(?:GB|گیگابایت|گیگ)", RegexOptions.IgnoreCase);
            var values = gbMatches.Select(m => int.TryParse(m.Groups[1].Value, out var v) ? v : 0).Where(v => v > 0).OrderByDescending(v => v).ToList();

            if (values.Count >= 2)
            {
                if (storage == null && values[0] is >= 32 and <= 2048)
                    storage = values[0];
                if (ram == null && values[1] is >= 1 and <= 64)
                    ram = values[1];
            }
            else if (values.Count == 1)
            {
                if (values[0] >= 64 && storage == null)
                    storage = values[0];
                else if (values[0] <= 32 && ram == null)
                    ram = values[0];
            }
        }

        return (storage, ram);
    }

    private string DetectCategory(string title, string? snappShopCategory)
    {
        // First try SnappShop category mapping
        if (!string.IsNullOrEmpty(snappShopCategory))
        {
            var normalizedCat = snappShopCategory.Trim().ToLowerInvariant();
            foreach (var (key, code) in _categoryMappings)
            {
                if (normalizedCat.Contains(key, StringComparison.OrdinalIgnoreCase))
                    return code;
            }
        }

        // Then detect from title
        var categoryKeywords = new Dictionary<string, string[]>
        {
            ["Mobile"] = new[] { "گوشی", "موبایل", "mobile", "phone", "smartphone", "آیفون", "iphone", "سامسونگ", "galaxy" },
            ["Laptop"] = new[] { "لپ تاپ", "لپتاپ", "laptop", "notebook", "مک بوک", "macbook" },
            ["Tablet"] = new[] { "تبلت", "tablet", "ipad", "آیپد" },
            ["Smartwatch"] = new[] { "ساعت هوشمند", "smartwatch", "watch", "مچ بند", "اپل واچ", "apple watch" },
            ["Headphone"] = new[] { "هدفون", "هدست", "headphone", "earphone", "ایرپاد", "airpods", "buds", "هندزفری" },
            ["PowerBank"] = new[] { "پاوربانک", "powerbank", "power bank", "شارژر همراه" },
            ["Console"] = new[] { "کنسول", "playstation", "ps5", "ps4", "xbox", "نینتندو", "nintendo" },
            ["ExternalHDD"] = new[] { "هارد اکسترنال", "external hdd", "external ssd", "hard disk" },
            ["Charger"] = new[] { "شارژر", "charger", "آداپتور", "adapter" },
            ["Cable"] = new[] { "کابل", "cable" },
            ["Speaker"] = new[] { "اسپیکر", "بلندگو", "speaker", "soundbar" },
            ["Keyboard"] = new[] { "کیبورد", "keyboard" },
            ["Mouse"] = new[] { "موس", "ماوس", "mouse" },
            ["Camera"] = new[] { "دوربین", "camera" },
            ["GoldCoin"] = new[] { "سکه", "طلا", "gold", "شمش" },
        };

        foreach (var (category, keywords) in categoryKeywords)
        {
            if (keywords.Any(kw => title.Contains(kw, StringComparison.OrdinalIgnoreCase)))
                return category;
        }

        return "Unknown";
    }

    private string? ExtractBrand(string title)
    {
        var knownBrands = new[]
        {
            ("Samsung", new[] { "samsung", "سامسونگ" }),
            ("Apple", new[] { "apple", "اپل" }),
            ("Xiaomi", new[] { "xiaomi", "شیائومی", "redmi", "poco" }),
            ("Huawei", new[] { "huawei", "هواوی" }),
            ("Honor", new[] { "honor", "آنر" }),
            ("Sony", new[] { "sony", "سونی" }),
            ("Asus", new[] { "asus", "ایسوس" }),
            ("Lenovo", new[] { "lenovo", "لنوو" }),
            ("Nokia", new[] { "nokia", "نوکیا" }),
            ("Anker", new[] { "anker", "انکر" }),
            ("JBL", new[] { "jbl", "جی بی ال" }),
            ("Remax", new[] { "remax", "ریمکس" }),
            ("Baseus", new[] { "baseus", "بیسوس" }),
            ("WD", new[] { "western digital", "wd", "وسترن دیجیتال" }),
            ("Seagate", new[] { "seagate", "سیگیت" }),
            ("OnePlus", new[] { "oneplus", "وان پلاس" }),
            ("Oppo", new[] { "oppo", "اوپو" }),
            ("Realme", new[] { "realme", "ریلمی" }),
            ("Google", new[] { "google", "pixel", "گوگل" }),
            ("Microsoft", new[] { "microsoft", "surface", "مایکروسافت" }),
            ("HP", new[] { "hp", "اچ پی" }),
            ("Dell", new[] { "dell", "دل" }),
            ("Acer", new[] { "acer", "ایسر" }),
            ("MSI", new[] { "msi", "ام اس آی" }),
            ("Hoco", new[] { "hoco", "هوکو" }),
            ("Ugreen", new[] { "ugreen", "یوگرین" }),
            ("Orico", new[] { "orico", "اوریکو" }),
            ("SanDisk", new[] { "sandisk", "سن دیسک" }),
            ("Kingston", new[] { "kingston", "کینگستون" }),
            ("Amazfit", new[] { "amazfit", "امازفیت" }),
            ("Garmin", new[] { "garmin", "گارمین" }),
            ("Razer", new[] { "razer", "ریزر" }),
            ("Logitech", new[] { "logitech", "لاجیتک" }),
        };

        foreach (var (brand, patterns) in knownBrands)
        {
            if (patterns.Any(p => Regex.IsMatch(title, $@"\b{Regex.Escape(p)}\b", RegexOptions.IgnoreCase)))
                return brand;
        }

        return null;
    }

    private string NormalizeBrandCode(string brand)
    {
        if (string.IsNullOrEmpty(brand)) return string.Empty;

        var mappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["سامسونگ"] = "samsung", ["اپل"] = "apple", ["شیائومی"] = "xiaomi",
            ["هواوی"] = "huawei", ["آنر"] = "honor", ["سونی"] = "sony",
            ["ایسوس"] = "asus", ["لنوو"] = "lenovo", ["نوکیا"] = "nokia",
            ["انکر"] = "anker", ["ریمکس"] = "remax", ["بیسوس"] = "baseus",
            ["جی بی ال"] = "jbl", ["وسترن دیجیتال"] = "wd", ["سیگیت"] = "seagate",
        };

        if (mappings.TryGetValue(brand, out var code))
            return code;

        return brand.ToLowerInvariant().Replace(" ", "").Replace("-", "");
    }

    private string? ExtractModel(string title, string? brand, string category)
    {
        if (string.IsNullOrEmpty(title)) return null;

        var cleanTitle = title;
        if (!string.IsNullOrEmpty(brand))
            cleanTitle = Regex.Replace(cleanTitle, $@"\b{Regex.Escape(brand)}\b\s*", "", RegexOptions.IgnoreCase);

        return category.ToLowerInvariant() switch
        {
            "mobile" => ExtractMobileModel(cleanTitle),
            "laptop" => ExtractLaptopModel(cleanTitle),
            "console" => ExtractConsoleModel(cleanTitle),
            "smartwatch" => ExtractSmartwatchModel(cleanTitle),
            _ => null
        };
    }

    private string? ExtractMobileModel(string title)
    {
        // Normalize Persian to English for matching
        var normalizedTitle = title
            .Replace("گلکسی", "Galaxy")
            .Replace("آیفون", "iPhone")
            .Replace("ردمی", "Redmi");

        var patterns = new[]
        {
            @"(Galaxy\s*[A-Z]\d+(?:\s*(?:Ultra|Plus|\+|FE|5G))*)",
            @"(iPhone\s*\d+(?:\s*(?:Pro\s*Max|Pro|Plus))?)",
            @"(Redmi\s*Note?\s*\d+(?:\s*(?:Pro|5G))?)",
            @"((?:Mi|Poco)\s*\w+\s*\d*(?:\s*(?:Pro|5G))?)",
            @"((?:P|Mate|Nova)\s*\d+(?:\s*(?:Pro|Lite))?)",
            @"(Note\s*\d+(?:\s*(?:Pro|4G|5G))?)",  // Realme Note 50, Note 60, etc.
            @"([CN]\d+(?:\s*(?:Pro|4G|5G))?)",  // Realme C61, C75, N55, etc.
            @"(GT\s*\d*\s*(?:Neo|Master|Pro)?)",  // Realme GT series
            @"(Narzo\s*\d+(?:\s*(?:Pro|5G))?)",  // Realme Narzo series
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(normalizedTitle, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
                return match.Value.Trim();
        }
        return null;
    }

    private string? ExtractLaptopModel(string title)
    {
        var match = Regex.Match(title, @"(Vivobook|ZenBook|ROG|ThinkPad|IdeaPad|MacBook\s*(?:Air|Pro)?|Pavilion|EliteBook|Inspiron|XPS)[A-Za-z0-9\-\s]*", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private string? ExtractConsoleModel(string title)
    {
        var match = Regex.Match(title, @"(PlayStation\s*\d+(?:\s*(?:Slim|Pro))?|PS\d+(?:\s*(?:Slim|Pro))?|Xbox\s*(?:Series\s*[XS]|One)|Nintendo\s*Switch(?:\s*(?:Lite|OLED))?)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private string? ExtractSmartwatchModel(string title)
    {
        var match = Regex.Match(title, @"(Watch\s*(?:Ultra|SE|\d+)|Galaxy\s*Watch\s*\d*(?:\s*Classic)?|Apple\s*Watch|GT\s*\d+)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private string? ExtractPartNumber(string title, string category)
    {
        var patterns = category.ToLowerInvariant() switch
        {
            "mobile" => new[] { @"\b(SM-[A-Z]\d{3}[A-Z]?)\b", @"\b(A\d{4})\b" },
            "laptop" => new[] { @"\b([A-Z]\d{3}[A-Z]{2}-[A-Z0-9]+)\b" },
            "console" => new[] { @"\b(CFI-\d{4}[A-Z]?)\b", @"\b(\d{4}[AB])\b" },
            "powerbank" => new[] { @"\b(RPP[-]?\d+)\b", @"\b([A-Z]{2,3}\d{3,4})\b" },
            _ => new[] { @"\b([A-Z]{2,3}[-]?\d{3,5}[A-Z]?)\b" }
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
                return match.Groups[1].Value;
        }
        return null;
    }

    private string? ExtractColor(string title)
    {
        var colorPatterns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["مشکی"] = "Black", ["سیاه"] = "Black", ["سفید"] = "White", ["آبی"] = "Blue",
            ["سبز"] = "Green", ["قرمز"] = "Red", ["طلایی"] = "Gold", ["نقره‌ای"] = "Silver",
            ["نقره ای"] = "Silver", ["بنفش"] = "Purple", ["صورتی"] = "Pink", ["خاکستری"] = "Gray",
            ["کرم"] = "Cream", ["نارنجی"] = "Orange", ["یاسی"] = "Lavender", ["آبی آسمانی"] = "Sky Blue",
            ["سبز زیتونی"] = "Olive", ["بژ"] = "Beige", ["فیروزه ای"] = "Turquoise",
            ["black"] = "Black", ["white"] = "White", ["blue"] = "Blue", ["green"] = "Green",
            ["red"] = "Red", ["gold"] = "Gold", ["silver"] = "Silver", ["purple"] = "Purple",
            ["pink"] = "Pink", ["gray"] = "Gray", ["grey"] = "Gray", ["midnight"] = "Midnight",
            ["starlight"] = "Starlight", ["graphite"] = "Graphite", ["titanium"] = "Titanium",
            ["natural titanium"] = "Natural Titanium", ["phantom"] = "Phantom", ["cream"] = "Cream",
        };

        foreach (var (pattern, color) in colorPatterns.OrderByDescending(c => c.Key.Length))
        {
            if (title.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                return color;
        }
        return null;
    }

    private string NormalizeRegion(string region)
    {
        return region.ToLowerInvariant() switch
        {
            "ویتنام" => "Vietnam",
            "چین" => "China",
            "هند" => "India",
            _ => region
        };
    }

    private int CalculateConfidence(SnappShopProduct product)
    {
        int confidence = 0;

        if (!string.IsNullOrEmpty(product.BrandCode)) confidence += 20;
        if (!string.IsNullOrEmpty(product.Model)) confidence += 20;
        if (!string.IsNullOrEmpty(product.PartNumber)) confidence += 25;
        if (!string.IsNullOrEmpty(product.Color)) confidence += 10;

        if (product.FeaturePack != null)
        {
            var hardFields = product.FeaturePack.GetHardRejectFields();
            var populatedFields = hardFields.Values.Count(v => v != null);
            confidence += Math.Min(25, populatedFields * 5);
        }

        return Math.Min(100, confidence);
    }

    private static string? ExtractDkp(string url)
    {
        var match = Regex.Match(url, @"dkp-(\d+)", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }

    private static string? GetJsonString(JsonElement element, params string[] propertyNames)
    {
        foreach (var name in propertyNames)
        {
            if (TryFindJsonProperty(element, name, out var value) && value.ValueKind == JsonValueKind.String)
                return value.GetString();
        }
        return null;
    }

    private static long? GetJsonLong(JsonElement element, params string[] propertyNames)
    {
        foreach (var name in propertyNames)
        {
            if (TryFindJsonProperty(element, name, out var value))
            {
                if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var num))
                    return num;
                if (value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), out var parsed))
                    return parsed;
            }
        }
        return null;
    }

    private static bool TryFindJsonProperty(JsonElement element, string propertyName, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
                if (TryFindJsonProperty(property.Value, propertyName, out value))
                    return true;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (TryFindJsonProperty(item, propertyName, out value))
                    return true;
            }
        }
        value = default;
        return false;
    }

    private static Dictionary<string, string> BuildCategoryMappings()
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["گوشی موبایل"] = "Mobile", ["mobile"] = "Mobile", ["phone"] = "Mobile",
            ["لپ تاپ"] = "Laptop", ["laptop"] = "Laptop", ["notebook"] = "Laptop",
            ["تبلت"] = "Tablet", ["tablet"] = "Tablet",
            ["ساعت هوشمند"] = "Smartwatch", ["smartwatch"] = "Smartwatch", ["watch"] = "Smartwatch",
            ["هدفون"] = "Headphone", ["headphone"] = "Headphone", ["earphone"] = "Headphone",
            ["پاوربانک"] = "PowerBank", ["powerbank"] = "PowerBank",
            ["کنسول"] = "Console", ["console"] = "Console",
            ["هارد"] = "ExternalHDD", ["external"] = "ExternalHDD",
            ["شارژر"] = "Charger", ["charger"] = "Charger",
            ["کابل"] = "Cable", ["cable"] = "Cable",
            ["اسپیکر"] = "Speaker", ["speaker"] = "Speaker",
            ["کیبورد"] = "Keyboard", ["keyboard"] = "Keyboard",
            ["موس"] = "Mouse", ["mouse"] = "Mouse",
            ["دوربین"] = "Camera", ["camera"] = "Camera",
            ["قاب"] = "Case", ["case"] = "Case",
            ["گلس"] = "Glass", ["glass"] = "Glass",
            ["سکه"] = "GoldCoin", ["طلا"] = "GoldCoin",
        };
    }

    #endregion
}

/// <summary>
/// Builder for creating SnappShopFeaturePackCrawler.
/// </summary>
public static class SnappShopFeaturePackCrawlerBuilder
{
    /// <summary>
    /// Creates a crawler from Digikala reference JSON files.
    /// </summary>
    public static async Task<SnappShopFeaturePackCrawler> FromDigikalaReferencesAsync(string directoryPath)
    {
        var indexes = new List<DigikalaReferenceIndex>();

        foreach (var file in Directory.GetFiles(directoryPath, "digikala_*_reference.json"))
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                var index = JsonSerializer.Deserialize<DigikalaReferenceIndex>(json);
                if (index != null)
                {
                    index.BuildIndexes();
                    indexes.Add(index);
                }
            }
            catch
            {
                // Skip invalid files
            }
        }

        var matcher = ProductMatcherBuilder.FromMultipleIndexes(indexes);
        return new SnappShopFeaturePackCrawler(matcher);
    }

    /// <summary>
    /// Creates a crawler with a pre-loaded ProductMatcher.
    /// </summary>
    public static SnappShopFeaturePackCrawler WithMatcher(ProductMatcher matcher)
    {
        return new SnappShopFeaturePackCrawler(matcher);
    }
}
