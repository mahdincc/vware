namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Cases and Screen Protectors.
/// </summary>
public sealed class CaseGlassFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Accessory kind. Required: Case | Glass | Cover | Holster | Pouch</summary>
    public string AccessoryKind { get; set; } = "Case";

    /// <summary>Compatible device brand. Hard Reject.</summary>
    public string? CompatibleBrand { get; set; }

    /// <summary>Compatible device model. Hard Reject.</summary>
    public string? CompatibleModel { get; set; }

    /// <summary>Case material (Silicone/Leather/Plastic/Metal). Hard Reject.</summary>
    public string? Material { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Case style (Clear/Matte/Rugged/Slim).</summary>
    public string? Style { get; set; }

    /// <summary>Has MagSafe support.</summary>
    public bool? HasMagSafe { get; set; }

    /// <summary>Has card slot.</summary>
    public bool? HasCardSlot { get; set; }

    /// <summary>Has kickstand.</summary>
    public bool? HasKickstand { get; set; }

    /// <summary>Glass type (Tempered/Hydrogel/Privacy).</summary>
    public string? GlassType { get; set; }

    /// <summary>Coverage type (Full/Partial/CameraOnly).</summary>
    public string? Coverage { get; set; }
    #endregion

    public override string? GetDiscriminator() => AccessoryKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(CompatibleBrand)) parts.Add(CompatibleBrand);
        if (!string.IsNullOrEmpty(CompatibleModel)) parts.Add(CompatibleModel);
        if (!string.IsNullOrEmpty(Material)) parts.Add(Material);
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["AccessoryKind"] = AccessoryKind,
        ["CompatibleBrand"] = CompatibleBrand,
        ["CompatibleModel"] = CompatibleModel,
        ["Material"] = Material,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["Style"] = Style,
        ["HasMagSafe"] = HasMagSafe,
        ["HasCardSlot"] = HasCardSlot,
        ["HasKickstand"] = HasKickstand,
        ["GlassType"] = GlassType,
        ["Coverage"] = Coverage,
    };
}
