using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Domains.ViewModels;
using VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Core.AI.Indexing;

/// <summary>
/// SnappShop reference product with extracted attributes (mirrors DigikalaReferenceProduct).
/// </summary>
public class SnappShopReferenceProduct
{
    /// <summary>SnappShop product ID.</summary>
    public string ProductId { get; set; } = string.Empty;

    /// <summary>Row number in Robot sheet.</summary>
    public int? RowNumber { get; set; }

    /// <summary>SnappShop public link.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>SnappShop edit link.</summary>
    public string? EditUrl { get; set; }

    /// <summary>Persian title.</summary>
    public string TitleFa { get; set; } = string.Empty;

    /// <summary>English title.</summary>
    public string? TitleEn { get; set; }

    /// <summary>Brand name (Persian or English).</summary>
    public string? Brand { get; set; }

    /// <summary>Normalized brand code.</summary>
    public string BrandCode { get; set; } = string.Empty;

    /// <summary>SnappShop category.</summary>
    public string? SnappShopCategory { get; set; }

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

    #region Category-Specific Attributes (Mobile/Tablet)

    public int? StorageGb { get; set; }
    public int? RamGb { get; set; }
    public string? Network { get; set; }
    public string? SimCount { get; set; }
    public string? Region { get; set; }

    #endregion

    #region Category-Specific Attributes (Laptop)

    public string? Cpu { get; set; }
    public string? Gpu { get; set; }
    public string? StorageType { get; set; }
    public string? RamType { get; set; }
    public double? ScreenSizeInch { get; set; }
    public string? PanelType { get; set; }

    #endregion

    #region Category-Specific Attributes (Smartwatch)

    public int? CaseSizeMm { get; set; }
    public string? WearableKind { get; set; }
    public string? Connectivity { get; set; }

    #endregion

    #region Category-Specific Attributes (Headphone)

    public string? AudioDeviceKind { get; set; }
    public string? ConnectionType { get; set; }
    public bool? HasANC { get; set; }

    #endregion

    #region Category-Specific Attributes (PowerBank)

    public int? CapacityMah { get; set; }
    public int? MaxOutputWatt { get; set; }
    public string? ChargingMode { get; set; }

    #endregion

    #region Category-Specific Attributes (Console)

    public string? ConsoleModelFamily { get; set; }
    public string? Edition { get; set; }
    public string? ModelNumber { get; set; }

    #endregion

    #region Category-Specific Attributes (GoldCoin)

    public string? AssetKind { get; set; }
    public string? CoinType { get; set; }
    public string? Design { get; set; }
    public string? Issuer { get; set; }
    public double? WeightGram { get; set; }
    public int? Purity { get; set; }

    #endregion

    #region Category-Specific Attributes (ExternalHDD)

    public string? DriveType { get; set; }
    public int? CapacityGb { get; set; }
    public double? CapacityTb { get; set; }
    public string? UsbInterface { get; set; }

    #endregion

    #region Category-Specific Attributes (Charger)

    public string? ChargerKind { get; set; }
    public int? PowerWatt { get; set; }
    public int? PortCount { get; set; }
    public bool? IsGaN { get; set; }

    #endregion

    #region Category-Specific Attributes (Cable)

    public string? CableKind { get; set; }
    public string? ConnectorEnd { get; set; }
    public string? ConnectorSource { get; set; }
    public double? LengthM { get; set; }

    #endregion

    #region Category-Specific Attributes (Speaker)

    public string? SpeakerKind { get; set; }

    #endregion

    #region Category-Specific Attributes (KeyboardMouse)

    public string? InputDeviceKind { get; set; }
    public bool? IsMechanical { get; set; }
    public int? MaxDPI { get; set; }

    #endregion

    #region Category-Specific Attributes (Camera)

    public string? CameraKind { get; set; }
    public double? Megapixels { get; set; }
    public bool? BodyOnly { get; set; }

    #endregion

    #region Category-Specific Attributes (CaseGlass)

    public string? AccessoryKind { get; set; }
    public string? Material { get; set; }
    public string? CompatibleModel { get; set; }

    #endregion

    #region Category-Specific Attributes (Tablet)

    public string? DeviceKind { get; set; }

    #endregion

    /// <summary>Extraction confidence (0-100).</summary>
    public int ExtractionConfidence { get; set; }

    /// <summary>Category confidence level.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public CategoryConfidence CategoryConfidence { get; set; } = CategoryConfidence.Medium;

