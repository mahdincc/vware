namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Keyboards and Mice.
/// </summary>
public sealed class KeyboardMouseFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Device kind. Required: Keyboard | Mouse | Combo | Numpad | Trackpad</summary>
    public string InputDeviceKind { get; set; } = "Keyboard";

    /// <summary>Connection type (Wired/Wireless/Bluetooth/2.4GHz). Hard Reject.</summary>
    public string? ConnectionType { get; set; }

    /// <summary>Is mechanical (for keyboards). Hard Reject.</summary>
    public bool? IsMechanical { get; set; }

    /// <summary>Switch type (Cherry MX Red/Blue/Brown, Outemu, etc). Hard Reject for mechanical.</summary>
    public string? SwitchType { get; set; }

    /// <summary>Layout size (Full/TKL/75%/65%/60%). Hard Reject.</summary>
    public string? LayoutSize { get; set; }

    /// <summary>DPI for mice. Hard Reject.</summary>
    public int? MaxDPI { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Has RGB lighting.</summary>
    public bool? HasRGB { get; set; }

    /// <summary>Has hot-swappable switches.</summary>
    public bool? HotSwappable { get; set; }

    /// <summary>Number of programmable buttons (mice).</summary>
    public int? ProgrammableButtons { get; set; }

    /// <summary>Polling rate in Hz.</summary>
    public int? PollingRateHz { get; set; }

    /// <summary>Has wrist rest (keyboards).</summary>
    public bool? HasWristRest { get; set; }

    /// <summary>Language layout (Persian/English).</summary>
    public string? LanguageLayout { get; set; }

    /// <summary>Is ergonomic design.</summary>
    public bool? IsErgonomic { get; set; }

    /// <summary>Mouse sensor type (Optical/Laser).</summary>
    public string? SensorType { get; set; }

    /// <summary>Mouse weight in grams.</summary>
    public int? WeightGrams { get; set; }
    #endregion

    public override string? GetDiscriminator() => InputDeviceKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(ConnectionType)) parts.Add(ConnectionType);

        // Keyboard-specific
        if (IsMechanical == true) parts.Add("Mechanical");
        if (!string.IsNullOrEmpty(SwitchType)) parts.Add(SwitchType);
        if (!string.IsNullOrEmpty(LayoutSize)) parts.Add(LayoutSize);

        // Mouse-specific
        if (MaxDPI.HasValue) parts.Add($"{MaxDPI}DPI");

        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["InputDeviceKind"] = InputDeviceKind,
        ["ConnectionType"] = ConnectionType,
        ["IsMechanical"] = IsMechanical,
        ["SwitchType"] = SwitchType,
        ["LayoutSize"] = LayoutSize,
        ["MaxDPI"] = MaxDPI,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["HasRGB"] = HasRGB,
        ["HotSwappable"] = HotSwappable,
        ["ProgrammableButtons"] = ProgrammableButtons,
        ["PollingRateHz"] = PollingRateHz,
        ["HasWristRest"] = HasWristRest,
        ["LanguageLayout"] = LanguageLayout,
        ["IsErgonomic"] = IsErgonomic,
        ["SensorType"] = SensorType,
        ["WeightGrams"] = WeightGrams,
    };
}
