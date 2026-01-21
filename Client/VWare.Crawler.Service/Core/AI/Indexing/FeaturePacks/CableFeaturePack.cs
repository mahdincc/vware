namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Cables and Adapters.
/// </summary>
public sealed class CableFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Cable kind. Required: ChargingCable | DataCable | AudioCable | VideoAdapter | OTGAdapter</summary>
    public string CableKind { get; set; } = "ChargingCable";

    /// <summary>Connector at device end (USB-C/Lightning/MicroUSB). Hard Reject.</summary>
    public string? ConnectorEnd { get; set; }

    /// <summary>Connector at source end (USB-A/USB-C). Hard Reject.</summary>
    public string? ConnectorSource { get; set; }

    /// <summary>Cable length in meters. Hard Reject.</summary>
    public double? LengthM { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Max power delivery in Watts.</summary>
    public int? MaxPowerWatt { get; set; }

    /// <summary>Data transfer speed (USB 2.0/3.0/3.2).</summary>
    public string? DataSpeed { get; set; }

    /// <summary>Is braided/reinforced.</summary>
    public bool? IsBraided { get; set; }

    /// <summary>Supports video output.</summary>
    public bool? SupportsVideo { get; set; }

    /// <summary>Video resolution supported (4K/8K).</summary>
    public string? VideoResolution { get; set; }
    #endregion

    public override string? GetDiscriminator() => CableKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(ConnectorEnd)) parts.Add(ConnectorEnd);
        if (!string.IsNullOrEmpty(ConnectorSource)) parts.Add($"to{ConnectorSource}");
        if (LengthM.HasValue) parts.Add($"{LengthM}m");
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["CableKind"] = CableKind,
        ["ConnectorEnd"] = ConnectorEnd,
        ["ConnectorSource"] = ConnectorSource,
        ["LengthM"] = LengthM,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["MaxPowerWatt"] = MaxPowerWatt,
        ["DataSpeed"] = DataSpeed,
        ["IsBraided"] = IsBraided,
        ["SupportsVideo"] = SupportsVideo,
        ["VideoResolution"] = VideoResolution,
    };
}