    /// <summary>Extraction warnings.</summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>Indexed timestamp.</summary>
    public DateTime IndexedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// SnappShop reference index containing all products for a category.
/// </summary>
public class SnappShopReferenceIndex
{
    public string CategoryCode { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int TotalProducts { get; set; }
    public int HighConfidenceCount { get; set; }
    public int MediumConfidenceCount { get; set; }
    public int LowConfidenceCount { get; set; }
    public List<SnappShopReferenceProduct> Products { get; set; } = new();

    // Runtime indexes (not serialized)
    [JsonIgnore]
    public Dictionary<string, List<SnappShopReferenceProduct>> ByBrand { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, SnappShopReferenceProduct> ByProductId { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<SnappShopReferenceProduct>> ByPartNumber { get; private set; } = new();

    public void BuildIndexes()
    {
        ByBrand = Products
            .Where(p => !string.IsNullOrEmpty(p.BrandCode))
            .GroupBy(p => p.BrandCode.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        ByProductId = Products
            .Where(p => !string.IsNullOrEmpty(p.ProductId))
            .ToDictionary(p => p.ProductId, p => p, StringComparer.OrdinalIgnoreCase);

        ByPartNumber = Products
            .Where(p => !string.IsNullOrEmpty(p.PartNumber))
            .GroupBy(p => NormalizePartNumber(p.PartNumber!))
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
    }

    private static string NormalizePartNumber(string pn) =>
        Regex.Replace(pn.ToUpperInvariant(), @"[\s\-_]", "");

    public IEnumerable<SnappShopReferenceProduct> GetMatchableProducts() =>
        Products.Where(p => p.CategoryConfidence >= CategoryConfidence.Medium);
}

/// <summary>
/// Indexes SnappShop products and extracts features into FeaturePacks.
/// </summary>
public class SnappShopIndexer
{
    private readonly Dictionary<string, string> _brandMappings;
    private readonly Dictionary<string, string> _categoryMappings;

    public SnappShopIndexer()
    {
        _brandMappings = BuildBrandMappings();
        _categoryMappings = BuildCategoryMappings();
    }

    #region Indexing from Robot Sheet

    /// <summary>
    /// Indexes all products from a RobotDataModel.
    /// </summary>
    public Dictionary<string, SnappShopReferenceIndex> IndexFromRobotData(RobotDataModel robotData)
    {
        var indexes = new Dictionary<string, SnappShopReferenceIndex>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in robotData.EligibleRows)
        {
            var product = ExtractFromRobotRow(row);
            if (string.IsNullOrEmpty(product.CategoryCode) || product.CategoryCode == "Unknown")
                continue;

            if (!indexes.TryGetValue(product.CategoryCode, out var index))
            {
                index = new SnappShopReferenceIndex
                {
                    CategoryCode = product.CategoryCode,
                    CategoryName = product.CategoryCode
                };
                indexes[product.CategoryCode] = index;
            }

            index.Products.Add(product);
        }

        // Update counts and build indexes
        foreach (var index in indexes.Values)
        {
            index.TotalProducts = index.Products.Count;
            index.HighConfidenceCount = index.Products.Count(p => p.CategoryConfidence == CategoryConfidence.High);
            index.MediumConfidenceCount = index.Products.Count(p => p.CategoryConfidence == CategoryConfidence.Medium);
            index.LowConfidenceCount = index.Products.Count(p => p.CategoryConfidence == CategoryConfidence.Low);
            index.BuildIndexes();
        }

        return indexes;
    }

    /// <summary>
    /// Extracts a SnappShopReferenceProduct from a RobotDataModelRow.
    /// </summary>
    public SnappShopReferenceProduct ExtractFromRobotRow(RobotDataModelRow row)
    {
        var product = new SnappShopReferenceProduct
        {
            ProductId = row.SnappShopId ?? string.Empty,
            RowNumber = row.RowNumber,
            Url = row.SnappShopLink ?? string.Empty,
            TitleFa = row.SnappShopName ?? string.Empty,
            Color = NormalizeColor(row.SnappShopColor),
            Guarantee = row.SnappShopGuarantee,
        };

        ExtractFeatures(product);
        return product;
    }

    #endregion

    #region Indexing from ProductShopViewModel

    /// <summary>
    /// Indexes products from a list of ProductShopViewModels.
    /// </summary>
    public Dictionary<string, SnappShopReferenceIndex> IndexFromViewModels(IEnumerable<ProductShopViewModel> viewModels)
    {
        var indexes = new Dictionary<string, SnappShopReferenceIndex>(StringComparer.OrdinalIgnoreCase);

        foreach (var vm in viewModels)
        {
            var product = ExtractFromViewModel(vm);
            if (string.IsNullOrEmpty(product.CategoryCode) || product.CategoryCode == "Unknown")
                continue;

            if (!indexes.TryGetValue(product.CategoryCode, out var index))
            {
                index = new SnappShopReferenceIndex
                {
                    CategoryCode = product.CategoryCode,
                    CategoryName = product.CategoryCode
                };
                indexes[product.CategoryCode] = index;
            }

            index.Products.Add(product);
        }

        foreach (var index in indexes.Values)
        {
            index.TotalProducts = index.Products.Count;
            index.HighConfidenceCount = index.Products.Count(p => p.CategoryConfidence == CategoryConfidence.High);
            index.MediumConfidenceCount = index.Products.Count(p => p.CategoryConfidence == CategoryConfidence.Medium);
            index.LowConfidenceCount = index.Products.Count(p => p.CategoryConfidence == CategoryConfidence.Low);
            index.BuildIndexes();
        }

        return indexes;
    }

    /// <summary>
    /// Extracts a SnappShopReferenceProduct from a ProductShopViewModel.
    /// </summary>
    public SnappShopReferenceProduct ExtractFromViewModel(ProductShopViewModel vm)
    {
        var product = new SnappShopReferenceProduct
        {
            Url = vm.Link ?? string.Empty,
            TitleFa = vm.Name ?? string.Empty,
            TitleEn = vm.EnName,
            Brand = vm.Brand,
            SnappShopCategory = vm.Category,
            Color = NormalizeColor(vm.Color),
            Guarantee = vm.Warranty ?? vm.Guarantee,
            PartNumber = vm.PartNumber,
            Price = vm.Price > 0 ? vm.Price : null,
        };

        ExtractFeatures(product);
        return product;
    }

    #endregion

    #region Save/Load Index

    /// <summary>
    /// Saves indexes to JSON files in the specified directory.
    /// </summary>
    public async Task SaveIndexesAsync(Dictionary<string, SnappShopReferenceIndex> indexes, string directoryPath)
    {
        Directory.CreateDirectory(directoryPath);

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        foreach (var (categoryCode, index) in indexes)
        {
            var fileName = $"snappshop_{categoryCode.ToLowerInvariant()}_reference.json";
            var filePath = Path.Combine(directoryPath, fileName);
            var json = JsonSerializer.Serialize(index, options);
            await File.WriteAllTextAsync(filePath, json);
        }
    }

    /// <summary>
    /// Loads an index from a JSON file.
    /// </summary>
    public async Task<SnappShopReferenceIndex?> LoadIndexAsync(string filePath)
    {
        if (!File.Exists(filePath))
            return null;

        var json = await File.ReadAllTextAsync(filePath);
        var index = JsonSerializer.Deserialize<SnappShopReferenceIndex>(json);
        index?.BuildIndexes();
        return index;
    }

    /// <summary>
    /// Loads all indexes from a directory.
    /// </summary>
    public async Task<List<SnappShopReferenceIndex>> LoadAllIndexesAsync(string directoryPath)
    {
        var indexes = new List<SnappShopReferenceIndex>();

        foreach (var file in Directory.GetFiles(directoryPath, "snappshop_*_reference.json"))
        {
            var index = await LoadIndexAsync(file);
            if (index != null)
                indexes.Add(index);
        }

        return indexes;
    }

    #endregion

    #region Feature Extraction

    private void ExtractFeatures(SnappShopReferenceProduct product)
    {
        var combinedTitle = $"{product.TitleEn} {product.TitleFa}".Trim();

        // Detect category
        product.CategoryCode = DetectCategory(combinedTitle, product.SnappShopCategory);

        // Extract brand
        if (string.IsNullOrEmpty(product.Brand))
            product.Brand = ExtractBrand(combinedTitle);
        product.BrandCode = NormalizeBrandCode(product.Brand ?? string.Empty);

        // Extract model
        product.Model = ExtractModel(combinedTitle, product.Brand, product.CategoryCode);

        // Extract part number
        if (string.IsNullOrEmpty(product.PartNumber))
            product.PartNumber = ExtractPartNumber(combinedTitle, product.CategoryCode);

        // Extract color
        if (string.IsNullOrEmpty(product.Color))
            product.Color = ExtractColor(combinedTitle);

        // Category-specific extraction
        ExtractCategorySpecificAttributes(product, combinedTitle);

        // Calculate confidence
        product.ExtractionConfidence = CalculateConfidence(product);
        product.CategoryConfidence = DetermineConfidenceLevel(product);
    }

    private void ExtractCategorySpecificAttributes(SnappShopReferenceProduct product, string title)
    {
        switch (product.CategoryCode.ToLowerInvariant())
        {
            case "mobile":
                ExtractMobileAttributes(product, title);
                break;
            case "laptop":
                ExtractLaptopAttributes(product, title);
                break;
            case "tablet":
                ExtractTabletAttributes(product, title);
                break;
            case "smartwatch":
                ExtractSmartwatchAttributes(product, title);
                break;
            case "headphone":
                ExtractHeadphoneAttributes(product, title);
                break;
            case "powerbank":
                ExtractPowerBankAttributes(product, title);
                break;
            case "console":
                ExtractConsoleAttributes(product, title);
                break;
            case "goldcoin":
                ExtractGoldCoinAttributes(product, title);
                break;
            case "externalhdd":
                ExtractExternalHddAttributes(product, title);
                break;
            case "charger":
                ExtractChargerAttributes(product, title);
                break;
            case "cable":
                ExtractCableAttributes(product, title);
                break;
            case "speaker":
                ExtractSpeakerAttributes(product, title);
                break;
            case "keyboard":
            case "mouse":
                ExtractKeyboardMouseAttributes(product, title);
                break;
            case "camera":
                ExtractCameraAttributes(product, title);
                break;
            case "case":
            case "glass":
                ExtractCaseGlassAttributes(product, title);
                break;
        }
    }

    #endregion

    #region Category-Specific Extraction

    private void ExtractMobileAttributes(SnappShopReferenceProduct product, string title)
    {
        var (storage, ram) = ExtractStorageAndRam(title);
        product.StorageGb = storage;
        product.RamGb = ram;

        if (Regex.IsMatch(title, @"\b5G\b", RegexOptions.IgnoreCase))
            product.Network = "5G";
        else if (Regex.IsMatch(title, @"\b4G\b|LTE", RegexOptions.IgnoreCase))
            product.Network = "4G";

        if (Regex.IsMatch(title, @"دو\s*سیم|Dual\s*SIM|2\s*SIM", RegexOptions.IgnoreCase))
            product.SimCount = "Dual";
        else if (Regex.IsMatch(title, @"تک\s*سیم|Single\s*SIM", RegexOptions.IgnoreCase))
            product.SimCount = "Single";

        var regionMatch = Regex.Match(title, @"\b(Global|Vietnam|China|India|EU|USA|UAE|ویتنام|چین|هند)\b", RegexOptions.IgnoreCase);
        if (regionMatch.Success)
            product.Region = NormalizeRegion(regionMatch.Value);
    }

    private void ExtractLaptopAttributes(SnappShopReferenceProduct product, string title)
    {
        // RAM
        var ramMatch = Regex.Match(title, @"(\d+)\s*(?:GB|گیگابایت)\s*(?:RAM|رم|DDR)|(?:RAM|رم)\s*(\d+)", RegexOptions.IgnoreCase);
        if (ramMatch.Success)
        {
            var val = ramMatch.Groups[1].Success ? ramMatch.Groups[1].Value : ramMatch.Groups[2].Value;
            if (int.TryParse(val, out var ram) && ram is >= 1 and <= 128)
                product.RamGb = ram;
        }

        // Storage
        var storageMatch = Regex.Match(title, @"(\d+)\s*(GB|TB)\s*(SSD|eMMC|NVMe|HDD)?", RegexOptions.IgnoreCase);
        if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
        {
            if (storageMatch.Groups[2].Value.Equals("TB", StringComparison.OrdinalIgnoreCase))
                storage *= 1024;
            if (storage >= 64)
            {
                product.StorageGb = storage;
                if (storageMatch.Groups[3].Success)
                    product.StorageType = storageMatch.Groups[3].Value.ToUpperInvariant();
            }
        }

        // CPU
        var cpuMatch = Regex.Match(title, @"(i[357][-\s]?\d+[A-Z]*|Core\s*(?:Ultra\s*)?\d+|M\d+(?:\s*Pro)?(?:\s*Max)?|Ryzen\s*\d+|Celeron|Pentium)", RegexOptions.IgnoreCase);
        if (cpuMatch.Success)
            product.Cpu = cpuMatch.Value.Trim();

        // GPU
        var gpuMatch = Regex.Match(title, @"(RTX\s*\d+|GTX\s*\d+|Radeon|MX\d+)", RegexOptions.IgnoreCase);
        if (gpuMatch.Success)
            product.Gpu = gpuMatch.Value.Trim();

        // Screen
        var screenMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
        if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screen))
            product.ScreenSizeInch = screen;
    }

    private void ExtractTabletAttributes(SnappShopReferenceProduct product, string title)
    {
        var (storage, ram) = ExtractStorageAndRam(title);
        product.StorageGb = storage;
        product.RamGb = ram;

        product.DeviceKind = Regex.IsMatch(title, @"e-?reader|کتابخوان", RegexOptions.IgnoreCase) ? "EReader" : "Tablet";

        if (Regex.IsMatch(title, @"LTE|4G|5G|سیم\s*کارت", RegexOptions.IgnoreCase))
            product.Network = "LTE";
        else if (Regex.IsMatch(title, @"WiFi", RegexOptions.IgnoreCase))
            product.Network = "WiFi";
    }

    private void ExtractSmartwatchAttributes(SnappShopReferenceProduct product, string title)
    {
        var sizeMatch = Regex.Match(title, @"(\d{2})\s*(?:mm|میلی)", RegexOptions.IgnoreCase);
        if (sizeMatch.Success && int.TryParse(sizeMatch.Groups[1].Value, out var size))
            product.CaseSizeMm = size;

        product.WearableKind = Regex.IsMatch(title, @"band|مچ\s*بند|فیتنس", RegexOptions.IgnoreCase) ? "FitnessBand" : "Smartwatch";

        if (Regex.IsMatch(title, @"LTE|سیم\s*کارت", RegexOptions.IgnoreCase))
            product.Connectivity = "LTE";
        else if (Regex.IsMatch(title, @"GPS", RegexOptions.IgnoreCase))
            product.Connectivity = "GPS";
        else
            product.Connectivity = "Bluetooth";
    }

    private void ExtractHeadphoneAttributes(SnappShopReferenceProduct product, string title)
    {
        if (Regex.IsMatch(title, @"TWS|ایرباد|AirPods|Buds", RegexOptions.IgnoreCase))
            product.AudioDeviceKind = "TWS";
        else if (Regex.IsMatch(title, @"Neckband|دورگردنی", RegexOptions.IgnoreCase))
            product.AudioDeviceKind = "Neckband";
        else if (Regex.IsMatch(title, @"Over\s*Ear|روگوشی", RegexOptions.IgnoreCase))
            product.AudioDeviceKind = "OverEar";
        else if (Regex.IsMatch(title, @"Gaming|گیمینگ", RegexOptions.IgnoreCase))
            product.AudioDeviceKind = "GamingHeadset";
        else
            product.AudioDeviceKind = "TWS";

        if (Regex.IsMatch(title, @"Bluetooth|بلوتوث|Wireless|بی\s*سیم", RegexOptions.IgnoreCase))
            product.ConnectionType = "Bluetooth";
        else if (Regex.IsMatch(title, @"Wired|سیمی", RegexOptions.IgnoreCase))
            product.ConnectionType = "Wired";

        product.HasANC = Regex.IsMatch(title, @"ANC|Noise\s*Cancell|نویز\s*کنسل", RegexOptions.IgnoreCase);
    }

    private void ExtractPowerBankAttributes(SnappShopReferenceProduct product, string title)
    {
        var capacityMatch = Regex.Match(title, @"(\d{4,6})\s*(?:mAh|میلی\s*آمپر)", RegexOptions.IgnoreCase);
        if (capacityMatch.Success && int.TryParse(capacityMatch.Groups[1].Value, out var capacity))
            product.CapacityMah = capacity;

        var powerMatch = Regex.Match(title, @"(\d{2,3})\s*(?:W|وات)", RegexOptions.IgnoreCase);
        if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            product.MaxOutputWatt = power;

        if (Regex.IsMatch(title, @"MagSafe|مگ\s*سیف", RegexOptions.IgnoreCase))
            product.ChargingMode = "MagSafeCompatible";
        else if (Regex.IsMatch(title, @"Wireless|بی\s*سیم|Qi", RegexOptions.IgnoreCase))
            product.ChargingMode = "WirelessQi";
        else
            product.ChargingMode = "WiredOnly";
    }

    private void ExtractConsoleAttributes(SnappShopReferenceProduct product, string title)
    {
        if (Regex.IsMatch(title, @"PS5\s*Pro|پی\s*اس\s*5\s*پرو", RegexOptions.IgnoreCase))
            product.ConsoleModelFamily = "PS5 Pro";
        else if (Regex.IsMatch(title, @"PS5\s*Slim", RegexOptions.IgnoreCase))
            product.ConsoleModelFamily = "PS5 Slim";
        else if (Regex.IsMatch(title, @"PS5|PlayStation\s*5|پی\s*اس\s*5", RegexOptions.IgnoreCase))
            product.ConsoleModelFamily = "PS5";
        else if (Regex.IsMatch(title, @"PS4|PlayStation\s*4|پی\s*اس\s*4", RegexOptions.IgnoreCase))
            product.ConsoleModelFamily = "PS4";
        else if (Regex.IsMatch(title, @"Xbox\s*Series\s*X", RegexOptions.IgnoreCase))
            product.ConsoleModelFamily = "Xbox Series X";
        else if (Regex.IsMatch(title, @"Xbox\s*Series\s*S", RegexOptions.IgnoreCase))
            product.ConsoleModelFamily = "Xbox Series S";
        else if (Regex.IsMatch(title, @"Nintendo\s*Switch", RegexOptions.IgnoreCase))
            product.ConsoleModelFamily = "Nintendo Switch";

        if (Regex.IsMatch(title, @"Digital|دیجیتال", RegexOptions.IgnoreCase))
            product.Edition = "Digital";
        else if (Regex.IsMatch(title, @"Disc|دیسک", RegexOptions.IgnoreCase))
            product.Edition = "Disc";

        var storageMatch = Regex.Match(title, @"(\d+)\s*(?:TB|ترابایت)", RegexOptions.IgnoreCase);
        if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var tb))
            product.StorageGb = tb * 1024;

