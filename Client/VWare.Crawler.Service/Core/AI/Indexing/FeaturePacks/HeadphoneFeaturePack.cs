namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Headphones and Earphones.
/// </summary>
public sealed class HeadphoneFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Audio device kind. Required: TWS | Neckband | OnEar | OverEar | WiredEarphone | GamingHeadset</summary>
    public string AudioDeviceKind { get; set; } = "TWS";

    /// <summary>Connection type (Wired/Bluetooth/2.4GHz).</summary>
    public string ConnectionType { get; set; } = "Bluetooth";

    /// <summary>Connector type for wired (3.5mm/USB-C/Lightning). Hard Reject if wired.</summary>
    public string? ConnectorType { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Bluetooth version (5.0, 5.3). Soft to Hard if present on both.</summary>
    public string? BluetoothVersion { get; set; }

    /// <summary>Has Active Noise Cancellation.</summary>
    public bool? HasANC { get; set; }

    /// <summary>Has built-in microphone.</summary>
    public bool? HasMicrophone { get; set; }

    /// <summary>Supported audio codecs (AAC/SBC/LDAC/aptX).</summary>
    public string? AudioCodec { get; set; }

    /// <summary>Battery life in hours.</summary>
    public int? BatteryLifeHours { get; set; }
    #endregion

    public override string? GetDiscriminator() => AudioDeviceKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        parts.Add(ConnectionType);
        if (!string.IsNullOrEmpty(ConnectorType)) parts.Add(ConnectorType);
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["AudioDeviceKind"] = AudioDeviceKind,
        ["ConnectionType"] = ConnectionType,
        ["ConnectorType"] = ConnectorType,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["BluetoothVersion"] = BluetoothVersion,
        ["HasANC"] = HasANC,
        ["HasMicrophone"] = HasMicrophone,
        ["AudioCodec"] = AudioCodec,
        ["BatteryLifeHours"] = BatteryLifeHours,
    };
}
