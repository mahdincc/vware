using Domains.Enums;

namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Factory for creating category-specific feature packs.
/// </summary>
public static class FeaturePackFactory
{
    /// <summary>
    /// Creates an empty feature pack for the specified category.
    /// </summary>
    public static BaseFeaturePack Create(string categoryCode)
    {
        return categoryCode.ToLowerInvariant() switch
        {
            "mobile" => new MobileFeaturePack(),
            "laptop" => new LaptopFeaturePack(),
            "tablet" => new TabletFeaturePack(),
            "smartwatch" => new SmartwatchFeaturePack(),
            "headphone" or "earphone" or "tws" => new HeadphoneFeaturePack(),
            "powerbank" => new PowerBankFeaturePack(),
            "console" => new ConsoleFeaturePack(),
            "goldcoin" => new GoldCoinFeaturePack(),
            "externalhdd" or "externalSSD" => new ExternalHddFeaturePack(),
            "charger" or "adapter" => new ChargerFeaturePack(),
            "cable" => new CableFeaturePack(),
            "case" or "glass" or "cover" or "caseglass" => new CaseGlassFeaturePack(),
            "camera" => new CameraFeaturePack(),
            "speaker" or "soundbar" => new SpeakerFeaturePack(),
            "keyboard" or "mouse" or "keyboardmouse" => new KeyboardMouseFeaturePack(),
            _ => throw new ArgumentException($"Unknown category: {categoryCode}", nameof(categoryCode))
        };
    }