        if (Regex.IsMatch(title, @"Europe|اروپا|EU|Region\s*2", RegexOptions.IgnoreCase))
            product.Region = "Europe";
        else if (Regex.IsMatch(title, @"USA|آمریکا|Region\s*1", RegexOptions.IgnoreCase))
            product.Region = "USA";

        var modelMatch = Regex.Match(title, @"(CFI-\d{4}[A-Z]?)", RegexOptions.IgnoreCase);
        if (modelMatch.Success)
            product.ModelNumber = modelMatch.Groups[1].Value;
    }

    private void ExtractGoldCoinAttributes(SnappShopReferenceProduct product, string title)
    {
        if (Regex.IsMatch(title, @"شمش|Bar|Bullion", RegexOptions.IgnoreCase))
            product.AssetKind = "Bar";
        else if (Regex.IsMatch(title, @"آب\s*شده|Melted", RegexOptions.IgnoreCase))
            product.AssetKind = "MeltedGold";
        else
            product.AssetKind = "Coin";

        if (Regex.IsMatch(title, @"تمام\s*سکه|Full", RegexOptions.IgnoreCase))
            product.CoinType = "Full";
        else if (Regex.IsMatch(title, @"نیم\s*سکه|Half", RegexOptions.IgnoreCase))
            product.CoinType = "Half";
        else if (Regex.IsMatch(title, @"ربع\s*سکه|Quarter", RegexOptions.IgnoreCase))
            product.CoinType = "Quarter";

        if (Regex.IsMatch(title, @"طرح\s*قدیم|Old", RegexOptions.IgnoreCase))
            product.Design = "Old";
        else if (Regex.IsMatch(title, @"طرح\s*جدید|New|امامی", RegexOptions.IgnoreCase))
            product.Design = "New";

        if (Regex.IsMatch(title, @"بهار\s*آزادی|Bahar", RegexOptions.IgnoreCase))
            product.Issuer = "BaharAzadi";
        else if (Regex.IsMatch(title, @"پارسیان|Parsian", RegexOptions.IgnoreCase))
            product.Issuer = "Parsian";
    }

