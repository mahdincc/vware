namespace VWare.SnappShop.Client;

public interface ISnappShopClient
{
    /// <summary>
    /// Resolves the public product link using a SnappShop edit URL (inventory product URL).
    /// Returns null when it cannot be resolved.
    /// </summary>
    Task<string?> GetPublicProductLinkByEditUrlAsync(string editUrl);

    /// <summary>
    /// Resolves the public product link using an inventory product id.
    /// Returns null when it cannot be resolved.
    /// </summary>
    Task<string?> GetPublicProductLinkByProductIdAsync(string productId);

    /// <summary>
    /// Fetches a single page of vendor products from the automation API.
    /// </summary>
    Task<VendorProductsPage> GetVendorProductsAsync(string vendorId, int page);
}
