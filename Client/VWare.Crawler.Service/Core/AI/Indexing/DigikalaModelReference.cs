using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VWare.Crawler.Service.Core.AI.Indexing
{
    /// <summary>
    /// Category confidence level for contamination guard.
    /// </summary>
    public enum CategoryConfidence
    {
        /// <summary>CategoryCode, CategorySlug, and Title keywords all agree.</summary>
        High,
        /// <summary>Partial agreement between category indicators.</summary>
        Medium,
        /// <summary>Disagreement - item may be miscategorized. Exclude from training.</summary>
        Low
    }

    /// <summary>
    /// Represents a product from Digikala's reference dataset with category-specific attributes.
    /// Designed for two-layer matching: BaseMatch (same product) and VariantMatch (same SKU).
    /// </summary>
    public class DigikalaReferenceProduct
    {
        #region Identity Fields (Keep for reference/joins)
        /// <summary>Digikala internal product ID.</summary>
        public int ProductId { get; set; }

        /// <summary>Product URL on Digikala.</summary>
        public string Url { get; set; } = string.Empty;
        #endregion

        #region Title Fields (Use for extraction only, not as match keys)
        /// <summary>Persian title from Digikala. Use only to derive/extract attributes.</summary>
        public string TitleFa { get; set; } = string.Empty;

        /// <summary>English title from Digikala. Use only to derive/extract attributes.</summary>
        public string TitleEn { get; set; } = string.Empty;
        #endregion

        #region Brand Fields (Hard Reject for all categories)
        /// <summary>Brand code extracted from URL (e.g., "samsung", "xiaomi"). Used for matching.</summary>
        public string BrandCode { get; set; } = string.Empty;

        /// <summary>Brand name in Persian.</summary>
        public string BrandFa { get; set; } = string.Empty;

        /// <summary>Brand name in English.</summary>
        public string BrandEn { get; set; } = string.Empty;
        #endregion

        #region Category/Routing Fields (Not for matching)
        /// <summary>Category slug from URL.</summary>
        public string CategorySlug { get; set; } = string.Empty;

        /// <summary>Category code assigned during indexing (Mobile, Laptop, etc.).</summary>
        public string CategoryCode { get; set; } = string.Empty;

        /// <summary>Sub-category from data_layer item_category2.</summary>
        public string? SubCategory { get; set; }

        /// <summary>Sub-category from data_layer item_category3.</summary>
        public string? SubCategory2 { get; set; }

        /// <summary>
        /// Category confidence based on agreement between CategoryCode, CategorySlug, and Title.
        /// Low confidence items should be excluded from training.
        /// </summary>
        public CategoryConfidence CategoryConfidence { get; set; } = CategoryConfidence.High;
        #endregion

        #region Metadata Fields (Not for identity matching)
        /// <summary>Main product image URL.</summary>
        public string? ImageUrl { get; set; }

        /// <summary>Selling price in Rials.</summary>
        public long? PriceRials { get; set; }

        /// <summary>Product status (e.g., "marketable", "out_of_stock").</summary>
        public string? Status { get; set; }

        /// <summary>Rating score (0-100).</summary>
        public double? Rating { get; set; }

        /// <summary>Number of reviews.</summary>
        public int? ReviewCount { get; set; }
        #endregion

        #region Common Identity Fields
        /// <summary>Extracted model name (e.g., "Galaxy S24 Ultra", "iPhone 15 Pro").</summary>
        public string Model { get; set; } = string.Empty;

        /// <summary>Part number extracted from title (e.g., "E410KA-CL464", "CFI-2016A"). Critical for matching.</summary>
        public string? PartNumber { get; set; }

        /// <summary>Model variant (e.g., "Pro", "Ultra", "Lite").</summary>
        public string? Variant { get; set; }

        /// <summary>Product color.</summary>
        public string? Color { get; set; }
        #endregion

        #region Laptop Attributes
        /// <summary>Storage capacity in GB (Mobile, Tablet, Laptop, Console).</summary>
        public int? StorageGb { get; set; }

        /// <summary>Storage type (SSD/HDD/eMMC/NVMe). Hard Reject for Laptop.</summary>
        public string? StorageType { get; set; }

        /// <summary>Storage interface (NVMe/SATA/eMMC). Soft for Laptop.</summary>
        public string? StorageInterface { get; set; }

        /// <summary>RAM in GB (Mobile, Tablet, Laptop). Hard Reject.</summary>
        public int? RamGb { get; set; }

        /// <summary>RAM type (e.g., "DDR5 4800MHz"). Soft for Laptop.</summary>
        public string? RamType { get; set; }

        /// <summary>Screen size in inches (Tablet, Laptop). Soft.</summary>
        public double? ScreenSizeInch { get; set; }

        /// <summary>CPU model (Laptop). E.g., "Core i7 13650HX", "M4". Hard Reject.</summary>
        public string? Cpu { get; set; }

        /// <summary>GPU model (Laptop). E.g., "RTX 5090 24GB". Soft.</summary>
        public string? Gpu { get; set; }

        /// <summary>Display resolution (Laptop). E.g., "FHD", "QHD", "4K". Soft.</summary>
        public string? Resolution { get; set; }

        /// <summary>Panel type (IPS/TN/OLED). Soft for Laptop.</summary>
        public string? PanelType { get; set; }

        /// <summary>Display refresh rate in Hz. Soft (often missing).</summary>
        public int? RefreshRateHz { get; set; }
        #endregion

        #region Mobile Attributes
        /// <summary>Network type (4G/5G). Hard Reject for Mobile.</summary>
        public string? Network { get; set; }

        /// <summary>SIM count (Single/Dual). Soft for Mobile.</summary>
        public string? SimCount { get; set; }

        /// <summary>Chipset/SoC name. Soft for Mobile.</summary>
        public string? Chipset { get; set; }

        /// <summary>Battery capacity in mAh. Soft for Mobile.</summary>
        public int? BatteryCapacityMah { get; set; }
        #endregion

        #region Tablet Attributes
        /// <summary>Device kind discriminator. Required: Tablet | EReader | DigitalPaper | WritingTablet</summary>
        public string? DeviceKind { get; set; }

        /// <summary>Screen technology (E-ink/LCD/OLED). Soft for Tablet.</summary>
        public string? ScreenTech { get; set; }

        /// <summary>Has stylus support.</summary>
        public bool? HasStylus { get; set; }
        #endregion

        #region Keyboard/Mouse Attributes
        /// <summary>Peripheral type discriminator. Required: Keyboard | Mouse | Combo</summary>
        public string? PeripheralType { get; set; }

        /// <summary>Connection type (Wired/Wireless2.4/Bluetooth). Hard Reject for peripherals.</summary>
        public string? ConnectionType { get; set; }

        /// <summary>Keyboard switch type. E.g., "Mechanical", "Membrane". Soft.</summary>
        public string? SwitchType { get; set; }

        /// <summary>Keyboard size. E.g., "Full Size", "TKL", "60%". Soft.</summary>
        public string? KeyboardSize { get; set; }

        /// <summary>Keyboard layout (US/FA/AR). Soft.</summary>
        public string? Layout { get; set; }

        /// <summary>Lighting type. E.g., "RGB", "Single Color", "None". Soft.</summary>
        public string? Lighting { get; set; }

        /// <summary>Mouse max DPI. Soft.</summary>
        public int? DpiMax { get; set; }
        #endregion

        #region ExternalHDD Attributes
        /// <summary>Storage capacity in TB (ExternalHDD).</summary>
        public double? CapacityTb { get; set; }

        /// <summary>Normalized capacity in GB for consistent matching.</summary>
        public int? CapacityGb { get; set; }

        /// <summary>Drive type (HDD/SSD). Hard Reject for ExternalHDD.</summary>
        public string? DriveType { get; set; }

        /// <summary>Form factor (2.5"/3.5"). Soft for ExternalHDD.</summary>
        public string? FormFactor { get; set; }

        /// <summary>USB interface type. E.g., "USB 3.2", "USB-C". Hard Reject.</summary>
        public string? UsbInterface { get; set; }

        /// <summary>Is rugged/shock resistant. Soft.</summary>
        public bool? IsRugged { get; set; }
        #endregion

        #region Smartwatch/Wearable Attributes
        /// <summary>Wearable kind discriminator. Required: Smartwatch | FitnessBand | Pedometer | SmartRing | MedicalWearable</summary>
        public string? WearableKind { get; set; }

        /// <summary>Watch/Band case size in mm (e.g., 41, 45). Soft.</summary>
        public int? CaseSizeMm { get; set; }

        /// <summary>Compatible OS (Android/iOS/Both). Soft to Hard if present on both.</summary>
        public string? CompatibleOS { get; set; }

        /// <summary>Connectivity type (Bluetooth/LTE/WiFi). Soft.</summary>
        public string? WatchConnectivity { get; set; }

        /// <summary>Band type. E.g., "Silicone", "Leather", "Metal". Soft.</summary>
        public string? BandType { get; set; }

        /// <summary>Water resistance rating (e.g., "5ATM", "IP68"). Soft.</summary>
        public string? WaterResistanceRating { get; set; }

        /// <summary>Has GPS.</summary>
        public bool? HasGPS { get; set; }

        /// <summary>Has NFC.</summary>
        public bool? HasNFC { get; set; }

        // Legacy field - keep for backward compatibility
        /// <summary>Watch/Band size in mm. Deprecated, use CaseSizeMm.</summary>
        public int? SizeMm { get; set; }
        #endregion

        #region Headphone/Earphone/Audio Attributes
        /// <summary>Audio device kind discriminator. Required: TWS | Neckband | OnEar | OverEar | WiredEarphone | GamingHeadset</summary>
        public string? AudioDeviceKind { get; set; }

        /// <summary>Connector type for wired devices (3.5mm/USB-C/Lightning). Hard Reject if wired.</summary>
        public string? ConnectorType { get; set; }

        /// <summary>Bluetooth version (e.g., "5.0", "5.3"). Soft to Hard if present on both.</summary>
        public string? BluetoothVersion { get; set; }

        /// <summary>Has Active Noise Cancellation. Soft.</summary>
        public bool? HasANC { get; set; }

        /// <summary>Has built-in microphone. Soft.</summary>
        public bool? HasMicrophone { get; set; }

        /// <summary>Supported audio codecs (AAC/SBC/LDAC/aptX). Soft.</summary>
        public string? AudioCodec { get; set; }

        /// <summary>Battery life in hours. Soft.</summary>
        public int? BatteryLifeHours { get; set; }

        // Legacy field
        /// <summary>Audio type. Deprecated, use AudioDeviceKind.</summary>
        public string? AudioType { get; set; }
        #endregion

        #region Speaker Attributes
        /// <summary>Speaker kind discriminator. Required: PortableBluetooth | PartySpeaker | Soundbar | Bookshelf | SmartSpeaker | PCSpeaker</summary>
        public string? SpeakerKind { get; set; }

        /// <summary>Power output RMS in Watts (normalized). Soft.</summary>
        public int? PowerRmsWatt { get; set; }

        /// <summary>Speaker battery capacity in mAh (portable). Soft.</summary>
        public int? SpeakerBatteryMah { get; set; }

        /// <summary>Is water resistant (IP rating). Soft.</summary>
        public bool? IsWaterResistant { get; set; }

        // Legacy field
        /// <summary>Power output in Watts. Deprecated, use PowerRmsWatt.</summary>
        public int? PowerWatt { get; set; }

        /// <summary>Speaker type. Deprecated, use SpeakerKind.</summary>
        public string? SpeakerType { get; set; }
        #endregion

        #region PowerBank Attributes
        /// <summary>Battery capacity in mAh (PowerBank). Hard Reject.</summary>
        public int? CapacityMah { get; set; }

        /// <summary>Charging mode discriminator. Required: WiredOnly | WirelessQi | MagSafeCompatible</summary>
        public string? ChargingMode { get; set; }

        /// <summary>Max output power in Watts. Soft to Hard if present on both.</summary>
        public int? MaxOutputWatt { get; set; }

        /// <summary>Port types available (e.g., "USB-A,USB-C"). Soft.</summary>
        public string? PortTypes { get; set; }

        /// <summary>Supported charging protocols (PD/QC/PPS). Soft.</summary>
        public string? ProtocolSupport { get; set; }
        #endregion

        #region Charger Attributes
        /// <summary>Charger kind discriminator. Required: WallCharger | CarCharger | GaNCharger | WirelessCharger | MultiPortHub</summary>
        public string? ChargerKind { get; set; }

        /// <summary>Number of charging ports. Hard Reject.</summary>
        public int? PortCount { get; set; }

        /// <summary>Plug type (EU/UK/US). Soft.</summary>
        public string? PlugType { get; set; }

        /// <summary>Cable included in package. Soft.</summary>
        public bool? CableIncluded { get; set; }

        // Legacy field
        /// <summary>Charger type. Deprecated, use ChargerKind.</summary>
        public string? ChargerType { get; set; }
        #endregion

        #region Cable Attributes
        /// <summary>Cable kind discriminator. Required: ChargeCable | DataCable | VideoCable | AudioCable</summary>
        public string? CableKind { get; set; }

        /// <summary>Connector type at end A (USB-A/USB-C/HDMI/etc.). Hard Reject.</summary>
        public string? ConnectorA { get; set; }

        /// <summary>Connector type at end B (USB-C/Lightning/MicroUSB/etc.). Hard Reject.</summary>
        public string? ConnectorB { get; set; }

        /// <summary>Cable length in centimeters. Hard Reject.</summary>
        public int? LengthCm { get; set; }

        /// <summary>Max power delivery in Watts. Soft.</summary>
        public int? MaxPowerWatt { get; set; }

        /// <summary>Max current in Amps. Soft.</summary>
        public double? MaxCurrentA { get; set; }

        /// <summary>Data transfer rate (USB 2.0/3.0/3.2). Soft.</summary>
        public string? DataRate { get; set; }

        /// <summary>Video standard for video cables (HDMI 2.0/2.1, DP 1.4). Hard Reject if video cable.</summary>
        public string? VideoStandard { get; set; }
        #endregion

        #region Case/Glass (Phone Accessories) Attributes
        /// <summary>Accessory kind discriminator. Required: Case | Glass | LensProtector | Skin</summary>
        public string? AccessoryKind { get; set; }

        /// <summary>Compatible device model (e.g., "iPhone 13 Pro", "Galaxy A54"). Hard Reject.</summary>
        public string? CompatibleDeviceModel { get; set; }

        /// <summary>Case type (Silicone/TPU/Hard/Wallet). Hard Reject for cases.</summary>
        public string? CaseType { get; set; }

        /// <summary>Glass type (Tempered/Privacy/Matte/FullCover). Hard Reject for glass.</summary>
        public string? GlassType { get; set; }

        /// <summary>Coverage type (Full/Partial). Soft.</summary>
        public string? Coverage { get; set; }

        /// <summary>Has MagSafe compatibility. Soft.</summary>
        public bool? HasMagSafe { get; set; }

        /// <summary>Accessory material. Soft.</summary>
        public string? Material { get; set; }

        /// <summary>Pack count (for multi-pack accessories).</summary>
        public int? PackCount { get; set; }
        #endregion

        #region Camera Attributes
        /// <summary>Imaging device kind discriminator. Required: DSLR | Mirrorless | Compact | ActionCam | CCTV | Microscope | Telescope | Binocular</summary>
        public string? ImagingDeviceKind { get; set; }

        /// <summary>Camera resolution in megapixels. Soft.</summary>
        public int? ResolutionMp { get; set; }

        /// <summary>Lens specification. E.g., "18-55mm", "50mm F1.8". Soft.</summary>
        public string? LensSpec { get; set; }

        /// <summary>Image sensor type/size (e.g., "Full Frame", "APS-C"). Soft to Hard.</summary>
        public string? SensorType { get; set; }

        /// <summary>Lens mount type (Canon EF/Sony E/Nikon Z). Soft.</summary>
        public string? MountType { get; set; }

        /// <summary>Max video resolution (4K/1080p). Soft.</summary>
        public string? VideoResolution { get; set; }

        /// <summary>Optical zoom range. Soft.</summary>
        public string? OpticalZoom { get; set; }

        /// <summary>Magnification range for microscopes. Soft.</summary>
        public string? MagnificationRange { get; set; }
        #endregion

        #region Console Attributes
        /// <summary>Console model family (PS5/PS5 Slim/PS5 Pro/Xbox Series X/etc.). Hard Reject.</summary>
        public string? ConsoleModelFamily { get; set; }

        /// <summary>Console edition (Digital/Disc). Hard Reject.</summary>
        public string? Edition { get; set; }

        /// <summary>Console model number (e.g., CFI-2016A). Hard Reject.</summary>
        public string? ModelNumber { get; set; }

        /// <summary>Console region (Europe/USA/Asia). Hard Reject.</summary>
        public string? Region { get; set; }

        /// <summary>Bundle contents description. Soft (variant-level).</summary>
        public string? BundleContents { get; set; }
        #endregion

        #region GoldCoin Attributes
        /// <summary>Asset kind discriminator. Required: Coin | Bar | Bullion | MeltedGold</summary>
        public string? AssetKind { get; set; }

        /// <summary>Coin type (Quarter/Half/Full). Hard Reject.</summary>
        public string? CoinType { get; set; }

        /// <summary>Coin design (Old/New, طرح قدیم/جدید). Hard Reject.</summary>
        public string? Design { get; set; }

        /// <summary>Mint year type (Before 1386 / specific year). Hard Reject.</summary>
        public string? MintYearType { get; set; }

        /// <summary>Issuer (e.g., Bahar Azadi). Hard Reject.</summary>
        public string? Issuer { get; set; }

        /// <summary>Gold weight in grams. Hard Reject if present.</summary>
        public double? WeightGram { get; set; }

        /// <summary>Gold purity (Ayar). E.g., 24, 22, 18. Hard Reject if present.</summary>
        public int? Purity { get; set; }

        /// <summary>Offer type (Cash/Installment). NOT for identity matching - store as metadata only.</summary>
        public string? OfferType { get; set; }
        #endregion

        #region Matching Methods

        /// <summary>
        /// Creates a normalized lookup key for matching.
        /// Format: "brand|model|partnumber" in lowercase.
        /// </summary>
        public string GetLookupKey()
        {
            var key = $"{BrandCode}|{NormalizeModel(Model)}";
            if (!string.IsNullOrEmpty(PartNumber))
            {
                key += $"|{PartNumber.ToLowerInvariant()}";
            }
            return key.ToLowerInvariant();
        }

        /// <summary>
        /// Gets the base match signature (same product identity).
        /// Includes Hard Reject fields only.
        /// </summary>
        public string GetBaseMatchSignature()
        {
            var parts = new List<string> { BrandCode };

            if (!string.IsNullOrEmpty(PartNumber))
                parts.Add(PartNumber);
            else if (!string.IsNullOrEmpty(Model))
                parts.Add(NormalizeModel(Model));

            // Add category-specific discriminator
            var discriminator = GetCategoryDiscriminator();
            if (!string.IsNullOrEmpty(discriminator))
                parts.Add(discriminator);

            return string.Join("|", parts).ToLowerInvariant();
        }

        /// <summary>
        /// Gets the variant match signature (same SKU configuration).
        /// Includes specs that differentiate variants of the same product.
        /// </summary>
        public string GetVariantMatchSignature()
        {
            var parts = new List<string>();

            switch (CategoryCode.ToLowerInvariant())
            {
                case "mobile":
                    if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
                    if (RamGb.HasValue) parts.Add($"{RamGb}R");
                    if (!string.IsNullOrEmpty(Network)) parts.Add(Network);
                    if (!string.IsNullOrEmpty(Color)) parts.Add(Color);
                    break;

                case "laptop":
                    if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
                    if (!string.IsNullOrEmpty(StorageType)) parts.Add(StorageType);
                    if (RamGb.HasValue) parts.Add($"{RamGb}R");
                    if (!string.IsNullOrEmpty(Cpu)) parts.Add(Cpu);
                    break;

                case "tablet":
                    if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
                    if (RamGb.HasValue) parts.Add($"{RamGb}R");
                    if (!string.IsNullOrEmpty(Network)) parts.Add(Network);
                    break;

                case "smartwatch":
                    if (CaseSizeMm.HasValue) parts.Add($"{CaseSizeMm}mm");
                    if (!string.IsNullOrEmpty(Color)) parts.Add(Color);
                    if (!string.IsNullOrEmpty(WatchConnectivity)) parts.Add(WatchConnectivity);
                    break;

                case "powerbank":
                    if (CapacityMah.HasValue) parts.Add($"{CapacityMah}mAh");
                    if (MaxOutputWatt.HasValue) parts.Add($"{MaxOutputWatt}W");
                    break;

                case "charger":
                case "carcharger":
                    if (MaxOutputWatt.HasValue || PowerWatt.HasValue)
                        parts.Add($"{MaxOutputWatt ?? PowerWatt}W");
                    if (PortCount.HasValue) parts.Add($"{PortCount}P");
                    break;

                case "externalhdd":
                    if (CapacityTb.HasValue) parts.Add($"{CapacityTb}TB");
                    else if (CapacityGb.HasValue) parts.Add($"{CapacityGb}GB");
                    if (!string.IsNullOrEmpty(DriveType)) parts.Add(DriveType);
                    break;

                case "console":
                    if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
                    if (!string.IsNullOrEmpty(Edition)) parts.Add(Edition);
                    if (!string.IsNullOrEmpty(Region)) parts.Add(Region);
                    break;

                case "goldcoin":
                    if (!string.IsNullOrEmpty(CoinType)) parts.Add(CoinType);
                    if (!string.IsNullOrEmpty(Design)) parts.Add(Design);
                    if (WeightGram.HasValue) parts.Add($"{WeightGram}g");
                    if (Purity.HasValue) parts.Add($"{Purity}K");
                    break;

                case "cable":
                    if (!string.IsNullOrEmpty(ConnectorA) && !string.IsNullOrEmpty(ConnectorB))
                        parts.Add($"{ConnectorA}-{ConnectorB}");
                    if (LengthCm.HasValue) parts.Add($"{LengthCm}cm");
                    break;

                case "case":
                case "glass":
                    if (!string.IsNullOrEmpty(CompatibleDeviceModel)) parts.Add(CompatibleDeviceModel);
                    if (!string.IsNullOrEmpty(Color)) parts.Add(Color);
                    break;

                default:
                    // Generic
                    if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
                    if (RamGb.HasValue) parts.Add($"{RamGb}R");
                    break;
            }

            return string.Join("-", parts);
        }

        /// <summary>
        /// Gets the category-specific discriminator (ItemKind).
        /// </summary>
        public string? GetCategoryDiscriminator()
        {
            return CategoryCode.ToLowerInvariant() switch
            {
                "tablet" => DeviceKind,
                "keyboard" => PeripheralType,
                "smartwatch" => WearableKind,
                "headphone" or "earphone" => AudioDeviceKind,
                "speaker" => SpeakerKind,
                "powerbank" => ChargingMode,
                "charger" or "carcharger" => ChargerKind,
                "cable" => CableKind,
                "case" or "glass" => AccessoryKind,
                "camera" => ImagingDeviceKind,
                "goldcoin" => AssetKind,
                "externalhdd" => DriveType,
                "console" => Edition,
                _ => null
            };
        }

        /// <summary>
        /// Creates a spec signature for backward compatibility.
        /// </summary>
        [Obsolete("Use GetVariantMatchSignature() instead")]
        public string GetSpecSignature() => GetVariantMatchSignature();

        private static string NormalizeModel(string model)
        {
            if (string.IsNullOrEmpty(model)) return string.Empty;
            var normalized = Regex.Replace(model.Trim(), @"\s+", " ");
            return normalized.ToLowerInvariant();
        }

        #endregion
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
        private Dictionary<string, List<DigikalaReferenceProduct>>? _byPartNumber;

        /// <summary>
        /// Gets products with High confidence only (for training).
        /// </summary>
        public IEnumerable<DigikalaReferenceProduct> GetHighConfidenceProducts()
        {
            return Products.Where(p => p.CategoryConfidence == CategoryConfidence.High);
        }

        /// <summary>
        /// Gets products excluding Low confidence (for matching).
        /// </summary>
        public IEnumerable<DigikalaReferenceProduct> GetMatchableProducts()
        {
            return Products.Where(p => p.CategoryConfidence != CategoryConfidence.Low);
        }

        /// <summary>
        /// Builds internal lookup indexes for fast searching.
        /// </summary>
        public void BuildIndexes()
        {
            _byBrand = new Dictionary<string, List<DigikalaReferenceProduct>>(StringComparer.OrdinalIgnoreCase);
            _byLookupKey = new Dictionary<string, DigikalaReferenceProduct>(StringComparer.OrdinalIgnoreCase);
            _byModelToken = new Dictionary<string, List<DigikalaReferenceProduct>>(StringComparer.OrdinalIgnoreCase);
            _byPartNumber = new Dictionary<string, List<DigikalaReferenceProduct>>(StringComparer.OrdinalIgnoreCase);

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

                // Index by lookup key (brand|model|partnumber)
                var lookupKey = product.GetLookupKey();
                if (!_byLookupKey.ContainsKey(lookupKey))
                {
                    _byLookupKey[lookupKey] = product;
                }

                // Index by part number
                if (!string.IsNullOrEmpty(product.PartNumber))
                {
                    var pnKey = product.PartNumber.ToLowerInvariant();
                    if (!_byPartNumber.TryGetValue(pnKey, out var pnList))
                    {
                        pnList = new List<DigikalaReferenceProduct>();
                        _byPartNumber[pnKey] = pnList;
                    }
                    pnList.Add(product);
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
        /// Finds products by part number.
        /// </summary>
        public IReadOnlyList<DigikalaReferenceProduct> FindByPartNumber(string partNumber)
        {
            EnsureIndexes();
            var key = partNumber.ToLowerInvariant();
            return _byPartNumber!.TryGetValue(key, out var list) ? list : Array.Empty<DigikalaReferenceProduct>();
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
                foreach (var token in tokens.Take(5))
                {
                    if (_byModelToken!.TryGetValue(token, out var tokenProducts))
                    {
                        foreach (var p in tokenProducts.Take(50))
                        {
                            tokenCandidates.Add(p);
                        }
                    }
                }
                candidates = tokenCandidates;
            }

            foreach (var product in candidates)
            {
                // Skip low confidence products
                if (product.CategoryConfidence == CategoryConfidence.Low)
                    continue;

                var score = CalculateMatchScore(title, titleLower, product);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestMatch = product;
                }
            }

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

        /// <summary>
        /// Gets statistics about category confidence distribution.
        /// </summary>
        public (int High, int Medium, int Low) GetConfidenceStats()
        {
            return (
                Products.Count(p => p.CategoryConfidence == CategoryConfidence.High),
                Products.Count(p => p.CategoryConfidence == CategoryConfidence.Medium),
                Products.Count(p => p.CategoryConfidence == CategoryConfidence.Low)
            );
        }

        private void EnsureIndexes()
        {
            if (_byBrand == null || _byLookupKey == null || _byModelToken == null || _byPartNumber == null)
            {
                BuildIndexes();
            }
        }

        private static List<string> ExtractModelTokens(string model)
        {
            if (string.IsNullOrEmpty(model)) return new List<string>();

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

            // Check part number match (highest priority)
            if (!string.IsNullOrEmpty(product.PartNumber) &&
                titleLower.Contains(product.PartNumber.ToLowerInvariant()))
            {
                score += 8;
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
