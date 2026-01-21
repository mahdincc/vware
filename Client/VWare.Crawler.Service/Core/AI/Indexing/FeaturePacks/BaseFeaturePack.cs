namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Base feature pack containing common identity fields for all categories.
/// </summary>
public abstract class BaseFeaturePack
{
    #region Identity Fields
    /// <summary>Source product ID (e.g., Digikala ProductId).</summary>
    public int ProductId { get; set; }

    /// <summary>Product URL.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Brand code (normalized, lowercase).</summary>
    public string BrandCode { get; set; } = string.Empty;

    /// <summary>Brand name in Persian.</summary>
    public string? BrandFa { get; set; }

    /// <summary>Brand name in English.</summary>
    public string? BrandEn { get; set; }

    /// <summary>Extracted model name.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>Part number (e.g., E410KA-CL464, CFI-2016A). Critical for matching.</summary>
    public string? PartNumber { get; set; }

    /// <summary>Model variant (Pro, Ultra, Lite, etc.).</summary>
    public string? Variant { get; set; }

    /// <summary>Product color.</summary>
    public string? Color { get; set; }
    #endregion

    #region Source Titles (for extraction reference)
    /// <summary>Persian title (use for extraction, not matching).</summary>
    public string TitleFa { get; set; } = string.Empty;

    /// <summary>English title (use for extraction, not matching).</summary>
    public string TitleEn { get; set; } = string.Empty;
    #endregion

    #region Category Metadata
    /// <summary>Category code (Mobile, Laptop, etc.).</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Category slug from source.</summary>
    public string? CategorySlug { get; set; }

    /// <summary>Category confidence for contamination guard.</summary>
    public CategoryConfidence CategoryConfidence { get; set; } = CategoryConfidence.High;
    #endregion

    /// <summary>
    /// Gets the category-specific discriminator value (ItemKind).
    /// </summary>
    public abstract string? GetDiscriminator();

    /// <summary>
    /// Gets the base match signature (same product identity).
    /// Uses Hard Reject fields only.
    /// </summary>
    public virtual string GetBaseMatchSignature()
    {
        var parts = new List<string> { BrandCode };

        if (!string.IsNullOrEmpty(PartNumber))
            parts.Add(PartNumber);
        else if (!string.IsNullOrEmpty(Model))
            parts.Add(Model.ToLowerInvariant());

        var discriminator = GetDiscriminator();
        if (!string.IsNullOrEmpty(discriminator))
            parts.Add(discriminator);

        return string.Join("|", parts).ToLowerInvariant();
    }

    /// <summary>
    /// Gets the variant match signature (same SKU configuration).
    /// Override in derived classes to include category-specific specs.
    /// </summary>
    public abstract string GetVariantMatchSignature();

    /// <summary>
    /// Gets all Hard Reject field values as a dictionary for comparison.
    /// </summary>
    public abstract Dictionary<string, object?> GetHardRejectFields();

    /// <summary>
    /// Gets all Soft field values as a dictionary for scoring.
    /// </summary>
    public abstract Dictionary<string, object?> GetSoftFields();
}
