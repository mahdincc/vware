using System.Text.Json;
using System.Text.RegularExpressions;
using VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Core.AI.Indexing;

/// <summary>
/// Represents a supplier product with extracted features for matching.
/// Mirrors SnappShopReferenceProduct field structure for consistent matching.
/// </summary>
public class SupplierProduct
{
    /// <summary>Supplier name (e.g., "Mobile140", "Farnaa").</summary>
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>Product URL on supplier site.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Original Persian title.</summary>
    public string TitleFa { get; set; } = string.Empty;

    /// <summary>English title if available.</summary>
    public string? TitleEn { get; set; }

    /// <summary>Extracted brand name.</summary>
    public string? Brand { get; set; }

    /// <summary>Normalized brand code.</summary>
    public string BrandCode { get; set; } = string.Empty;

    /// <summary>Extracted model name.</summary>
    public string? Model { get; set; }

    /// <summary>Part number/SKU if available.</summary>
    public string? PartNumber { get; set; }

    /// <summary>Product color/variant.</summary>
    public string? Color { get; set; }

    /// <summary>Assigned category code.</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Price in Tomans.</summary>
    public long? Price { get; set; }

    /// <summary>Discounted price if any.</summary>
    public long? PriceWithDiscount { get; set; }

    /// <summary>Stock status.</summary>
    public string? Status { get; set; }

    /// <summary>Warranty info.</summary>
    public string? Warranty { get; set; }

    /// <summary>Feature pack with extracted attributes.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public BaseFeaturePack? FeaturePack { get; set; }

    /// <summary>Extraction confidence (0-100).</summary>
    public int ExtractionConfidence { get; set; }

    /// <summary>Extraction warnings.</summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>When the product was indexed.</summary>
    public DateTime IndexedAt { get; set; } = DateTime.UtcNow;

    #region Category-Specific Attributes (Mobile/Tablet)

    /// <summary>Storage capacity in GB.</summary>
    public int? StorageGb { get; set; }

    /// <summary>RAM in GB.</summary>
    public int? RamGb { get; set; }

    /// <summary>Network type (4G/5G).</summary>
    public string? Network { get; set; }

    /// <summary>SIM count (Single/Dual).</summary>
    public string? SimCount { get; set; }

    /// <summary>Region (Global, Vietnam, etc.).</summary>
    public string? Region { get; set; }

    /// <summary>Device kind for tablets (Tablet/EReader).</summary>
    public string? DeviceKind { get; set; }

    #endregion

    #region Category-Specific Attributes (Laptop)

    /// <summary>CPU model.</summary>
    public string? Cpu { get; set; }

    /// <summary>GPU model.</summary>
    public string? Gpu { get; set; }

    /// <summary>Storage type (SSD/HDD/NVMe).</summary>
    public string? StorageType { get; set; }

    /// <summary>RAM type (DDR4/DDR5/LPDDR).</summary>
    public string? RamType { get; set; }

    /// <summary>Screen size in inches.</summary>
    public double? ScreenSizeInch { get; set; }

    /// <summary>Panel type (IPS/OLED/TN).</summary>
    public string? PanelType { get; set; }

    #endregion

    #region Category-Specific Attributes (Smartwatch)

    /// <summary>Case size in mm.</summary>
    public int? CaseSizeMm { get; set; }

    /// <summary>Wearable kind (Smartwatch/FitnessBand).</summary>
    public string? WearableKind { get; set; }

    /// <summary>Connectivity (Bluetooth/GPS/LTE).</summary>
    public string? Connectivity { get; set; }

    #endregion

    #region Category-Specific Attributes (Headphone)

    /// <summary>Audio device kind (TWS/OverEar/Neckband).</summary>
    public string? AudioDeviceKind { get; set; }

    /// <summary>Connection type (Bluetooth/Wired).</summary>
    public string? ConnectionType { get; set; }

    /// <summary>Has active noise cancellation.</summary>
    public bool? HasANC { get; set; }

    #endregion

    #region Category-Specific Attributes (PowerBank)

    /// <summary>Battery capacity in mAh.</summary>
    public int? CapacityMah { get; set; }

    /// <summary>Maximum output power in watts.</summary>
    public int? MaxOutputWatt { get; set; }

    /// <summary>Charging mode (WiredOnly/WirelessQi/MagSafe).</summary>
    public string? ChargingMode { get; set; }

    #endregion

    #region Category-Specific Attributes (Console)

    /// <summary>Console model family (PS5/PS5 Slim/Xbox Series X).</summary>
    public string? ConsoleModelFamily { get; set; }

    /// <summary>Edition (Digital/Disc).</summary>
    public string? Edition { get; set; }

    /// <summary>Model number (CFI-2016A, etc.).</summary>
    public string? ModelNumber { get; set; }

    #endregion

    #region Category-Specific Attributes (GoldCoin)

    /// <summary>Asset kind (Coin/Bar/MeltedGold).</summary>
    public string? AssetKind { get; set; }

    /// <summary>Coin type (Full/Half/Quarter).</summary>
    public string? CoinType { get; set; }

    /// <summary>Design (Old/New).</summary>
    public string? Design { get; set; }

    /// <summary>Issuer (BaharAzadi/Parsian).</summary>
    public string? Issuer { get; set; }

    /// <summary>Weight in grams.</summary>
    public double? WeightGram { get; set; }

    /// <summary>Purity (18/21/24).</summary>
    public int? Purity { get; set; }

    #endregion

    #region Category-Specific Attributes (ExternalHDD)

    /// <summary>Drive type (HDD/SSD).</summary>
    public string? DriveType { get; set; }

    /// <summary>Capacity in GB.</summary>
    public int? CapacityGb { get; set; }

    /// <summary>Capacity in TB.</summary>
    public double? CapacityTb { get; set; }

    /// <summary>USB interface (USB 3.0/USB 3.2).</summary>
    public string? UsbInterface { get; set; }

    #endregion

    #region Category-Specific Attributes (Charger)

    /// <summary>Charger kind (WallCharger/CarCharger/WirelessCharger).</summary>
    public string? ChargerKind { get; set; }

    /// <summary>Power output in watts.</summary>
    public int? PowerWatt { get; set; }

    /// <summary>Number of ports.</summary>
    public int? PortCount { get; set; }

    /// <summary>Is GaN charger.</summary>
    public bool? IsGaN { get; set; }

    #endregion

    #region Category-Specific Attributes (Cable)

    /// <summary>Cable kind (ChargingCable/DataCable).</summary>
    public string? CableKind { get; set; }

    /// <summary>End connector (Lightning/USB-C/MicroUSB).</summary>
    public string? ConnectorEnd { get; set; }

    /// <summary>Source connector (USB-A/USB-C).</summary>
    public string? ConnectorSource { get; set; }

    /// <summary>Length in meters.</summary>
    public double? LengthM { get; set; }

    #endregion

    #region Category-Specific Attributes (Speaker)