    private void ExtractExternalHddAttributes(SnappShopReferenceProduct product, string title)
    {
        product.DriveType = Regex.IsMatch(title, @"\bSSD\b", RegexOptions.IgnoreCase) ? "SSD" : "HDD";

        var tbMatch = Regex.Match(title, @"(\d+)\s*(?:TB|ترابایت)", RegexOptions.IgnoreCase);
        if (tbMatch.Success && double.TryParse(tbMatch.Groups[1].Value, out var tb))
        {
            product.CapacityTb = tb;
            product.CapacityGb = (int)(tb * 1024);
        }
        else
        {
            var gbMatch = Regex.Match(title, @"(\d{3,4})\s*(?:GB|گیگابایت)", RegexOptions.IgnoreCase);
            if (gbMatch.Success && int.TryParse(gbMatch.Groups[1].Value, out var gb))
            {
                product.CapacityGb = gb;
                product.CapacityTb = gb / 1024.0;
            }
        }

        if (Regex.IsMatch(title, @"USB\s*3\.2|USB-C|Type-C", RegexOptions.IgnoreCase))
            product.UsbInterface = "USB 3.2";
        else if (Regex.IsMatch(title, @"USB\s*3", RegexOptions.IgnoreCase))
            product.UsbInterface = "USB 3.0";
    }

