namespace VWare.SnappShop.Client;

public sealed class VendorProductsPage
{
    public VendorProductsPage(IReadOnlyList<VendorProduct> products, int currentPage, int totalPages)
    {
        Products = products ?? Array.Empty<VendorProduct>();
        CurrentPage = currentPage;
        TotalPages = totalPages;
    }

    public IReadOnlyList<VendorProduct> Products { get; }

    public int CurrentPage { get; }

    public int TotalPages { get; }

    public static VendorProductsPage Empty { get; } = new(Array.Empty<VendorProduct>(), 0, 0);
}

public sealed class VendorProduct
{
    public string Id { get; init; } = string.Empty;

    public string? Sku { get; init; }

    public string? Title { get; init; }

    public string? TitleEn { get; init; }

    /// <summary>
    /// Product number used as Snappshop Product Code in the sheet (column 7).
    /// </summary>
    public long? ProductNumber { get; init; }

    /// <summary>
    /// Public product URL path (e.g., "/product/snp-767406157").
    /// </summary>
    public string? Url { get; init; }

    public VendorProductWarranty? Warranty { get; init; }

    public VendorProductCategory? Category { get; init; }

    public VendorProductBrand? Brand { get; init; }

    public IReadOnlyList<VendorProductVariationAttribute>? VariationAttributes { get; init; }

    /// <summary>
    /// Extracts the color value from variation attributes where attribute title is "رنگ" (Color).
    /// </summary>
    public string? GetColorValue()
    {
        if (VariationAttributes == null || VariationAttributes.Count == 0)
            return null;

        var colorAttr = VariationAttributes.FirstOrDefault(attr =>
            attr.AttributeTitle?.Equals("رنگ", StringComparison.OrdinalIgnoreCase) == true);

        return colorAttr?.ValueTitle;
    }

    /// <summary>
    /// Gets the full public URL for this product.
    /// </summary>
    public string? GetPublicUrl()
    {
        if (string.IsNullOrWhiteSpace(Url))
            return null;

        if (Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            return Url;

        return $"https://snappshop.ir{Url}";
    }
}

public sealed class VendorProductVariationAttribute
{
    public string? AttributeTitle { get; init; }

    public string? ValueTitle { get; init; }
}

public sealed class VendorProductWarranty
{
    public string? Id { get; init; }

    public string? Title { get; init; }

    public string? CompanyTitle { get; init; }

    public string? Duration { get; init; }
}

public sealed class VendorProductCategory
{
    public string? Id { get; init; }

    public string? Title { get; init; }
}

public sealed class VendorProductBrand
{
    public string? Id { get; init; }

    public string? Title { get; init; }

    public string? TitleEn { get; init; }
}
