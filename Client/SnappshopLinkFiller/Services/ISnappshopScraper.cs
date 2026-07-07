namespace SnappshopLinkFiller.Services
{
    public interface ISnappshopScraper
    {
        /// <summary>
        /// Given an edit link from Snappshop (seller panel),
        /// resolves the public product link via SnappShop API.
        /// Return null if the link cannot be found.
        /// </summary>
        Task<string?> ExtractProductPublicLinkAsync(string editLink);
    }
}
