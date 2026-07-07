namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Tablets.
/// </summary>
public sealed class TabletFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Device kind discriminator. Required: Tablet | EReader | DigitalPaper | WritingTablet</summary>
    public string DeviceKind { get; set; } = "Tablet";

    /// <summary>Storage capacity in GB.</summary>
    public int? StorageGb { get; set; }

    /// <summary>RAM in GB.</summary>
    public int? RamGb { get; set; }

    /// <summary>Network type (WiFi/LTE).</summary>
    public string? Network { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Screen size in inches.</summary>
    public double? ScreenSizeInch { get; set; }

    /// <summary>Screen technology (E-ink/LCD/OLED).</summary>
    public string? ScreenTech { get; set; }

    /// <summary>Has stylus support.</summary>
    public bool? HasStylus { get; set; }

    /// <summary>Display resolution.</summary>
    public string? Resolution { get; set; }
    #endregion

    public override string? GetDiscriminator() => DeviceKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
        if (RamGb.HasValue) parts.Add($"{RamGb}R");
        if (!string.IsNullOrEmpty(Network)) parts.Add(Network);
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["DeviceKind"] = DeviceKind,
        ["StorageGb"] = StorageGb,
        ["RamGb"] = RamGb,
        ["Network"] = Network,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["ScreenSizeInch"] = ScreenSizeInch,
        ["ScreenTech"] = ScreenTech,
        ["HasStylus"] = HasStylus,
        ["Resolution"] = Resolution,
    };
}
