namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Speakers and Sound Systems.
/// </summary>
public sealed class SpeakerFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Speaker kind. Required: PortableSpeaker | Soundbar | HomeSpeaker | SmartSpeaker | PartyBox</summary>
    public string SpeakerKind { get; set; } = "PortableSpeaker";

    /// <summary>Total power output in Watts. Hard Reject.</summary>
    public int? PowerWatt { get; set; }

    /// <summary>Connection type (Bluetooth/WiFi/Wired). Hard Reject.</summary>
    public string? ConnectionType { get; set; }

    /// <summary>Channel configuration (2.0/2.1/5.1). Hard Reject for soundbars.</summary>
    public string? Channels { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Has built-in battery.</summary>
    public bool? HasBattery { get; set; }

    /// <summary>Battery life in hours.</summary>
    public int? BatteryLifeHours { get; set; }

    /// <summary>Water resistance rating (IPX4/IPX7).</summary>
    public string? WaterResistance { get; set; }

    /// <summary>Has microphone for calls/voice assistant.</summary>
    public bool? HasMicrophone { get; set; }

    /// <summary>Supports voice assistant (Alexa/Google).</summary>
    public string? VoiceAssistant { get; set; }

    /// <summary>Has party/stereo pairing.</summary>
    public bool? HasPartyMode { get; set; }

    /// <summary>Has subwoofer (for soundbars).</summary>
    public bool? HasSubwoofer { get; set; }
    #endregion

    public override string? GetDiscriminator() => SpeakerKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (PowerWatt.HasValue) parts.Add($"{PowerWatt}W");
        if (!string.IsNullOrEmpty(Channels)) parts.Add(Channels);
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["SpeakerKind"] = SpeakerKind,
        ["PowerWatt"] = PowerWatt,
        ["ConnectionType"] = ConnectionType,
        ["Channels"] = Channels,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["HasBattery"] = HasBattery,
        ["BatteryLifeHours"] = BatteryLifeHours,
        ["WaterResistance"] = WaterResistance,
        ["HasMicrophone"] = HasMicrophone,
        ["VoiceAssistant"] = VoiceAssistant,
        ["HasPartyMode"] = HasPartyMode,
        ["HasSubwoofer"] = HasSubwoofer,
    };
}