    /// <summary>
    /// Converts a DigikalaReferenceProduct to a category-specific feature pack.
    /// </summary>
    public static BaseFeaturePack FromDigikalaProduct(DigikalaReferenceProduct product)
    {
        var pack = Create(product.CategoryCode);

        // Copy base fields
        pack.ProductId = product.ProductId;
        pack.Url = product.Url;
        pack.BrandCode = product.BrandCode;
        pack.BrandFa = product.BrandFa;
        pack.BrandEn = product.BrandEn;
        pack.Model = product.Model;
        pack.PartNumber = product.PartNumber;
        pack.Variant = product.Variant;
        pack.Color = product.Color;
        pack.TitleFa = product.TitleFa;
        pack.TitleEn = product.TitleEn;
        pack.CategoryCode = product.CategoryCode;
        pack.CategorySlug = product.CategorySlug;
        pack.CategoryConfidence = product.CategoryConfidence;

        // Copy category-specific fields
        switch (pack)
        {
            case MobileFeaturePack mobile:
                mobile.StorageGb = product.StorageGb;
                mobile.RamGb = product.RamGb;
                mobile.Network = product.Network;
                mobile.SimCount = product.SimCount;
                mobile.ScreenSizeInch = product.ScreenSizeInch;
                mobile.Resolution = product.Resolution;
                mobile.Chipset = product.Chipset;
                mobile.BatteryCapacityMah = product.BatteryCapacityMah;
                mobile.Region = product.Region;
                break;

            case LaptopFeaturePack laptop:
                laptop.Cpu = product.Cpu;
                laptop.RamGb = product.RamGb;
                laptop.StorageGb = product.StorageGb;
                laptop.StorageType = product.StorageType;
                laptop.ScreenSizeInch = product.ScreenSizeInch;
                laptop.Resolution = product.Resolution;
                laptop.RamType = product.RamType;
                laptop.Gpu = product.Gpu;
                laptop.StorageInterface = product.StorageInterface;
                laptop.PanelType = product.PanelType;
                laptop.RefreshRateHz = product.RefreshRateHz;
                break;

            case TabletFeaturePack tablet:
                tablet.DeviceKind = product.DeviceKind ?? "Tablet";
                tablet.StorageGb = product.StorageGb;
                tablet.RamGb = product.RamGb;
                tablet.Network = product.Network;
                tablet.ScreenSizeInch = product.ScreenSizeInch;
                tablet.ScreenTech = product.ScreenTech;
                tablet.HasStylus = product.HasStylus;
                tablet.Resolution = product.Resolution;
                break;

            case SmartwatchFeaturePack smartwatch:
                smartwatch.WearableKind = product.WearableKind ?? "Smartwatch";
                smartwatch.CompatibleOS = product.CompatibleOS;
                smartwatch.CaseSizeMm = product.CaseSizeMm ?? product.SizeMm;
                smartwatch.Connectivity = product.WatchConnectivity;
                smartwatch.BandType = product.BandType;
                smartwatch.WaterResistanceRating = product.WaterResistanceRating;
                smartwatch.HasGPS = product.HasGPS;
                smartwatch.HasNFC = product.HasNFC;
                smartwatch.ScreenSizeInch = product.ScreenSizeInch;
                break;

            case HeadphoneFeaturePack headphone:
                headphone.AudioDeviceKind = product.AudioDeviceKind ?? "TWS";
                headphone.ConnectionType = product.ConnectionType ?? "Bluetooth";
                headphone.ConnectorType = product.ConnectorType;
                headphone.BluetoothVersion = product.BluetoothVersion;
                headphone.HasANC = product.HasANC;
                headphone.HasMicrophone = product.HasMicrophone;
                headphone.AudioCodec = product.AudioCodec;
                headphone.BatteryLifeHours = product.BatteryLifeHours;
                break;

            case PowerBankFeaturePack powerbank:
                powerbank.ChargingMode = product.ChargingMode ?? "WiredOnly";
                powerbank.CapacityMah = product.CapacityMah;
                powerbank.MaxOutputWatt = product.MaxOutputWatt ?? product.PowerWatt;
                powerbank.PortTypes = product.PortTypes;
                powerbank.PortCount = product.PortCount;
                powerbank.ProtocolSupport = product.ProtocolSupport;
                break;

            case ConsoleFeaturePack console:
                console.ConsoleModelFamily = product.ConsoleModelFamily;
                console.Edition = product.Edition;
                console.StorageGb = product.StorageGb;
                console.Region = product.Region;
                console.ModelNumber = product.ModelNumber;
                console.BundleContents = product.BundleContents;
                break;

            case GoldCoinFeaturePack goldcoin:
                goldcoin.AssetKind = product.AssetKind ?? "Coin";
                goldcoin.CoinType = product.CoinType;
                goldcoin.Design = product.Design;
                goldcoin.MintYearType = product.MintYearType;
                goldcoin.Issuer = product.Issuer;
                goldcoin.WeightGram = product.WeightGram;
                goldcoin.Purity = product.Purity;
                goldcoin.OfferType = product.OfferType;
                break;

            case ExternalHddFeaturePack externalhdd:
                externalhdd.DriveType = product.DriveType ?? "HDD";
                externalhdd.CapacityTb = product.CapacityTb;
                externalhdd.CapacityGb = product.CapacityGb;
                externalhdd.UsbInterface = product.UsbInterface;
                externalhdd.FormFactor = product.FormFactor;
                externalhdd.IsRugged = product.IsRugged;
                break;

            case ChargerFeaturePack charger:
                charger.ChargerKind = product.ChargerKind ?? "WallCharger";
                charger.PowerWatt = product.MaxOutputWatt ?? product.PowerWatt;
                charger.PortCount = product.PortCount;
                charger.PortTypes = product.PortTypes;
                charger.ProtocolSupport = product.ProtocolSupport;
                break;

            case CableFeaturePack cable:
                cable.CableKind = product.CableKind ?? "ChargingCable";
                cable.ConnectorEnd = product.ConnectorB;
                cable.ConnectorSource = product.ConnectorA;
                cable.LengthM = product.LengthCm.HasValue ? product.LengthCm.Value / 100.0 : null;
                cable.MaxPowerWatt = product.MaxPowerWatt;
                cable.DataSpeed = product.DataRate;
                break;

            case CaseGlassFeaturePack caseGlass:
                caseGlass.AccessoryKind = product.AccessoryKind ?? "Case";
                caseGlass.CompatibleModel = product.CompatibleDeviceModel;
                caseGlass.Material = product.Material;
                caseGlass.GlassType = product.GlassType;
                caseGlass.HasMagSafe = product.HasMagSafe;
                caseGlass.Coverage = product.Coverage;
                break;

            case CameraFeaturePack camera:
                camera.CameraKind = product.ImagingDeviceKind ?? "Mirrorless";
                camera.SensorSize = product.SensorType;
                camera.Megapixels = product.ResolutionMp;
                camera.LensMount = product.MountType;
                camera.KitLens = product.LensSpec;
                camera.VideoResolution = product.VideoResolution;
                break;

            case SpeakerFeaturePack speaker:
                speaker.SpeakerKind = product.SpeakerKind ?? "PortableSpeaker";
                speaker.PowerWatt = product.PowerRmsWatt ?? product.PowerWatt;
                speaker.ConnectionType = product.ConnectionType;
                speaker.WaterResistance = product.WaterResistanceRating;
                speaker.BatteryLifeHours = product.BatteryLifeHours;
                break;

            case KeyboardMouseFeaturePack keyboardMouse:
                keyboardMouse.InputDeviceKind = product.PeripheralType ?? "Keyboard";
                keyboardMouse.ConnectionType = product.ConnectionType;
                keyboardMouse.SwitchType = product.SwitchType;
                keyboardMouse.LayoutSize = product.KeyboardSize;
                keyboardMouse.MaxDPI = product.DpiMax;
                keyboardMouse.LanguageLayout = product.Layout;
                break;
        }

        return pack;
    }

