namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Smartwatches and Wearables.
/// </summary>
public sealed class SmartwatchFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Wearable kind discriminator. Required: Smartwatch | FitnessBand | Pedometer | SmartRing | MedicalWearable</summary>
    public string WearableKind { get; set; } = "Smartwatch";

    /// <summary>Compatible OS (Android/iOS/Both). Soft to Hard if present on both.</summary>
    public string? CompatibleOS { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Case size in mm (41, 45, etc.).</summary>
    public int? CaseSizeMm { get; set; }

    /// <summary>Connectivity (Bluetooth/LTE/WiFi).</summary>
    public string? Connectivity { get; set; }

    /// <summary>Band type (Silicone/Leather/Metal).</summary>
    public string? BandType { get; set; }

    /// <summary>Water resistance rating (5ATM, IP68).</summary>
    public string? WaterResistanceRating { get; set; }

    /// <summary>Has GPS.</summary>
    public bool? HasGPS { get; set; }

    /// <summary>Has NFC.</summary>
    public bool? HasNFC { get; set; }

    /// <summary>Screen size in inches.</summary>
    public double? ScreenSizeInch { get; set; }
    #endregion

    public override string? GetDiscriminator() => WearableKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (CaseSizeMm.HasValue) parts.Add($"{CaseSizeMm}mm");
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);
        if (!string.IsNullOrEmpty(Connectivity)) parts.Add(Connectivity);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["WearableKind"] = WearableKind,
        ["CompatibleOS"] = CompatibleOS,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["CaseSizeMm"] = CaseSizeMm,
        ["Connectivity"] = Connectivity,
        ["BandType"] = BandType,
        ["WaterResistanceRating"] = WaterResistanceRating,
        ["HasGPS"] = HasGPS,
        ["HasNFC"] = HasNFC,
        ["ScreenSizeInch"] = ScreenSizeInch,
    };
}
