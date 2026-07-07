namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Gaming Consoles.
/// </summary>
public sealed class ConsoleFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Console model family (PS5/PS5 Slim/PS5 Pro/Xbox Series X).</summary>
    public string? ConsoleModelFamily { get; set; }

    /// <summary>Edition (Digital/Disc). Hard Reject.</summary>
    public string? Edition { get; set; }

    /// <summary>Storage capacity in GB. Hard Reject.</summary>
    public int? StorageGb { get; set; }

    /// <summary>Region (Europe/USA/Asia). Hard Reject.</summary>
    public string? Region { get; set; }

    /// <summary>Model number (CFI-2016A). Hard Reject.</summary>
    public string? ModelNumber { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Bundle contents description.</summary>
    public string? BundleContents { get; set; }

    /// <summary>Console revision code.</summary>
    public string? Revision { get; set; }
    #endregion

    public override string? GetDiscriminator() => Edition;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (StorageGb.HasValue) parts.Add($"{StorageGb}GB");
        if (!string.IsNullOrEmpty(Edition)) parts.Add(Edition);
        if (!string.IsNullOrEmpty(Region)) parts.Add(Region);
        if (!string.IsNullOrEmpty(Color)) parts.Add(Color);

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["BrandCode"] = BrandCode,
        ["ConsoleModelFamily"] = ConsoleModelFamily,
        ["Edition"] = Edition,
        ["StorageGb"] = StorageGb,
        ["Region"] = Region,
        ["ModelNumber"] = ModelNumber,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Color"] = Color,
        ["BundleContents"] = BundleContents,
        ["Revision"] = Revision,
    };
}