    /// <summary>
    /// Converts a SupplierProduct to a category-specific feature pack.
    /// </summary>
    public static BaseFeaturePack FromSupplierProduct(SupplierProduct product)
    {
        var pack = Create(product.CategoryCode);

        // Copy base fields
        pack.Url = product.Url;
        pack.BrandCode = product.BrandCode;
        pack.BrandFa = product.Brand ?? string.Empty;
        pack.Model = product.Model ?? string.Empty;
        pack.PartNumber = product.PartNumber;
        pack.Color = product.Color;
        pack.TitleFa = product.TitleFa;
        pack.TitleEn = product.TitleEn ?? string.Empty;
        pack.CategoryCode = product.CategoryCode;

        // Copy category-specific fields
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
                laptop.Cpu = product.Cpu;
                laptop.RamGb = product.RamGb;
                laptop.StorageGb = product.StorageGb;
                laptop.StorageType = product.StorageType;
                laptop.RamType = product.RamType;
                laptop.ScreenSizeInch = product.ScreenSizeInch;
                laptop.Gpu = product.Gpu;
                laptop.PanelType = product.PanelType;
                break;

            case TabletFeaturePack tablet:
                tablet.DeviceKind = product.DeviceKind ?? "Tablet";
                tablet.StorageGb = product.StorageGb;
                tablet.RamGb = product.RamGb;
                tablet.Network = product.Network;
                tablet.ScreenSizeInch = product.ScreenSizeInch;
                break;

            case SmartwatchFeaturePack smartwatch:
                smartwatch.WearableKind = product.WearableKind ?? "Smartwatch";
                smartwatch.CaseSizeMm = product.CaseSizeMm;
                smartwatch.Connectivity = product.Connectivity;
                break;

            case HeadphoneFeaturePack headphone:
                headphone.AudioDeviceKind = product.AudioDeviceKind ?? "TWS";
                headphone.ConnectionType = product.ConnectionType ?? "Bluetooth";
                headphone.HasANC = product.HasANC ?? false;
                break;

            case PowerBankFeaturePack powerbank:
                powerbank.ChargingMode = product.ChargingMode ?? "WiredOnly";
                powerbank.CapacityMah = product.CapacityMah;
                powerbank.MaxOutputWatt = product.MaxOutputWatt;
                break;

            case ConsoleFeaturePack console:
                console.ConsoleModelFamily = product.ConsoleModelFamily;
                console.Edition = product.Edition;
                console.StorageGb = product.StorageGb;
                console.Region = product.Region;
                console.ModelNumber = product.ModelNumber;
                break;

            case GoldCoinFeaturePack goldcoin:
                goldcoin.AssetKind = product.AssetKind ?? "Coin";
                goldcoin.CoinType = product.CoinType;
                goldcoin.Design = product.Design;
                goldcoin.Issuer = product.Issuer;
                goldcoin.WeightGram = product.WeightGram;
                goldcoin.Purity = product.Purity;
                break;

            case ExternalHddFeaturePack externalhdd:
                externalhdd.DriveType = product.DriveType ?? "HDD";
                externalhdd.CapacityTb = product.CapacityTb;
                externalhdd.CapacityGb = product.CapacityGb;
                externalhdd.UsbInterface = product.UsbInterface;
                break;

            case ChargerFeaturePack charger:
                charger.ChargerKind = product.ChargerKind ?? "WallCharger";
                charger.PowerWatt = product.PowerWatt;
                charger.PortCount = product.PortCount;
                charger.IsGaN = product.IsGaN ?? false;
                break;

            case CableFeaturePack cable:
                cable.CableKind = product.CableKind ?? "ChargingCable";
                cable.ConnectorEnd = product.ConnectorEnd;
                cable.ConnectorSource = product.ConnectorSource;
                cable.LengthM = product.LengthM;
                break;

            case CaseGlassFeaturePack caseGlass:
                caseGlass.AccessoryKind = product.AccessoryKind ?? "Case";
                caseGlass.CompatibleModel = product.CompatibleModel;
                caseGlass.Material = product.Material;
                break;

            case CameraFeaturePack camera:
                camera.CameraKind = product.CameraKind ?? "Mirrorless";
                camera.Megapixels = product.Megapixels;
                camera.BodyOnly = product.BodyOnly ?? false;
                break;

            case SpeakerFeaturePack speaker:
                speaker.SpeakerKind = product.SpeakerKind ?? "PortableSpeaker";
                speaker.PowerWatt = product.PowerWatt;
                speaker.ConnectionType = product.ConnectionType;
                break;

            case KeyboardMouseFeaturePack keyboardMouse:
                keyboardMouse.InputDeviceKind = product.InputDeviceKind ?? "Keyboard";
                keyboardMouse.ConnectionType = product.ConnectionType;
                keyboardMouse.IsMechanical = product.IsMechanical ?? false;
                keyboardMouse.MaxDPI = product.MaxDPI;
                break;
        }

