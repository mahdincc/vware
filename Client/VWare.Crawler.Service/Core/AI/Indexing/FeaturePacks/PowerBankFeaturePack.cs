namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Power Banks.
/// </summary>
public sealed class PowerBankFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Charging mode. Required: WiredOnly | WirelessQi | MagSafeCompatible</summary>
    public string ChargingMode { get; set; } = "WiredOnly";

    /// <summary>Capacity in mAh. Hard Reject.</summary>
    public int? CapacityMah { get; set; }

    /// <summary>Max output power in Watts. Soft to Hard if present on both.</summary>
    public int? MaxOutputWatt { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Port types (USB-A, USB-C).</summary>
    public string? PortTypes { get; set; }

    /// <summary>Number of ports.</summary>
    public int? PortCount { get; set; }

    /// <summary>Supported protocols (PD/QC/PPS).</summary>
    public string? ProtocolSupport { get; set; }
    #endregion

    public override string? GetDiscriminator() => ChargingMode;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (CapacityMah.HasValue) parts.Add($"{CapacityMah}mAh");
        if (MaxOutputWatt.HasValue) parts.Add($"{MaxOutputWatt}W");
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["ChargingMode"] = ChargingMode,
        ["CapacityMah"] = CapacityMah,
        ["MaxOutputWatt"] = MaxOutputWatt,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["PortTypes"] = PortTypes,
        ["PortCount"] = PortCount,
        ["ProtocolSupport"] = ProtocolSupport,
    };
}