    /// <summary>Speaker kind (PortableSpeaker/Soundbar/PartyBox).</summary>
    public string? SpeakerKind { get; set; }

    #endregion

    #region Category-Specific Attributes (KeyboardMouse)

    /// <summary>Input device kind (Keyboard/Mouse/Combo).</summary>
    public string? InputDeviceKind { get; set; }

    /// <summary>Is mechanical keyboard.</summary>
    public bool? IsMechanical { get; set; }

    /// <summary>Maximum DPI for mouse.</summary>
    public int? MaxDPI { get; set; }

    #endregion

    #region Category-Specific Attributes (Camera)

    /// <summary>Camera kind (DSLR/Mirrorless/ActionCam).</summary>
    public string? CameraKind { get; set; }

    /// <summary>Megapixels.</summary>
    public double? Megapixels { get; set; }

    /// <summary>Is body only (no lens).</summary>
    public bool? BodyOnly { get; set; }

    #endregion

    #region Category-Specific Attributes (CaseGlass)

    /// <summary>Accessory kind (Case/Glass).</summary>
    public string? AccessoryKind { get; set; }

    /// <summary>Material (Silicone/Leather/TPU).</summary>
    public string? Material { get; set; }

    /// <summary>Compatible device model.</summary>
    public string? CompatibleModel { get; set; }

    #endregion
}

/// <summary>
/// Result of matching a supplier product to reference products.
/// </summary>
public class SupplierMatchResult
{
    public SupplierProduct SupplierProduct { get; set; } = null!;
    public MatchResult? BestMatch { get; set; }
    public List<MatchResult> AllMatches { get; set; } = new();
    public bool HasConfidentMatch => BestMatch?.IsConfidentMatch == true;
    public bool HasProbableMatch => BestMatch?.IsProbableMatch == true;
}

/// <summary>
/// Indexes supplier products and extracts features for matching against Digikala reference.
/// </summary>
public class SupplierProductIndexer
{
    private readonly ProductMatcher? _matcher;
    private readonly Dictionary<string, string> _brandMappings;
    private readonly Dictionary<string, string> _categoryKeywords;

    public SupplierProductIndexer(ProductMatcher? matcher = null)
    {
        _matcher = matcher;
        _brandMappings = BuildBrandMappings();
        _categoryKeywords = BuildCategoryKeywords();
    }

    /// <summary>
    /// Extracts features from a NormalizedOffer.
    /// </summary>
    public SupplierProduct ExtractFromOffer(NormalizedOffer offer)
    {
        var product = new SupplierProduct
        {
            SupplierName = offer.SourceShop.ToString(),
            Url = offer.SourceUrl ?? string.Empty,
            TitleFa = offer.Title ?? string.Empty,
            Brand = offer.Brand,
            Color = offer.VariantAttributes?.GetValueOrDefault("Color"),
            Warranty = offer.VariantAttributes?.GetValueOrDefault("Warranty"),
            Price = offer.Price.HasValue ? (long)offer.Price.Value : null,
            PriceWithDiscount = offer.PriceWithDiscount.HasValue ? (long)offer.PriceWithDiscount.Value : null,
            Status = offer.StockStatus,
        };

        ExtractFeatures(product);
        return product;
    }

    /// <summary>
    /// Extracts features from a ProductShopViewModel-like object.
    /// </summary>
    public SupplierProduct ExtractFromViewModel(
        string supplierName,
        string url,
        string name,
        string? enName,
        string? brand,
        string? category,
        string? color,
        string? partNumber,
        long? price,
        long? priceWithDiscount,
        string? status,
        string? warranty)
    {
        var product = new SupplierProduct
        {
            SupplierName = supplierName,
            Url = url,
            TitleFa = name,
            TitleEn = enName,
            Brand = brand,
            Color = color,
            PartNumber = partNumber,
            Price = price,
            PriceWithDiscount = priceWithDiscount,
            Status = status,
            Warranty = warranty,
        };

        // Use provided category or detect from title
        if (!string.IsNullOrEmpty(category))
        {
            product.CategoryCode = NormalizeCategoryCode(category);
        }

        ExtractFeatures(product);
        return product;
    }

    /// <summary>
    /// Extracts features from raw title and optional metadata.
    /// </summary>
    public SupplierProduct ExtractFromTitle(
        string supplierName,
        string url,
        string title,
        string? category = null)
    {
        var product = new SupplierProduct
        {
            SupplierName = supplierName,
            Url = url,
            TitleFa = title,
        };

        if (!string.IsNullOrEmpty(category))
        {
            product.CategoryCode = NormalizeCategoryCode(category);
        }

        ExtractFeatures(product);
        return product;
    }

    /// <summary>
    /// Matches a supplier product against the reference index.
    /// </summary>
    public SupplierMatchResult Match(SupplierProduct product)
    {
        var result = new SupplierMatchResult { SupplierProduct = product };

        if (_matcher == null || product.FeaturePack == null)
        {
            return result;
        }

        result.AllMatches = _matcher.FindAllMatches(product.FeaturePack, 5);
        result.BestMatch = result.AllMatches.FirstOrDefault();

        return result;
    }

    /// <summary>
    /// Extracts and matches in one step.
    /// </summary>
    public SupplierMatchResult ExtractAndMatch(NormalizedOffer offer)
    {
        var product = ExtractFromOffer(offer);
        return Match(product);
    }