    private void ExtractChargerAttributes(SnappShopReferenceProduct product, string title)
    {
        if (Regex.IsMatch(title, @"Car|فندکی|خودرو", RegexOptions.IgnoreCase))
            product.ChargerKind = "CarCharger";
        else if (Regex.IsMatch(title, @"Wireless|بی\s*سیم", RegexOptions.IgnoreCase))
            product.ChargerKind = "WirelessCharger";
        else
            product.ChargerKind = "WallCharger";

        product.IsGaN = Regex.IsMatch(title, @"GaN", RegexOptions.IgnoreCase);

        var powerMatch = Regex.Match(title, @"(\d{2,3})\s*(?:W|وات)", RegexOptions.IgnoreCase);
        if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            product.PowerWatt = power;
    }

    private void ExtractCableAttributes(SnappShopReferenceProduct product, string title)
    {
        product.CableKind = Regex.IsMatch(title, @"Data|دیتا", RegexOptions.IgnoreCase) ? "DataCable" : "ChargingCable";

        if (Regex.IsMatch(title, @"Lightning|لایتنینگ", RegexOptions.IgnoreCase))
            product.ConnectorEnd = "Lightning";
        else if (Regex.IsMatch(title, @"Type-C|USB-C|تایپ\s*سی", RegexOptions.IgnoreCase))
            product.ConnectorEnd = "USB-C";
        else if (Regex.IsMatch(title, @"Micro|میکرو", RegexOptions.IgnoreCase))
            product.ConnectorEnd = "MicroUSB";

        var lengthMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:m|متر)", RegexOptions.IgnoreCase);
        if (lengthMatch.Success && double.TryParse(lengthMatch.Groups[1].Value, out var length))
            product.LengthM = length;
    }

    private void ExtractSpeakerAttributes(SnappShopReferenceProduct product, string title)
    {
        if (Regex.IsMatch(title, @"Soundbar|ساندبار", RegexOptions.IgnoreCase))
            product.SpeakerKind = "Soundbar";
        else if (Regex.IsMatch(title, @"Party|پارتی", RegexOptions.IgnoreCase))
            product.SpeakerKind = "PartyBox";
        else
            product.SpeakerKind = "PortableSpeaker";

        var powerMatch = Regex.Match(title, @"(\d{1,3})\s*(?:W|وات)", RegexOptions.IgnoreCase);
        if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            product.PowerWatt = power;

        if (Regex.IsMatch(title, @"Bluetooth|بلوتوث", RegexOptions.IgnoreCase))
            product.ConnectionType = "Bluetooth";
    }

    private void ExtractKeyboardMouseAttributes(SnappShopReferenceProduct product, string title)
    {
        if (Regex.IsMatch(title, @"Mouse|موس|ماوس", RegexOptions.IgnoreCase))
            product.InputDeviceKind = "Mouse";
        else if (Regex.IsMatch(title, @"Combo|ست|کیبورد\s*و\s*موس", RegexOptions.IgnoreCase))
            product.InputDeviceKind = "Combo";
        else
            product.InputDeviceKind = "Keyboard";

        if (Regex.IsMatch(title, @"Wireless|بی\s*سیم|2\.4\s*GHz", RegexOptions.IgnoreCase))
            product.ConnectionType = "Wireless";
        else if (Regex.IsMatch(title, @"Bluetooth|بلوتوث", RegexOptions.IgnoreCase))
            product.ConnectionType = "Bluetooth";
        else
            product.ConnectionType = "Wired";

        product.IsMechanical = Regex.IsMatch(title, @"Mechanical|مکانیکال", RegexOptions.IgnoreCase);

        var dpiMatch = Regex.Match(title, @"(\d{4,5})\s*DPI", RegexOptions.IgnoreCase);
        if (dpiMatch.Success && int.TryParse(dpiMatch.Groups[1].Value, out var dpi))
            product.MaxDPI = dpi;
    }

    private void ExtractCameraAttributes(SnappShopReferenceProduct product, string title)
    {
        if (Regex.IsMatch(title, @"DSLR", RegexOptions.IgnoreCase))
            product.CameraKind = "DSLR";
        else if (Regex.IsMatch(title, @"Mirrorless|بدون\s*آینه", RegexOptions.IgnoreCase))
            product.CameraKind = "Mirrorless";
        else if (Regex.IsMatch(title, @"Action|اکشن|GoPro", RegexOptions.IgnoreCase))
            product.CameraKind = "ActionCam";
        else
            product.CameraKind = "Compact";

        var mpMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:MP|مگاپیکسل)", RegexOptions.IgnoreCase);
        if (mpMatch.Success && double.TryParse(mpMatch.Groups[1].Value, out var mp))
            product.Megapixels = mp;

        product.BodyOnly = Regex.IsMatch(title, @"Body\s*Only|بدون\s*لنز|بادی", RegexOptions.IgnoreCase);
    }

    private void ExtractCaseGlassAttributes(SnappShopReferenceProduct product, string title)
    {
        product.AccessoryKind = Regex.IsMatch(title, @"Glass|گلس|محافظ\s*صفحه", RegexOptions.IgnoreCase) ? "Glass" : "Case";

        if (Regex.IsMatch(title, @"Silicone|سیلیکون", RegexOptions.IgnoreCase))
            product.Material = "Silicone";
        else if (Regex.IsMatch(title, @"Leather|چرم", RegexOptions.IgnoreCase))
            product.Material = "Leather";
        else if (Regex.IsMatch(title, @"TPU", RegexOptions.IgnoreCase))
            product.Material = "TPU";

        var deviceMatch = Regex.Match(title, @"(?:برای|for|مناسب)\s+(.+?)(?:\s*-|$)", RegexOptions.IgnoreCase);
        if (deviceMatch.Success)
            product.CompatibleModel = deviceMatch.Groups[1].Value.Trim();
    }

    #endregion

    #region Helper Methods

    private (int? storage, int? ram) ExtractStorageAndRam(string title)
    {
        int? storage = null;
        int? ram = null;

        // Combined pattern: "128GB / 8GB RAM"
        var combinedMatch = Regex.Match(title, @"(\d+)\s*(?:GB|گیگابایت|گیگ)(?:\s+(?:و|and|/)\s+|\s*/\s*)(?:RAM|رم)?\s*(\d+)", RegexOptions.IgnoreCase);
        if (combinedMatch.Success)
        {
            if (int.TryParse(combinedMatch.Groups[1].Value, out var st) && st is >= 8 and <= 2048)
                storage = st;
            if (int.TryParse(combinedMatch.Groups[2].Value, out var r) && r is >= 1 and <= 64)
                ram = r;
        }

        // Explicit storage
        if (storage == null)
        {
            var storageMatch = Regex.Match(title, @"(?:Storage|ظرفیت|حافظه)\s*[:]*\s*(\d+)\s*(?:GB|گیگابایت|گیگ)", RegexOptions.IgnoreCase);
            if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var s) && s is >= 8 and <= 2048)
                storage = s;
        }

        // Explicit RAM
        if (ram == null)
        {
            var ramMatch = Regex.Match(title, @"(?:RAM|رم)\s*[:]*\s*(\d+)|(\d+)\s*(?:GB|گیگابایت|گیگ)\s*(?:RAM|رم)", RegexOptions.IgnoreCase);
            if (ramMatch.Success)
            {
                var val = ramMatch.Groups[1].Success ? ramMatch.Groups[1].Value : ramMatch.Groups[2].Value;
                if (int.TryParse(val, out var r) && r is >= 1 and <= 64)
                    ram = r;
            }
        }

        // Heuristic: standalone GB values
        if (storage == null || ram == null)
        {
            var gbMatches = Regex.Matches(title, @"(\d+)\s*(?:GB|گیگابایت|گیگ)", RegexOptions.IgnoreCase);
            var values = gbMatches.Select(m => int.TryParse(m.Groups[1].Value, out var v) ? v : 0)
                .Where(v => v > 0).OrderByDescending(v => v).ToList();

            if (values.Count >= 2)
            {
                if (storage == null && values[0] is >= 32 and <= 2048) storage = values[0];
                if (ram == null && values[1] is >= 1 and <= 64) ram = values[1];
            }
            else if (values.Count == 1)
            {
                if (values[0] >= 64 && storage == null) storage = values[0];
                else if (values[0] <= 32 && ram == null) ram = values[0];
            }
        }

        return (storage, ram);
    }

    private string DetectCategory(string title, string? snappShopCategory)
    {
        if (!string.IsNullOrEmpty(snappShopCategory))
        {
            foreach (var (key, code) in _categoryMappings)
            {
                if (snappShopCategory.Contains(key, StringComparison.OrdinalIgnoreCase))
                    return code;
            }
        }

        var categoryKeywords = new Dictionary<string, string[]>
        {
            ["Mobile"] = new[] { "گوشی", "موبایل", "mobile", "phone", "آیفون", "iphone", "galaxy" },
            ["Laptop"] = new[] { "لپ تاپ", "لپتاپ", "laptop", "notebook", "مک بوک" },
            ["Tablet"] = new[] { "تبلت", "tablet", "ipad", "آیپد" },
            ["Smartwatch"] = new[] { "ساعت هوشمند", "smartwatch", "watch", "مچ بند", "اپل واچ" },
            ["Headphone"] = new[] { "هدفون", "هدست", "headphone", "ایرپاد", "airpods", "buds", "هندزفری" },
            ["PowerBank"] = new[] { "پاوربانک", "powerbank", "شارژر همراه" },
            ["Console"] = new[] { "کنسول", "playstation", "ps5", "ps4", "xbox" },
            ["ExternalHDD"] = new[] { "هارد اکسترنال", "external hdd", "external ssd" },
            ["Charger"] = new[] { "شارژر", "charger", "آداپتور" },
            ["Cable"] = new[] { "کابل", "cable" },
            ["Speaker"] = new[] { "اسپیکر", "بلندگو", "speaker" },
            ["Keyboard"] = new[] { "کیبورد", "keyboard" },
            ["Mouse"] = new[] { "موس", "ماوس", "mouse" },
            ["Camera"] = new[] { "دوربین", "camera" },
            ["GoldCoin"] = new[] { "سکه", "طلا", "gold", "شمش" },
            ["Case"] = new[] { "قاب", "کاور", "case", "cover" },
            ["Glass"] = new[] { "گلس", "محافظ صفحه", "glass", "screen protector" },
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
            ("HP", new[] { "hp", "اچ پی" }),
            ("Dell", new[] { "dell", "دل" }),
            ("Acer", new[] { "acer", "ایسر" }),
            ("MSI", new[] { "msi", "ام اس آی" }),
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

        if (_brandMappings.TryGetValue(brand, out var code))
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
            "headphone" => ExtractHeadphoneModel(cleanTitle),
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
            @"((?:Mi|Poco)\s*\w+\s*\d*)",
            @"(Note\s*\d+(?:\s*(?:Pro|4G|5G))?)",  // Realme Note 50, Note 60, etc.
            @"([CN]\d+(?:\s*(?:Pro|4G|5G))?)",  // Realme C61, C75, N55, etc.
            @"(GT\s*\d*\s*(?:Neo|Master|Pro)?)",  // Realme GT series
            @"(Narzo\s*\d+(?:\s*(?:Pro|5G))?)",  // Realme Narzo series
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(normalizedTitle, pattern, RegexOptions.IgnoreCase);
            if (match.Success) return match.Value.Trim();
        }
        return null;
    }

    private string? ExtractLaptopModel(string title)
    {
        var match = Regex.Match(title, @"(Vivobook|ZenBook|ROG|ThinkPad|IdeaPad|MacBook|Pavilion|EliteBook)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private string? ExtractConsoleModel(string title)
    {
        var match = Regex.Match(title, @"(PlayStation\s*\d+|PS\d+|Xbox\s*(?:Series\s*[XS]|One)|Nintendo\s*Switch)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private string? ExtractHeadphoneModel(string title)
    {
        var patterns = new[]
        {
            @"(Galaxy\s*Buds\s*\d*\s*(?:Pro|FE)?)",  // Samsung Galaxy Buds, Buds 2, Buds 3, Buds Pro, Buds FE
            @"(AirPods\s*(?:Pro\s*\d*|Max|\d)?)",     // Apple AirPods, AirPods Pro, AirPods Max, AirPods 3/4
            @"(WH-\d{4}[A-Z]*\d*)",                   // Sony WH-1000XM5
            @"(WF-\d{4}[A-Z]*\d*)",                   // Sony WF-1000XM5
            @"(FreeBuds\s*(?:Pro\s*\d*|\d+)?)",       // Huawei FreeBuds
            @"(Buds\s*\d*\s*(?:Pro|Plus|Live|FE)?)",  // Generic Buds patterns
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
            if (match.Success) return match.Value.Trim();
        }
        return null;
    }

    private string? ExtractPartNumber(string title, string category)
    {
        var patterns = category.ToLowerInvariant() switch
        {
            "mobile" => new[] { @"\b(SM-[A-Z]\d{3}[A-Z]?)\b" },
            "laptop" => new[] { @"\b([A-Z]\d{3}[A-Z]{2}-[A-Z0-9]+)\b" },
            "console" => new[] { @"\b(CFI-\d{4}[A-Z]?)\b" },
            _ => new[] { @"\b([A-Z]{2,3}[-]?\d{3,5}[A-Z]?)\b" }
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
            if (match.Success) return match.Groups[1].Value;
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
            ["black"] = "Black", ["white"] = "White", ["blue"] = "Blue", ["green"] = "Green",
            ["red"] = "Red", ["gold"] = "Gold", ["silver"] = "Silver", ["purple"] = "Purple",
            ["midnight"] = "Midnight", ["starlight"] = "Starlight", ["graphite"] = "Graphite",
        };

        foreach (var (pattern, color) in colorPatterns.OrderByDescending(c => c.Key.Length))
        {
            if (title.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                return color;
        }
        return null;
    }

    private string? NormalizeColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color)) return null;
        return ExtractColor(color) ?? color.Trim();
    }

    private string NormalizeRegion(string region) => region.ToLowerInvariant() switch
    {
        "ویتنام" => "Vietnam",
        "چین" => "China",
        "هند" => "India",
        _ => region
    };

    private int CalculateConfidence(SnappShopReferenceProduct product)
    {
        int confidence = 0;

        if (!string.IsNullOrEmpty(product.BrandCode)) confidence += 20;
        if (!string.IsNullOrEmpty(product.Model)) confidence += 20;
        if (!string.IsNullOrEmpty(product.PartNumber)) confidence += 25;
        if (!string.IsNullOrEmpty(product.Color)) confidence += 10;
        if (product.StorageGb.HasValue) confidence += 10;
        if (product.RamGb.HasValue) confidence += 5;
        if (!string.IsNullOrEmpty(product.Network)) confidence += 5;
        if (product.CapacityMah.HasValue) confidence += 10;

        return Math.Min(100, confidence);
    }

    private CategoryConfidence DetermineConfidenceLevel(SnappShopReferenceProduct product)
    {
        if (product.ExtractionConfidence >= 70 && !string.IsNullOrEmpty(product.BrandCode) && !string.IsNullOrEmpty(product.Model))
            return CategoryConfidence.High;
        if (product.ExtractionConfidence >= 40 && !string.IsNullOrEmpty(product.BrandCode))
            return CategoryConfidence.Medium;
        return CategoryConfidence.Low;
    }

    private static Dictionary<string, string> BuildBrandMappings() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["سامسونگ"] = "samsung", ["اپل"] = "apple", ["شیائومی"] = "xiaomi",
        ["هواوی"] = "huawei", ["آنر"] = "honor", ["سونی"] = "sony",
        ["ایسوس"] = "asus", ["لنوو"] = "lenovo", ["نوکیا"] = "nokia",
        ["انکر"] = "anker", ["ریمکس"] = "remax", ["بیسوس"] = "baseus",
        ["جی بی ال"] = "jbl", ["وسترن دیجیتال"] = "wd", ["سیگیت"] = "seagate",
        ["Samsung"] = "samsung", ["Apple"] = "apple", ["Xiaomi"] = "xiaomi",
        ["Huawei"] = "huawei", ["Honor"] = "honor", ["Sony"] = "sony",
    };

    private static Dictionary<string, string> BuildCategoryMappings() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["گوشی موبایل"] = "Mobile", ["لپ تاپ"] = "Laptop", ["تبلت"] = "Tablet",
        ["ساعت هوشمند"] = "Smartwatch", ["هدفون"] = "Headphone", ["پاوربانک"] = "PowerBank",
        ["کنسول"] = "Console", ["هارد"] = "ExternalHDD", ["شارژر"] = "Charger",
        ["کابل"] = "Cable", ["اسپیکر"] = "Speaker", ["کیبورد"] = "Keyboard",
        ["موس"] = "Mouse", ["دوربین"] = "Camera", ["سکه"] = "GoldCoin",
    };

    #endregion
}

