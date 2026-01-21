namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Chargers and Adapters.
/// </summary>
public sealed class ChargerFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Charger kind. Required: WallCharger | CarCharger | WirelessCharger | LaptopAdapter</summary>
    public string ChargerKind { get; set; } = "WallCharger";

    /// <summary>Total output power in Watts. Hard Reject.</summary>
    public int? PowerWatt { get; set; }

    /// <summary>Number of ports. Hard Reject.</summary>
    public int? PortCount { get; set; }

    /// <summary>Port types (USB-A/USB-C/Lightning). Hard Reject.</summary>
    public string? PortTypes { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Supported protocols (PD/QC/PPS/GaN).</summary>
    public string? ProtocolSupport { get; set; }

    /// <summary>Has foldable plug.</summary>
    public bool? FoldablePlug { get; set; }

    /// <summary>Is GaN technology.</summary>
    public bool? IsGaN { get; set; }

    /// <summary>Input voltage range.</summary>
    public string? InputVoltage { get; set; }
    #endregion

    public override string? GetDiscriminator() => ChargerKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (PowerWatt.HasValue) parts.Add($"{PowerWatt}W");
        if (PortCount.HasValue) parts.Add($"{PortCount}Port");
        if (!string.IsNullOrEmpty(PortTypes)) parts.Add(PortTypes);
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["ChargerKind"] = ChargerKind,
        ["PowerWatt"] = PowerWatt,
        ["PortCount"] = PortCount,
        ["PortTypes"] = PortTypes,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["ProtocolSupport"] = ProtocolSupport,
        ["FoldablePlug"] = FoldablePlug,
        ["IsGaN"] = IsGaN,
        ["InputVoltage"] = InputVoltage,
    };
}
