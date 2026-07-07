namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Mobile phones.
/// </summary>
public sealed class MobileFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Storage capacity in GB. Hard Reject.</summary>
    public int? StorageGb { get; set; }

    /// <summary>RAM in GB. Hard Reject.</summary>
    public int? RamGb { get; set; }

    /// <summary>Network type (4G/5G). Hard Reject.</summary>
    public string? Network { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>SIM count (Single/Dual).</summary>
    public string? SimCount { get; set; }

    /// <summary>Screen size in inches.</summary>
    public double? ScreenSizeInch { get; set; }

    /// <summary>Display resolution.</summary>
    public string? Resolution { get; set; }

    /// <summary>Chipset/SoC name.</summary>
    public string? Chipset { get; set; }

    /// <summary>Battery capacity in mAh.</summary>
    public int? BatteryCapacityMah { get; set; }

    /// <summary>Region/pack version (Global/China/Vietnam/India). Hard Reject.</summary>
    public string? Region { get; set; }
    #endregion

    public override string? GetDiscriminator() => null; // Mobile doesn't need discriminator

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
        if (RamGb.HasValue) parts.Add($"{RamGb}R");
        if (!string.IsNullOrEmpty(Network)) parts.Add(Network);
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);
        if (!string.IsNullOrEmpty(Region)) parts.Add(Region);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["StorageGb"] = StorageGb,
        ["RamGb"] = RamGb,
        ["Network"] = Network,
        ["Region"] = Region,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["SimCount"] = SimCount,
        ["ScreenSizeInch"] = ScreenSizeInch,
        ["Resolution"] = Resolution,
        ["Chipset"] = Chipset,
        ["BatteryCapacityMah"] = BatteryCapacityMah,
    };
}
