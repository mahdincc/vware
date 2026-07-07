namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for External HDDs and SSDs.
/// </summary>
public sealed class ExternalHddFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Drive type (HDD/SSD). Hard Reject.</summary>
    public string DriveType { get; set; } = "HDD";

    /// <summary>Capacity in TB.</summary>
    public double? CapacityTb { get; set; }

    /// <summary>Normalized capacity in GB. Hard Reject.</summary>
    public int? CapacityGb { get; set; }

    /// <summary>USB interface (USB 3.0/USB 3.2/USB-C). Hard Reject.</summary>
    public string? UsbInterface { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Form factor (2.5"/3.5").</summary>
    public string? FormFactor { get; set; }

    /// <summary>Is rugged/shock resistant.</summary>
    public bool? IsRugged { get; set; }

    /// <summary>Has encryption support.</summary>
    public bool? HasEncryption { get; set; }
    #endregion

    public override string? GetDiscriminator() => DriveType;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (CapacityTb.HasValue) parts.Add($"{CapacityTb}TB");
        else if (CapacityGb.HasValue) parts.Add($"{CapacityGb}GB");
        parts.Add(DriveType);
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["Model"] = Model,
        ["PartNumber"] = PartNumber,
        ["DriveType"] = DriveType,
        ["CapacityGb"] = CapacityGb,
        ["UsbInterface"] = UsbInterface,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["FormFactor"] = FormFactor,
        ["IsRugged"] = IsRugged,
        ["HasEncryption"] = HasEncryption,
    };
}