/// <summary>
/// Converts SnappShopReferenceProduct to BaseFeaturePack for matching.
/// </summary>
public static class SnappShopFeaturePackConverter
{
    public static BaseFeaturePack? ToFeaturePack(SnappShopReferenceProduct product)
    {
        if (!FeaturePackFactory.IsSupported(product.CategoryCode))
            return null;

        var pack = FeaturePackFactory.Create(product.CategoryCode);

        // Common fields
        pack.Url = product.Url;
        pack.BrandCode = product.BrandCode;
        pack.BrandFa = product.Brand ?? string.Empty;
        pack.Model = product.Model ?? string.Empty;
        pack.PartNumber = product.PartNumber;
        pack.Color = product.Color;
        pack.TitleFa = product.TitleFa;
        pack.TitleEn = product.TitleEn ?? string.Empty;
        pack.CategoryCode = product.CategoryCode;

        // Category-specific fields
        switch (pack)
        {
            case MobileFeaturePack mobile:
                mobile.StorageGb = product.StorageGb;
                mobile.RamGb = product.RamGb;
                mobile.Network = product.Network;
                mobile.SimCount = product.SimCount;
                mobile.Region = product.Region;
                break;
            case LaptopFeaturePack laptop:
                laptop.RamGb = product.RamGb;
                laptop.StorageGb = product.StorageGb;
                laptop.StorageType = product.StorageType;
                laptop.Cpu = product.Cpu;
                laptop.Gpu = product.Gpu;
                laptop.ScreenSizeInch = product.ScreenSizeInch;
                break;
            case TabletFeaturePack tablet:
                tablet.StorageGb = product.StorageGb;
                tablet.RamGb = product.RamGb;
                tablet.Network = product.Network;
                tablet.DeviceKind = product.DeviceKind;
                break;
            case SmartwatchFeaturePack smartwatch:
                smartwatch.CaseSizeMm = product.CaseSizeMm;
                smartwatch.WearableKind = product.WearableKind;
                smartwatch.Connectivity = product.Connectivity;
                break;
            case HeadphoneFeaturePack headphone:
                // Only set if not null to preserve defaults
                if (!string.IsNullOrEmpty(product.AudioDeviceKind))
                    headphone.AudioDeviceKind = product.AudioDeviceKind;
                if (!string.IsNullOrEmpty(product.ConnectionType))
                    headphone.ConnectionType = product.ConnectionType;
                if (product.HasANC.HasValue)
                    headphone.HasANC = product.HasANC.Value;
                break;
            case PowerBankFeaturePack powerbank:
                powerbank.CapacityMah = product.CapacityMah;
                powerbank.MaxOutputWatt = product.MaxOutputWatt;
                powerbank.ChargingMode = product.ChargingMode;
                break;
            case ConsoleFeaturePack console:
                console.ConsoleModelFamily = product.ConsoleModelFamily;
                console.Edition = product.Edition;
                console.StorageGb = product.StorageGb;
                console.Region = product.Region;
                console.ModelNumber = product.ModelNumber;
                break;
            case GoldCoinFeaturePack goldcoin:
                goldcoin.AssetKind = product.AssetKind;
                goldcoin.CoinType = product.CoinType;
                goldcoin.Design = product.Design;
                goldcoin.Issuer = product.Issuer;
                goldcoin.WeightGram = product.WeightGram;
                goldcoin.Purity = product.Purity;
                break;
            case ExternalHddFeaturePack hdd:
                hdd.DriveType = product.DriveType;
                hdd.CapacityGb = product.CapacityGb;
                hdd.CapacityTb = product.CapacityTb;
                hdd.UsbInterface = product.UsbInterface;
                break;
        }

        return pack;
    }
}
