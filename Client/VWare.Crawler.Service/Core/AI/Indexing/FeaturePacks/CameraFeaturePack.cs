namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Cameras.
/// </summary>
public sealed class CameraFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Camera kind. Required: DSLR | Mirrorless | Compact | ActionCam | InstantCam | SecurityCam</summary>
    public string CameraKind { get; set; } = "Mirrorless";

    /// <summary>Sensor size (FullFrame/APS-C/M43/1inch). Hard Reject.</summary>
    public string? SensorSize { get; set; }

    /// <summary>Megapixel count. Hard Reject.</summary>
    public double? Megapixels { get; set; }

    /// <summary>Lens mount type (EF/RF/Z/E/X). Hard Reject.</summary>
    public string? LensMount { get; set; }

    /// <summary>Is body only (no kit lens). Hard Reject.</summary>
    public bool? BodyOnly { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Kit lens focal length (18-55mm).</summary>
    public string? KitLens { get; set; }

    /// <summary>Has in-body stabilization.</summary>
    public bool? HasIBIS { get; set; }

    /// <summary>Max video resolution (4K/8K).</summary>
    public string? VideoResolution { get; set; }

    /// <summary>Max video frame rate.</summary>
    public int? MaxFps { get; set; }

    /// <summary>Has flip screen.</summary>
    public bool? HasFlipScreen { get; set; }

    /// <summary>Has electronic viewfinder.</summary>
    public bool? HasEVF { get; set; }

    /// <summary>Weather sealed.</summary>
    public bool? WeatherSealed { get; set; }
    #endregion

    public override string? GetDiscriminator() => CameraKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(SensorSize)) parts.Add(SensorSize);
        if (Megapixels.HasValue) parts.Add($"{Megapixels}MP");
        if (BodyOnly == true) parts.Add("BodyOnly");
        else if (!string.IsNullOrEmpty(KitLens)) parts.Add($"Kit{KitLens}");
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["CameraKind"] = CameraKind,
        ["SensorSize"] = SensorSize,
        ["Megapixels"] = Megapixels,
        ["LensMount"] = LensMount,
        ["BodyOnly"] = BodyOnly,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["KitLens"] = KitLens,
        ["HasIBIS"] = HasIBIS,
        ["VideoResolution"] = VideoResolution,
        ["MaxFps"] = MaxFps,
        ["HasFlipScreen"] = HasFlipScreen,
        ["HasEVF"] = HasEVF,
        ["WeatherSealed"] = WeatherSealed,
    };
}
