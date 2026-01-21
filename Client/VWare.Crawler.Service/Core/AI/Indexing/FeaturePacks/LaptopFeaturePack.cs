namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Laptops.
/// </summary>
public sealed class LaptopFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>CPU model (e.g., "Core i7 13650HX", "M4"). Hard Reject.</summary>
    public string? Cpu { get; set; }

    /// <summary>RAM in GB. Hard Reject.</summary>
    public int? RamGb { get; set; }

    /// <summary>Storage capacity in GB. Hard Reject.</summary>
    public int? StorageGb { get; set; }

    /// <summary>Storage type (SSD/HDD/eMMC/NVMe). Hard Reject.</summary>
    public string? StorageType { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Screen size in inches.</summary>
    public double? ScreenSizeInch { get; set; }

    /// <summary>Display resolution (FHD/QHD/4K).</summary>
    public string? Resolution { get; set; }

    /// <summary>RAM type (DDR5/LPDDR5).</summary>
    public string? RamType { get; set; }

    /// <summary>GPU model (RTX 5090, etc.).</summary>
    public string? Gpu { get; set; }

    /// <summary>Storage interface (NVMe/SATA).</summary>
    public string? StorageInterface { get; set; }

    /// <summary>Panel type (IPS/TN/OLED).</summary>
    public string? PanelType { get; set; }

    /// <summary>Refresh rate in Hz.</summary>
    public int? RefreshRateHz { get; set; }
    #endregion

    public override string? GetDiscriminator() => null; // Laptop doesn't need discriminator

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
        if (!string.IsNullOrEmpty(StorageType)) parts.Add(StorageType);
        if (RamGb.HasValue) parts.Add($"{RamGb}R");
        if (!string.IsNullOrEmpty(Cpu)) parts.Add(Cpu);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["Cpu"] = Cpu,
        ["RamGb"] = RamGb,
        ["StorageGb"] = StorageGb,
        ["StorageType"] = StorageType,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["ScreenSizeInch"] = ScreenSizeInch,
        ["Resolution"] = Resolution,
        ["RamType"] = RamType,
        ["Gpu"] = Gpu,
        ["StorageInterface"] = StorageInterface,
        ["PanelType"] = PanelType,
        ["RefreshRateHz"] = RefreshRateHz,
    };
}