        return pack;
    }

    /// <summary>
    /// Converts a SnappShopReferenceProduct to a category-specific feature pack.
    /// This enables SnappShop products to be used as match sources.
    /// </summary>
    public static BaseFeaturePack FromSnappShopProduct(SnappShopReferenceProduct product)
    {
        var pack = Create(product.CategoryCode);

        // Copy base fields
        pack.Url = product.Url;
        pack.BrandCode = product.BrandCode;
        pack.BrandFa = product.Brand ?? string.Empty;
        pack.Model = product.Model ?? string.Empty;
        pack.PartNumber = product.PartNumber;
        pack.Color = product.Color;
        pack.TitleFa = product.TitleFa;
        pack.TitleEn = product.TitleEn ?? string.Empty;
        pack.CategoryCode = product.CategoryCode;

        // Copy category-specific fields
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
                laptop.Cpu = product.Cpu;
                laptop.RamGb = product.RamGb;
                laptop.StorageGb = product.StorageGb;
                laptop.StorageType = product.StorageType;
                laptop.RamType = product.RamType;
                laptop.ScreenSizeInch = product.ScreenSizeInch;
                laptop.Gpu = product.Gpu;
                laptop.PanelType = product.PanelType;
                break;

            case TabletFeaturePack tablet:
                tablet.DeviceKind = product.DeviceKind ?? "Tablet";
                tablet.StorageGb = product.StorageGb;
                tablet.RamGb = product.RamGb;
                tablet.Network = product.Network;
                break;

            case SmartwatchFeaturePack smartwatch:
                smartwatch.WearableKind = product.WearableKind ?? "Smartwatch";
                smartwatch.CaseSizeMm = product.CaseSizeMm;
                smartwatch.Connectivity = product.Connectivity;
                break;

            case HeadphoneFeaturePack headphone:
                headphone.AudioDeviceKind = product.AudioDeviceKind ?? "TWS";
                headphone.ConnectionType = product.ConnectionType ?? "Bluetooth";
                headphone.HasANC = product.HasANC ?? false;
                break;

            case PowerBankFeaturePack powerbank:
                powerbank.ChargingMode = product.ChargingMode ?? "WiredOnly";
                powerbank.CapacityMah = product.CapacityMah;
                powerbank.MaxOutputWatt = product.MaxOutputWatt;
                break;

            case ConsoleFeaturePack console:
                console.ConsoleModelFamily = product.ConsoleModelFamily;
                console.Edition = product.Edition;
                console.StorageGb = product.StorageGb;
                console.Region = product.Region;
                console.ModelNumber = product.ModelNumber;
                break;

            case GoldCoinFeaturePack goldcoin:
                goldcoin.AssetKind = product.AssetKind ?? "Coin";
                goldcoin.CoinType = product.CoinType;
                goldcoin.Design = product.Design;
                goldcoin.Issuer = product.Issuer;
                goldcoin.WeightGram = product.WeightGram;
                goldcoin.Purity = product.Purity;
                break;

            case ExternalHddFeaturePack externalhdd:
                externalhdd.DriveType = product.DriveType ?? "HDD";
                externalhdd.CapacityTb = product.CapacityTb;
                externalhdd.CapacityGb = product.CapacityGb;
                externalhdd.UsbInterface = product.UsbInterface;
                break;

            case ChargerFeaturePack charger:
                charger.ChargerKind = product.ChargerKind ?? "WallCharger";
                charger.PowerWatt = product.PowerWatt;
                charger.PortCount = product.PortCount;
                charger.IsGaN = product.IsGaN ?? false;
                break;

            case CableFeaturePack cable:
                cable.CableKind = product.CableKind ?? "ChargingCable";
                cable.ConnectorEnd = product.ConnectorEnd;
                cable.ConnectorSource = product.ConnectorSource;
                cable.LengthM = product.LengthM;
                break;

            case CaseGlassFeaturePack caseGlass:
                caseGlass.AccessoryKind = product.AccessoryKind ?? "Case";
                caseGlass.CompatibleModel = product.CompatibleModel;
                caseGlass.Material = product.Material;
                break;

            case CameraFeaturePack camera:
                camera.CameraKind = product.CameraKind ?? "Mirrorless";
                camera.Megapixels = product.Megapixels;
                camera.BodyOnly = product.BodyOnly ?? false;
                break;

            case SpeakerFeaturePack speaker:
                speaker.SpeakerKind = product.SpeakerKind ?? "PortableSpeaker";
                speaker.PowerWatt = product.PowerWatt;
                speaker.ConnectionType = product.ConnectionType;
                break;

            case KeyboardMouseFeaturePack keyboardMouse:
                keyboardMouse.InputDeviceKind = product.InputDeviceKind ?? "Keyboard";
                keyboardMouse.ConnectionType = product.ConnectionType;
                keyboardMouse.IsMechanical = product.IsMechanical ?? false;
                keyboardMouse.MaxDPI = product.MaxDPI;
                break;
        }

        return pack;
    }

    /// <summary>
    /// Converts a Mobile140ReferenceProduct to a category-specific feature pack.
    /// This enables Mobile140 products to be used as match targets.
    /// </summary>
    public static BaseFeaturePack FromMobile140Product(Mobile140ReferenceProduct product)
    {
        var pack = Create(product.CategoryCode);

        // Copy base fields
        pack.ProductId = product.ProductId;
        pack.Url = product.Url;
        pack.BrandCode = product.BrandCode;
        pack.BrandFa = product.BrandCode ?? string.Empty; // Use BrandCode as fallback
        pack.Model = product.Model ?? string.Empty;
        pack.TitleFa = product.TitleFa;
        pack.TitleEn = product.TitleEn ?? string.Empty;
        pack.CategoryCode = product.CategoryCode;
        pack.CategoryConfidence = product.CategoryConfidence;

        // Copy category-specific fields
        switch (pack)
        {
            case MobileFeaturePack mobile:
                mobile.StorageGb = product.StorageGb;
                mobile.RamGb = product.RamGb;
                mobile.Network = product.Network;
                mobile.Region = product.Region;
                break;

            case LaptopFeaturePack laptop:
                laptop.Cpu = product.Cpu;
                laptop.RamGb = product.RamGb;
                laptop.StorageGb = product.StorageGb;
                laptop.Gpu = product.Gpu;
                laptop.ScreenSizeInch = product.ScreenSizeInch;
                break;

            case TabletFeaturePack tablet:
                tablet.DeviceKind = "Tablet";
                tablet.StorageGb = product.StorageGb;
                tablet.RamGb = product.RamGb;
                tablet.ScreenSizeInch = product.ScreenSizeInch;
                break;

            case SmartwatchFeaturePack smartwatch:
                smartwatch.WearableKind = "Smartwatch";
                smartwatch.CaseSizeMm = product.CaseSizeMm;
                break;

            case HeadphoneFeaturePack headphone:
                headphone.AudioDeviceKind = product.AudioDeviceKind ?? "TWS";
                headphone.ConnectionType = "Bluetooth";
                headphone.HasANC = product.HasANC ?? false;
                break;

            case PowerBankFeaturePack powerbank:
                powerbank.ChargingMode = "WiredOnly";
                powerbank.CapacityMah = product.CapacityMah;
                break;

            case ConsoleFeaturePack console:
                // No specific fields extracted yet
                break;

            case GoldCoinFeaturePack goldcoin:
                goldcoin.AssetKind = "Coin";
                break;

            case ExternalHddFeaturePack externalhdd:
                externalhdd.DriveType = "HDD";
                break;

            case ChargerFeaturePack charger:
                charger.ChargerKind = "WallCharger";
                break;

            case CableFeaturePack cable:
                cable.CableKind = "ChargingCable";
                break;

            case CaseGlassFeaturePack caseGlass:
                caseGlass.AccessoryKind = "Case";
                break;

            case CameraFeaturePack camera:
                camera.CameraKind = "Mirrorless";
                break;

            case SpeakerFeaturePack speaker:
                speaker.SpeakerKind = "PortableSpeaker";
                break;

            case KeyboardMouseFeaturePack keyboardMouse:
                keyboardMouse.InputDeviceKind = "Keyboard";
                break;
        }

        return pack;
    }

    /// <summary>
    /// Gets supported category codes.
    /// </summary>
    public static IReadOnlyList<string> GetSupportedCategories() => new[]
    {
        "Mobile", "Laptop", "Tablet", "Smartwatch",
        "Headphone", "Earphone", "PowerBank", "Console",
        "GoldCoin", "ExternalHDD", "Charger", "Cable",
        "Case", "Glass", "Camera", "Speaker",
        "Keyboard", "Mouse"
    };

    /// <summary>
    /// Checks if a category is supported.
    /// </summary>
    public static bool IsSupported(string categoryCode)
    {
        try
        {
            Create(categoryCode);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