    private void ExtractFeatures(SupplierProduct product)
    {
        var combinedTitle = $"{product.TitleEn} {product.TitleFa}".Trim();

        // Detect category if not set
        if (string.IsNullOrEmpty(product.CategoryCode))
        {
            product.CategoryCode = DetectCategory(combinedTitle);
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

        // Create feature pack if category is supported
        if (FeaturePackFactory.IsSupported(product.CategoryCode))
        {
            try
            {
                product.FeaturePack = CreateFeaturePack(product, combinedTitle);
                // Copy extracted attributes from FeaturePack back to product
                CopyFeaturePackToProduct(product.FeaturePack, product);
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

    /// <summary>
    /// Copies extracted attributes from a FeaturePack back to the SupplierProduct.
    /// This ensures the product has the same attributes for JSON serialization.
    /// </summary>
    private void CopyFeaturePackToProduct(BaseFeaturePack pack, SupplierProduct product)
    {
        switch (pack)
        {
            case MobileFeaturePack mobile:
                product.StorageGb = mobile.StorageGb;
                product.RamGb = mobile.RamGb;
                product.Network = mobile.Network;
                product.SimCount = mobile.SimCount;
                product.Region = mobile.Region;
                break;
            case LaptopFeaturePack laptop:
                product.RamGb = laptop.RamGb;
                product.StorageGb = laptop.StorageGb;
                product.StorageType = laptop.StorageType;
                product.RamType = laptop.RamType;
                product.Cpu = laptop.Cpu;
                product.Gpu = laptop.Gpu;
                product.ScreenSizeInch = laptop.ScreenSizeInch;
                product.PanelType = laptop.PanelType;
                break;
            case TabletFeaturePack tablet:
                product.StorageGb = tablet.StorageGb;
                product.RamGb = tablet.RamGb;
                product.Network = tablet.Network;
                product.DeviceKind = tablet.DeviceKind;
                product.ScreenSizeInch = tablet.ScreenSizeInch;
                break;
            case SmartwatchFeaturePack smartwatch:
                product.CaseSizeMm = smartwatch.CaseSizeMm;
                product.WearableKind = smartwatch.WearableKind;
                product.Connectivity = smartwatch.Connectivity;
                break;
            case HeadphoneFeaturePack headphone:
                product.AudioDeviceKind = headphone.AudioDeviceKind;
                product.ConnectionType = headphone.ConnectionType;
                product.HasANC = headphone.HasANC;
                break;
            case PowerBankFeaturePack powerbank:
                product.CapacityMah = powerbank.CapacityMah;
                product.MaxOutputWatt = powerbank.MaxOutputWatt;
                product.ChargingMode = powerbank.ChargingMode;
                break;
            case ConsoleFeaturePack console:
                product.ConsoleModelFamily = console.ConsoleModelFamily;
                product.Edition = console.Edition;
                product.StorageGb = console.StorageGb;
                product.Region = console.Region;
                product.ModelNumber = console.ModelNumber;
                break;
            case GoldCoinFeaturePack goldcoin:
                product.AssetKind = goldcoin.AssetKind;
                product.CoinType = goldcoin.CoinType;
                product.Design = goldcoin.Design;
                product.Issuer = goldcoin.Issuer;
                product.WeightGram = goldcoin.WeightGram;
                product.Purity = goldcoin.Purity;
                break;
            case ExternalHddFeaturePack externalhdd:
                product.DriveType = externalhdd.DriveType;
                product.CapacityGb = externalhdd.CapacityGb;
                product.CapacityTb = externalhdd.CapacityTb;
                product.UsbInterface = externalhdd.UsbInterface;
                break;
            case ChargerFeaturePack charger:
                product.ChargerKind = charger.ChargerKind;
                product.PowerWatt = charger.PowerWatt;
                product.PortCount = charger.PortCount;
                product.IsGaN = charger.IsGaN;
                break;
            case CableFeaturePack cable:
                product.CableKind = cable.CableKind;
                product.ConnectorEnd = cable.ConnectorEnd;
                product.ConnectorSource = cable.ConnectorSource;
                product.LengthM = cable.LengthM;
                break;
            case SpeakerFeaturePack speaker:
                product.SpeakerKind = speaker.SpeakerKind;
                product.PowerWatt = speaker.PowerWatt;
                product.ConnectionType = speaker.ConnectionType;
                break;
            case KeyboardMouseFeaturePack keyboardMouse:
                product.InputDeviceKind = keyboardMouse.InputDeviceKind;
                product.ConnectionType = keyboardMouse.ConnectionType;
                product.IsMechanical = keyboardMouse.IsMechanical;
                product.MaxDPI = keyboardMouse.MaxDPI;
                break;
            case CameraFeaturePack camera:
                product.CameraKind = camera.CameraKind;
                product.Megapixels = camera.Megapixels;
                product.BodyOnly = camera.BodyOnly;
                break;
            case CaseGlassFeaturePack caseGlass:
                product.AccessoryKind = caseGlass.AccessoryKind;
                product.Material = caseGlass.Material;
                product.CompatibleModel = caseGlass.CompatibleModel;
                break;
        }
    }

    private BaseFeaturePack CreateFeaturePack(SupplierProduct product, string combinedTitle)
    {
        var pack = FeaturePackFactory.Create(product.CategoryCode);

        // Set common fields
        pack.Url = product.Url;
        pack.BrandCode = product.BrandCode;
        pack.BrandFa = product.Brand ?? string.Empty;
        pack.Model = product.Model ?? string.Empty;
        pack.PartNumber = product.PartNumber;
        pack.Color = product.Color;
        pack.TitleFa = product.TitleFa;
        pack.TitleEn = product.TitleEn ?? string.Empty;
        pack.CategoryCode = product.CategoryCode;

        // Extract category-specific attributes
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

    #region Category-Specific Feature Extraction

    private void ExtractMobileFeatures(MobileFeaturePack pack, string title)
    {
        // Storage and RAM
        var (storage, ram) = ExtractStorageAndRam(title);
        pack.StorageGb = storage;
        pack.RamGb = ram;

        // Network (4G/5G)
        if (Regex.IsMatch(title, @"\b5G\b", RegexOptions.IgnoreCase))
            pack.Network = "5G";
        else if (Regex.IsMatch(title, @"\b4G\b|LTE", RegexOptions.IgnoreCase))
            pack.Network = "4G";

        // SIM count
        if (Regex.IsMatch(title, @"دو سیم|Dual SIM|2 SIM", RegexOptions.IgnoreCase))
            pack.SimCount = "Dual";
        else if (Regex.IsMatch(title, @"تک سیم|Single SIM", RegexOptions.IgnoreCase))
            pack.SimCount = "Single";

        // Region
        var regionMatch = Regex.Match(title, @"\b(Global|Vietnam|China|India|EU|USA|UAE)\b", RegexOptions.IgnoreCase);
        if (regionMatch.Success)
            pack.Region = regionMatch.Value;
    }

    private void ExtractLaptopFeatures(LaptopFeaturePack pack, string title)
    {
        // RAM with DDR type
        var ramMatch = Regex.Match(title, @"(\d+)\s*GB\s*(DDR\d*|LPDDR\d*|RAM)", RegexOptions.IgnoreCase);
        if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram) && ram <= 128)
        {
            pack.RamGb = ram;
            if (ramMatch.Groups[2].Success)
                pack.RamType = ramMatch.Groups[2].Value;
        }

        // Storage with type
        var storageMatch = Regex.Match(title, @"(\d+)\s*(GB|TB)\s*(SSD|eMMC|NVMe|HDD)", RegexOptions.IgnoreCase);
        if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
        {
            if (storageMatch.Groups[2].Value.Equals("TB", StringComparison.OrdinalIgnoreCase))
                storage *= 1024;
            pack.StorageGb = storage;
            pack.StorageType = storageMatch.Groups[3].Value.ToUpperInvariant();
        }

        // CPU
        var cpuMatch = Regex.Match(title, @"(i[357][-\s]?\d+[A-Z]*|Core\s*(?:Ultra\s*)?\d+\s*\d*[A-Z]*|M\d+(?:\s*Pro)?(?:\s*Max)?|Ryzen\s*\d+\s*\d*[A-Z]*|Celeron\s*[A-Z]*\d*)", RegexOptions.IgnoreCase);
        if (cpuMatch.Success)
            pack.Cpu = cpuMatch.Groups[1].Value.Trim();

        // GPU
        var gpuMatch = Regex.Match(title, @"(RTX\s*\d+(?:\s*\d+GB)?|GTX\s*\d+|Radeon\s*[A-Z]*\s*\d+)", RegexOptions.IgnoreCase);
        if (gpuMatch.Success)
            pack.Gpu = gpuMatch.Groups[1].Value.Trim();

        // Screen size
        var screenMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
        if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screen))
            pack.ScreenSizeInch = screen;

        // Panel type
        if (Regex.IsMatch(title, @"\bOLED\b", RegexOptions.IgnoreCase))
            pack.PanelType = "OLED";
        else if (Regex.IsMatch(title, @"\bIPS\b", RegexOptions.IgnoreCase))
            pack.PanelType = "IPS";
        else if (Regex.IsMatch(title, @"\bTN\b", RegexOptions.IgnoreCase))
            pack.PanelType = "TN";
    }

    private void ExtractTabletFeatures(TabletFeaturePack pack, string title)
    {
        var (storage, ram) = ExtractStorageAndRam(title);
        pack.StorageGb = storage;
        pack.RamGb = ram;

        // Device kind
        if (Regex.IsMatch(title, @"e-?reader|کتابخوان", RegexOptions.IgnoreCase))
            pack.DeviceKind = "EReader";
        else
            pack.DeviceKind = "Tablet";

        // Network
        if (Regex.IsMatch(title, @"LTE|4G|5G|سیم\s*کارت", RegexOptions.IgnoreCase))
            pack.Network = "LTE";
        else if (Regex.IsMatch(title, @"WiFi", RegexOptions.IgnoreCase))
            pack.Network = "WiFi";

        // Screen size
        var screenMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
        if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screen))
            pack.ScreenSizeInch = screen;
    }

    private void ExtractSmartwatchFeatures(SmartwatchFeaturePack pack, string title)
    {
        // Case size
        var sizeMatch = Regex.Match(title, @"(\d{2})\s*(?:mm|میلی)", RegexOptions.IgnoreCase);
        if (sizeMatch.Success && int.TryParse(sizeMatch.Groups[1].Value, out var size))
            pack.CaseSizeMm = size;

        // Wearable kind
        if (Regex.IsMatch(title, @"band|مچ\s*بند|فیتنس", RegexOptions.IgnoreCase))
            pack.WearableKind = "FitnessBand";
        else
            pack.WearableKind = "Smartwatch";

        // Connectivity
        if (Regex.IsMatch(title, @"LTE|سیم\s*کارت", RegexOptions.IgnoreCase))
            pack.Connectivity = "LTE";
        else if (Regex.IsMatch(title, @"GPS", RegexOptions.IgnoreCase))
            pack.Connectivity = "GPS";
        else
            pack.Connectivity = "Bluetooth";
    }

    private void ExtractHeadphoneFeatures(HeadphoneFeaturePack pack, string title)
    {
        // Device kind
        if (Regex.IsMatch(title, @"TWS|ایرباد|AirPods|Buds", RegexOptions.IgnoreCase))
            pack.AudioDeviceKind = "TWS";
        else if (Regex.IsMatch(title, @"Neckband|دورگردنی", RegexOptions.IgnoreCase))
            pack.AudioDeviceKind = "Neckband";
        else if (Regex.IsMatch(title, @"Over\s*Ear|روگوشی", RegexOptions.IgnoreCase))
            pack.AudioDeviceKind = "OverEar";
        else if (Regex.IsMatch(title, @"On\s*Ear", RegexOptions.IgnoreCase))
            pack.AudioDeviceKind = "OnEar";
        else if (Regex.IsMatch(title, @"Gaming|گیمینگ", RegexOptions.IgnoreCase))
            pack.AudioDeviceKind = "GamingHeadset";
        else
            pack.AudioDeviceKind = "TWS";

        // Connection type
        if (Regex.IsMatch(title, @"Bluetooth|بلوتوث|Wireless|بی\s*سیم", RegexOptions.IgnoreCase))
            pack.ConnectionType = "Bluetooth";
        else if (Regex.IsMatch(title, @"Wired|سیمی|3\.5mm|Type-C", RegexOptions.IgnoreCase))
            pack.ConnectionType = "Wired";

        // ANC
        pack.HasANC = Regex.IsMatch(title, @"ANC|Noise\s*Cancell|نویز\s*کنسل", RegexOptions.IgnoreCase);
    }

    private void ExtractPowerBankFeatures(PowerBankFeaturePack pack, string title)
    {
        // Capacity
        var capacityMatch = Regex.Match(title, @"(\d{4,6})\s*(?:mAh|میلی\s*آمپر)", RegexOptions.IgnoreCase);
        if (capacityMatch.Success && int.TryParse(capacityMatch.Groups[1].Value, out var capacity))
            pack.CapacityMah = capacity;

        // Power output
        var powerMatch = Regex.Match(title, @"(\d{2,3})\s*(?:W|وات)", RegexOptions.IgnoreCase);
        if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            pack.MaxOutputWatt = power;

        // Charging mode
        if (Regex.IsMatch(title, @"MagSafe|مگ\s*سیف", RegexOptions.IgnoreCase))
            pack.ChargingMode = "MagSafeCompatible";
        else if (Regex.IsMatch(title, @"Wireless|بی\s*سیم|Qi", RegexOptions.IgnoreCase))
            pack.ChargingMode = "WirelessQi";
        else
            pack.ChargingMode = "WiredOnly";
    }

    private void ExtractConsoleFeatures(ConsoleFeaturePack pack, string title)
    {
        // Console family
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

        // Edition
        if (Regex.IsMatch(title, @"Digital|دیجیتال", RegexOptions.IgnoreCase))
            pack.Edition = "Digital";
        else if (Regex.IsMatch(title, @"Disc|دیسک", RegexOptions.IgnoreCase))
            pack.Edition = "Disc";

        // Storage
        var storageMatch = Regex.Match(title, @"(\d+)\s*(?:TB|ترابایت)", RegexOptions.IgnoreCase);
        if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var tb))
            pack.StorageGb = tb * 1024;
        else
        {
            var gbMatch = Regex.Match(title, @"(\d{3,4})\s*(?:GB|گیگابایت)", RegexOptions.IgnoreCase);
            if (gbMatch.Success && int.TryParse(gbMatch.Groups[1].Value, out var gb))
                pack.StorageGb = gb;
        }

        // Region
        if (Regex.IsMatch(title, @"Europe|اروپا|EU|Region\s*2", RegexOptions.IgnoreCase))
            pack.Region = "Europe";
        else if (Regex.IsMatch(title, @"USA|آمریکا|Region\s*1", RegexOptions.IgnoreCase))
            pack.Region = "USA";
        else if (Regex.IsMatch(title, @"Asia|آسیا|Region\s*3", RegexOptions.IgnoreCase))
            pack.Region = "Asia";

        // Model number
        var modelMatch = Regex.Match(title, @"(CFI-\d{4}[A-Z]?|\d{4}[AB])", RegexOptions.IgnoreCase);
        if (modelMatch.Success)
            pack.ModelNumber = modelMatch.Groups[1].Value;
    }

    private void ExtractGoldCoinFeatures(GoldCoinFeaturePack pack, string title)
    {
        // Asset kind
        if (Regex.IsMatch(title, @"شمش|Bar|Bullion", RegexOptions.IgnoreCase))
            pack.AssetKind = "Bar";
        else if (Regex.IsMatch(title, @"آب\s*شده|Melted", RegexOptions.IgnoreCase))
            pack.AssetKind = "MeltedGold";
        else
            pack.AssetKind = "Coin";

        // Coin type
        if (Regex.IsMatch(title, @"تمام\s*سکه|Full", RegexOptions.IgnoreCase))
            pack.CoinType = "Full";
        else if (Regex.IsMatch(title, @"نیم\s*سکه|Half", RegexOptions.IgnoreCase))
            pack.CoinType = "Half";
        else if (Regex.IsMatch(title, @"ربع\s*سکه|Quarter", RegexOptions.IgnoreCase))
            pack.CoinType = "Quarter";
        else if (Regex.IsMatch(title, @"گرمی", RegexOptions.IgnoreCase))
            pack.CoinType = "Gram";

        // Design
        if (Regex.IsMatch(title, @"طرح\s*قدیم|Old|قدیم", RegexOptions.IgnoreCase))
            pack.Design = "Old";
        else if (Regex.IsMatch(title, @"طرح\s*جدید|New|جدید|امامی", RegexOptions.IgnoreCase))
            pack.Design = "New";

        // Issuer
        if (Regex.IsMatch(title, @"بهار\s*آزادی|Bahar", RegexOptions.IgnoreCase))
            pack.Issuer = "BaharAzadi";
        else if (Regex.IsMatch(title, @"پارسیان|Parsian", RegexOptions.IgnoreCase))
            pack.Issuer = "Parsian";
        else if (Regex.IsMatch(title, @"امامی|Emami", RegexOptions.IgnoreCase))
            pack.Issuer = "Emami";

        // Weight
        var weightMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:گرم|gram|g\b)", RegexOptions.IgnoreCase);
        if (weightMatch.Success && double.TryParse(weightMatch.Groups[1].Value, out var weight))
            pack.WeightGram = weight;

        // Purity
        var purityMatch = Regex.Match(title, @"(\d{2})\s*عیار", RegexOptions.IgnoreCase);
        if (purityMatch.Success && int.TryParse(purityMatch.Groups[1].Value, out var purity))
            pack.Purity = purity;
    }

    private void ExtractExternalHddFeatures(ExternalHddFeaturePack pack, string title)
    {
        // Drive type
        if (Regex.IsMatch(title, @"\bSSD\b", RegexOptions.IgnoreCase))
            pack.DriveType = "SSD";
        else
            pack.DriveType = "HDD";

        // Capacity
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

        // USB interface
        if (Regex.IsMatch(title, @"USB\s*3\.2|USB-C|Type-C", RegexOptions.IgnoreCase))
            pack.UsbInterface = "USB 3.2";
        else if (Regex.IsMatch(title, @"USB\s*3\.0|USB\s*3", RegexOptions.IgnoreCase))
            pack.UsbInterface = "USB 3.0";
    }

    private void ExtractChargerFeatures(ChargerFeaturePack pack, string title)
    {
        // Charger kind
        if (Regex.IsMatch(title, @"Car|فندکی|خودرو", RegexOptions.IgnoreCase))
            pack.ChargerKind = "CarCharger";
        else if (Regex.IsMatch(title, @"Wireless|بی\s*سیم", RegexOptions.IgnoreCase))
            pack.ChargerKind = "WirelessCharger";
        else if (Regex.IsMatch(title, @"GaN", RegexOptions.IgnoreCase))
        {
            pack.ChargerKind = "WallCharger";
            pack.IsGaN = true;
        }
        else
            pack.ChargerKind = "WallCharger";

        // Power
        var powerMatch = Regex.Match(title, @"(\d{2,3})\s*(?:W|وات)", RegexOptions.IgnoreCase);
        if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            pack.PowerWatt = power;

        // Port count
        var portMatch = Regex.Match(title, @"(\d)\s*(?:Port|پورت)", RegexOptions.IgnoreCase);
        if (portMatch.Success && int.TryParse(portMatch.Groups[1].Value, out var ports))
            pack.PortCount = ports;
    }

    private void ExtractCableFeatures(CableFeaturePack pack, string title)
    {
        // Cable kind
        if (Regex.IsMatch(title, @"Data|دیتا", RegexOptions.IgnoreCase))
            pack.CableKind = "DataCable";
        else
            pack.CableKind = "ChargingCable";

        // Connectors
        if (Regex.IsMatch(title, @"Lightning|لایتنینگ", RegexOptions.IgnoreCase))
            pack.ConnectorEnd = "Lightning";
        else if (Regex.IsMatch(title, @"Type-C|USB-C|تایپ\s*سی", RegexOptions.IgnoreCase))
            pack.ConnectorEnd = "USB-C";
        else if (Regex.IsMatch(title, @"Micro|میکرو", RegexOptions.IgnoreCase))
            pack.ConnectorEnd = "MicroUSB";

        if (Regex.IsMatch(title, @"USB-A|Type-A", RegexOptions.IgnoreCase))
            pack.ConnectorSource = "USB-A";
        else if (Regex.IsMatch(title, @"Type-C|USB-C", RegexOptions.IgnoreCase))
            pack.ConnectorSource = "USB-C";

        // Length
        var lengthMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:m|متر|meter)", RegexOptions.IgnoreCase);
        if (lengthMatch.Success && double.TryParse(lengthMatch.Groups[1].Value, out var length))
            pack.LengthM = length;
        else
        {
            var cmMatch = Regex.Match(title, @"(\d{2,3})\s*(?:cm|سانتی)", RegexOptions.IgnoreCase);
            if (cmMatch.Success && int.TryParse(cmMatch.Groups[1].Value, out var cm))
                pack.LengthM = cm / 100.0;
        }
    }

    private void ExtractSpeakerFeatures(SpeakerFeaturePack pack, string title)
    {
        // Speaker kind
        if (Regex.IsMatch(title, @"Soundbar|ساندبار", RegexOptions.IgnoreCase))
            pack.SpeakerKind = "Soundbar";
        else if (Regex.IsMatch(title, @"Party|پارتی", RegexOptions.IgnoreCase))
            pack.SpeakerKind = "PartyBox";
        else
            pack.SpeakerKind = "PortableSpeaker";

        // Power
        var powerMatch = Regex.Match(title, @"(\d{1,3})\s*(?:W|وات)", RegexOptions.IgnoreCase);
        if (powerMatch.Success && int.TryParse(powerMatch.Groups[1].Value, out var power))
            pack.PowerWatt = power;

        // Connection
        if (Regex.IsMatch(title, @"Bluetooth|بلوتوث", RegexOptions.IgnoreCase))
            pack.ConnectionType = "Bluetooth";
        else if (Regex.IsMatch(title, @"WiFi|وای\s*فای", RegexOptions.IgnoreCase))
            pack.ConnectionType = "WiFi";
    }

    private void ExtractKeyboardMouseFeatures(KeyboardMouseFeaturePack pack, string title)
    {
        // Device kind
        if (Regex.IsMatch(title, @"Mouse|موس|ماوس", RegexOptions.IgnoreCase))
            pack.InputDeviceKind = "Mouse";
        else if (Regex.IsMatch(title, @"Combo|ست|کیبورد\s*و\s*موس", RegexOptions.IgnoreCase))
            pack.InputDeviceKind = "Combo";
        else
            pack.InputDeviceKind = "Keyboard";

        // Connection
        if (Regex.IsMatch(title, @"Wireless|بی\s*سیم|2\.4\s*GHz", RegexOptions.IgnoreCase))
            pack.ConnectionType = "Wireless";
        else if (Regex.IsMatch(title, @"Bluetooth|بلوتوث", RegexOptions.IgnoreCase))
            pack.ConnectionType = "Bluetooth";
        else
            pack.ConnectionType = "Wired";

        // Mechanical
        pack.IsMechanical = Regex.IsMatch(title, @"Mechanical|مکانیکال", RegexOptions.IgnoreCase);

        // DPI for mouse
        var dpiMatch = Regex.Match(title, @"(\d{4,5})\s*DPI", RegexOptions.IgnoreCase);
        if (dpiMatch.Success && int.TryParse(dpiMatch.Groups[1].Value, out var dpi))
            pack.MaxDPI = dpi;
    }

    private void ExtractCameraFeatures(CameraFeaturePack pack, string title)
    {
        // Camera kind
        if (Regex.IsMatch(title, @"DSLR", RegexOptions.IgnoreCase))
            pack.CameraKind = "DSLR";
        else if (Regex.IsMatch(title, @"Mirrorless|بدون\s*آینه", RegexOptions.IgnoreCase))
            pack.CameraKind = "Mirrorless";
        else if (Regex.IsMatch(title, @"Action|اکشن|GoPro", RegexOptions.IgnoreCase))
            pack.CameraKind = "ActionCam";
        else
            pack.CameraKind = "Compact";

        // Megapixels
        var mpMatch = Regex.Match(title, @"(\d+(?:\.\d+)?)\s*(?:MP|مگاپیکسل)", RegexOptions.IgnoreCase);
        if (mpMatch.Success && double.TryParse(mpMatch.Groups[1].Value, out var mp))
            pack.Megapixels = mp;

        // Body only
        pack.BodyOnly = Regex.IsMatch(title, @"Body\s*Only|بدون\s*لنز|بادی", RegexOptions.IgnoreCase);
    }

    private void ExtractCaseGlassFeatures(CaseGlassFeaturePack pack, string title)
    {
        // Accessory kind
        if (Regex.IsMatch(title, @"Glass|گلس|محافظ\s*صفحه", RegexOptions.IgnoreCase))
            pack.AccessoryKind = "Glass";
        else
            pack.AccessoryKind = "Case";

        // Material
        if (Regex.IsMatch(title, @"Silicone|سیلیکون", RegexOptions.IgnoreCase))
            pack.Material = "Silicone";
        else if (Regex.IsMatch(title, @"Leather|چرم", RegexOptions.IgnoreCase))
            pack.Material = "Leather";
        else if (Regex.IsMatch(title, @"TPU", RegexOptions.IgnoreCase))
            pack.Material = "TPU";

        // Compatible device
        var deviceMatch = Regex.Match(title, @"(?:برای|for|مناسب)\s*(.+?)(?:\s*-|$)", RegexOptions.IgnoreCase);
        if (deviceMatch.Success)
            pack.CompatibleModel = deviceMatch.Groups[1].Value.Trim();
    }

    #endregion

    #region Helper Methods

    private (int? storage, int? ram) ExtractStorageAndRam(string title)
    {
        int? storage = null;
        int? ram = null;

        // Explicit patterns first
        var explicitStorageMatch = Regex.Match(title, @"(?:Storage|ظرفیت)\s*(\d+)\s*(?:GB|گیگابایت|گیگ)", RegexOptions.IgnoreCase);
        if (explicitStorageMatch.Success && int.TryParse(explicitStorageMatch.Groups[1].Value, out var s))
            if (s is >= 8 and <= 2048) storage = s;

        var explicitRamMatch = Regex.Match(title, @"(?:RAM|رم)\s*(\d+)\s*(?:GB|گیگابایت|گیگ)|(\d+)\s*(?:GB|گیگابایت|گیگ)\s*(?:RAM|رم)", RegexOptions.IgnoreCase);
        if (explicitRamMatch.Success)
        {
            var value = explicitRamMatch.Groups[1].Success ? explicitRamMatch.Groups[1].Value : explicitRamMatch.Groups[2].Value;
            if (int.TryParse(value, out var r) && r is >= 1 and <= 64)
                ram = r;
        }

        // Combined pattern
        var combinedMatch = Regex.Match(title, @"(\d+)\s*(?:GB|گیگابایت|گیگ)(?:\s+(?:و|and)\s+|\s*/\s*)(?:RAM|رم)\s*(\d+)", RegexOptions.IgnoreCase);
        if (combinedMatch.Success)
        {
            if (int.TryParse(combinedMatch.Groups[1].Value, out var st) && st is >= 8 and <= 2048)
                storage ??= st;
            if (int.TryParse(combinedMatch.Groups[2].Value, out var r) && r is >= 1 and <= 64)
                ram ??= r;
        }

        return (storage, ram);
    }

    private string DetectCategory(string title)
    {
        foreach (var (category, keywords) in _categoryKeywords)
        {
            if (keywords.Split(',').Any(kw => title.Contains(kw.Trim(), StringComparison.OrdinalIgnoreCase)))
                return category;
        }
        return "Unknown";
    }

    private string? ExtractBrand(string title)
    {
        var knownBrands = new[]
        {
            "Samsung", "Apple", "Xiaomi", "Huawei", "Honor", "Nokia", "Sony", "LG",
            "Motorola", "Realme", "Oppo", "OnePlus", "Google", "Asus", "Lenovo", "HP",
            "Dell", "Acer", "MSI", "Anker", "Baseus", "JBL", "Amazfit", "Garmin",
            "Remax", "Hoco", "Ugreen", "Orico", "WD", "Seagate", "SanDisk", "Kingston",
            "سامسونگ", "اپل", "شیائومی", "هواوی", "آنر", "نوکیا", "سونی", "ایسوس", "لنوو"
        };

        foreach (var brand in knownBrands)
        {
            if (Regex.IsMatch(title, $@"\b{Regex.Escape(brand)}\b", RegexOptions.IgnoreCase))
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

        // Remove brand from title
        var cleanTitle = title;
        if (!string.IsNullOrEmpty(brand))
            cleanTitle = Regex.Replace(cleanTitle, $@"\b{Regex.Escape(brand)}\b\s*", "", RegexOptions.IgnoreCase);

        // Extract model based on category
        return category.ToLowerInvariant() switch
        {
            "mobile" => ExtractMobileModel(cleanTitle),
            "laptop" => ExtractLaptopModel(cleanTitle),
            "console" => ExtractConsoleModel(cleanTitle),
            _ => ExtractGenericModel(cleanTitle)
        };
    }

    private string? ExtractMobileModel(string title)
    {
        // Galaxy S24 Ultra, iPhone 15 Pro Max, Redmi Note 13
        var match = Regex.Match(title, @"(Galaxy\s*[A-Z]\d+\s*(?:Ultra|Plus|\+|FE)?|iPhone\s*\d+\s*(?:Pro\s*Max|Pro|Plus)?|Redmi\s*Note?\s*\d+\s*(?:Pro)?|(?:Mi|Poco)\s*\w+\s*\d*)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private string? ExtractLaptopModel(string title)
    {
        var match = Regex.Match(title, @"(Vivobook|ZenBook|ROG|ThinkPad|IdeaPad|MacBook\s*(?:Air|Pro)?|Pavilion|EliteBook)\s*[A-Za-z0-9\-\s]+", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private string? ExtractConsoleModel(string title)
    {
        var match = Regex.Match(title, @"(PlayStation\s*\d+(?:\s*(?:Slim|Pro))?|Xbox\s*(?:Series\s*[XS]|One)|Nintendo\s*Switch(?:\s*(?:Lite|OLED))?)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private string? ExtractGenericModel(string title)
    {
        var words = title.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", words.Take(4));
    }

    private string? ExtractPartNumber(string title, string category)
    {
        var patterns = category.ToLowerInvariant() switch
        {
            "laptop" => new[] { @"\b([A-Z]\d{3}[A-Z]{2}-[A-Z0-9]+)\b", @"\b(G\d{3}[A-Z]{2}-[A-Z0-9]+)\b" },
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
            ["مشکی"] = "Black", ["سیاه"] = "Black", ["سفید"] = "White",
            ["آبی"] = "Blue", ["سبز"] = "Green", ["قرمز"] = "Red",
            ["طلایی"] = "Gold", ["نقره‌ای"] = "Silver", ["نقره ای"] = "Silver",
            ["بنفش"] = "Purple", ["صورتی"] = "Pink", ["خاکستری"] = "Gray",
            ["black"] = "Black", ["white"] = "White", ["blue"] = "Blue",
            ["green"] = "Green", ["red"] = "Red", ["gold"] = "Gold",
            ["silver"] = "Silver", ["purple"] = "Purple", ["pink"] = "Pink",
            ["gray"] = "Gray", ["grey"] = "Gray", ["midnight"] = "Midnight",
            ["starlight"] = "Starlight", ["graphite"] = "Graphite", ["titanium"] = "Titanium",
        };

        foreach (var (pattern, color) in colorPatterns.OrderByDescending(c => c.Key.Length))
        {
            if (title.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                return color;
        }
        return null;
    }

    private string NormalizeCategoryCode(string category)
    {
        if (string.IsNullOrWhiteSpace(category))
            return "Unknown";

        var trimmed = category.Trim();

        // Exact mapping first
        var exactMapping = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["گوشی موبایل"] = "Mobile", ["mobile"] = "Mobile", ["phone"] = "Mobile",
            ["لپ تاپ"] = "Laptop", ["laptop"] = "Laptop", ["notebook"] = "Laptop",
            ["تبلت"] = "Tablet", ["tablet"] = "Tablet",
            ["ساعت هوشمند"] = "Smartwatch", ["smartwatch"] = "Smartwatch", ["watch"] = "Smartwatch",
            ["هدفون"] = "Headphone", ["headphone"] = "Headphone", ["earphone"] = "Headphone",
            ["پاوربانک"] = "PowerBank", ["powerbank"] = "PowerBank", ["power bank"] = "PowerBank",
            ["کنسول"] = "Console", ["console"] = "Console", ["playstation"] = "Console",
            ["هارد اکسترنال"] = "ExternalHDD", ["external"] = "ExternalHDD",
            ["شارژر"] = "Charger", ["charger"] = "Charger",
            ["کابل"] = "Cable", ["cable"] = "Cable",
            ["اسپیکر"] = "Speaker", ["speaker"] = "Speaker",
            ["کیبورد"] = "Keyboard", ["keyboard"] = "Keyboard",
            ["موس"] = "Mouse", ["mouse"] = "Mouse",
            ["دوربین"] = "Camera", ["camera"] = "Camera",
            ["قاب"] = "Case", ["case"] = "Case",
            ["گلس"] = "Glass", ["glass"] = "Glass",
            ["سکه"] = "GoldCoin", ["طلا"] = "GoldCoin", ["gold"] = "GoldCoin",
        };

        if (exactMapping.TryGetValue(trimmed, out var code))
            return code;

        // Partial matching for Persian category names (order matters - more specific first)
        var partialPatterns = new (string Pattern, string Code)[]
        {
            // Mobile phones
            ("گوشی", "Mobile"), ("موبایل", "Mobile"), ("آیفون", "Mobile"), ("iphone", "Mobile"),

            // Headphones / Earphones
            ("هندزفری", "Headphone"), ("ایرپاد", "Headphone"), ("هدفون", "Headphone"),
            ("airpod", "Headphone"), ("earphone", "Headphone"), ("headphone", "Headphone"),

            // Smartwatch
            ("ساعت هوشمند", "Smartwatch"), ("ساعت", "Smartwatch"), ("smartwatch", "Smartwatch"),

            // Powerbank
            ("پاوربانک", "PowerBank"), ("powerbank", "PowerBank"),

            // Charger
            ("شارژر", "Charger"), ("charger", "Charger"),

            // Laptop
            ("لپ تاپ", "Laptop"), ("لپتاپ", "Laptop"), ("laptop", "Laptop"),

            // Tablet
            ("تبلت", "Tablet"), ("آیپد", "Tablet"), ("ipad", "Tablet"), ("tablet", "Tablet"),

            // LCD / Parts
            ("تاچ ال سی دی", "MobilePart"), ("ال سی دی", "MobilePart"), ("lcd", "MobilePart"),
            ("قطعات", "MobilePart"), ("parts", "MobilePart"),

            // Speaker
            ("اسپیکر", "Speaker"), ("بلندگو", "Speaker"), ("speaker", "Speaker"),

            // Console
            ("کنسول", "Console"), ("پلی استیشن", "Console"), ("playstation", "Console"), ("xbox", "Console"),

            // Camera
            ("دوربین", "Camera"), ("camera", "Camera"),

            // External HDD
            ("هارد", "ExternalHDD"), ("external", "ExternalHDD"),

            // Keyboard/Mouse
            ("کیبورد", "Keyboard"), ("موس", "Mouse"),

            // Case/Glass
            ("قاب", "Case"), ("گلس", "Glass"),
        };

        foreach (var (pattern, mappedCode) in partialPatterns)
        {
            if (trimmed.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                return mappedCode;
        }

        return "Unknown";
    }

    private int CalculateConfidence(SupplierProduct product)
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

    private static Dictionary<string, string> BuildBrandMappings()
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Samsung"] = "samsung", ["سامسونگ"] = "samsung",
            ["Apple"] = "apple", ["اپل"] = "apple",
            ["Xiaomi"] = "xiaomi", ["شیائومی"] = "xiaomi",
            ["Huawei"] = "huawei", ["هواوی"] = "huawei",
            ["Honor"] = "honor", ["آنر"] = "honor",
            ["Sony"] = "sony", ["سونی"] = "sony",
            ["Asus"] = "asus", ["ایسوس"] = "asus",
            ["Lenovo"] = "lenovo", ["لنوو"] = "lenovo",
            ["Nokia"] = "nokia", ["نوکیا"] = "nokia",
            ["Anker"] = "anker", ["انکر"] = "anker",
            ["JBL"] = "jbl", ["جی بی ال"] = "jbl",
            ["Remax"] = "remax", ["ریمکس"] = "remax",
            ["Baseus"] = "baseus", ["بیسوس"] = "baseus",
            ["WD"] = "wd", ["وسترن دیجیتال"] = "wd",
            ["Seagate"] = "seagate", ["سیگیت"] = "seagate",
        };
    }

    private static Dictionary<string, string> BuildCategoryKeywords()
    {
        return new Dictionary<string, string>
        {
            ["Mobile"] = "گوشی,موبایل,mobile,phone,smartphone",
            ["Laptop"] = "لپ تاپ,لپتاپ,laptop,notebook",
            ["Tablet"] = "تبلت,tablet,ipad",
            ["Smartwatch"] = "ساعت هوشمند,smartwatch,watch,مچ بند",
            ["Headphone"] = "هدفون,هدست,headphone,earphone,ایرپاد,buds",
            ["PowerBank"] = "پاوربانک,powerbank,شارژر همراه",
            ["Console"] = "کنسول,playstation,xbox,ps5,ps4",
            ["ExternalHDD"] = "هارد اکسترنال,external,hard disk",
            ["Charger"] = "شارژر,charger,آداپتور",
            ["Cable"] = "کابل,cable",
            ["Speaker"] = "اسپیکر,بلندگو,speaker,soundbar",
            ["Keyboard"] = "کیبورد,keyboard",
            ["Camera"] = "دوربین,camera",
            ["GoldCoin"] = "سکه,طلا,gold,شمش",
        };
    }

    #endregion

    #region Extract from ProductShopViewModel

    /// <summary>
    /// Extracts a SupplierProduct from a ProductShopViewModel (crawler result).
    /// </summary>
    public SupplierProduct ExtractFromProductShopViewModel(Domains.Enums.Shop supplier, Domains.ViewModels.ProductShopViewModel vm)
    {
        var product = new SupplierProduct
        {
            SupplierName = supplier.ToString(),
            Url = vm.Link ?? string.Empty,
            TitleFa = vm.Name ?? string.Empty,
            TitleEn = vm.EnName,
            Brand = vm.Brand,
            Color = vm.Color,
            PartNumber = vm.PartNumber,
            Price = vm.Price > 0 ? vm.Price : null,
            PriceWithDiscount = vm.PriceWithDiscount > 0 ? vm.PriceWithDiscount : null,
            Status = vm.Status,
            Warranty = vm.Warranty ?? vm.Guarantee,
        };

        // Use provided category or detect from title
        if (!string.IsNullOrEmpty(vm.Category))
        {
            product.CategoryCode = NormalizeCategoryCode(vm.Category);
        }

        ExtractFeatures(product);
        return product;
    }

    /// <summary>
    /// Indexes a batch of ProductShopViewModels from a crawler.
    /// </summary>
    public SupplierIndexCollection IndexCrawlResults(
        Domains.Enums.Shop supplier,
        IEnumerable<Domains.ViewModels.ProductShopViewModel> viewModels)
    {
        var collection = new SupplierIndexCollection
        {
            SupplierName = supplier.ToString(),
            Shop = supplier
        };

        foreach (var vm in viewModels)
        {
            if (string.IsNullOrWhiteSpace(vm.Link) || string.IsNullOrWhiteSpace(vm.Name))
                continue;

            var product = ExtractFromProductShopViewModel(supplier, vm);
            if (string.IsNullOrEmpty(product.CategoryCode) || product.CategoryCode == "Unknown")
                continue;

            var index = collection.GetOrCreateIndex(product.CategoryCode);
            index.Products.Add(product);
        }

        collection.BuildAllIndexes();
        return collection;
    }

    #endregion

    #region Save/Load Index

    /// <summary>
    /// Saves a supplier index collection to a directory.
    /// </summary>
    public async Task SaveIndexAsync(SupplierIndexCollection collection, string directoryPath)
    {
        await SupplierIndexSerializer.SaveCollectionAsync(collection, directoryPath);
    }

    /// <summary>
    /// Loads a supplier index collection from a directory.
    /// </summary>
    public async Task<SupplierIndexCollection> LoadIndexAsync(string directoryPath, string supplierName)
    {
        return await SupplierIndexSerializer.LoadCollectionAsync(directoryPath, supplierName);
    }

    /// <summary>
    /// Loads a single category index from a JSON file.
    /// </summary>
    public async Task<SupplierReferenceIndex?> LoadCategoryIndexAsync(string filePath)
    {
        return await SupplierIndexSerializer.LoadIndexAsync(filePath);
    }

    #endregion
}

/// <summary>
/// Builder for creating SupplierProductIndexer with a loaded reference index.
/// </summary>
public static class SupplierProductIndexerBuilder
{
    /// <summary>
    /// Creates an indexer with a pre-loaded ProductMatcher.
    /// </summary>
    public static SupplierProductIndexer WithMatcher(ProductMatcher matcher)
    {
        return new SupplierProductIndexer(matcher);
    }

    /// <summary>
    /// Creates an indexer from Digikala reference JSON files.
    /// </summary>
    public static async Task<SupplierProductIndexer> FromDigikalaReferencesAsync(string directoryPath)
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
            catch (Exception)
            {
                // Skip invalid files
            }
        }

        var matcher = ProductMatcherBuilder.FromMultipleIndexes(indexes);
        return new SupplierProductIndexer(matcher);
    }

    /// <summary>
    /// Creates an indexer without matching capability (extraction only).
    /// </summary>
    public static SupplierProductIndexer ExtractionOnly()
    {
        return new SupplierProductIndexer(null);
    }
}
