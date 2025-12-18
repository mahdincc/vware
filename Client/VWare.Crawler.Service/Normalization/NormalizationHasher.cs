using System.Globalization;
using System.Text;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Utilities;

namespace VWare.Crawler.Service.Normalization
{
    public static class NormalizationHasher
    {
        public static string ComputeHash(NormalizedOffer offer)
        {
            var sb = new StringBuilder();
            sb.Append("shop=").Append(offer.SourceShop).Append('|');
            sb.Append("url=").Append(offer.SourceUrl).Append('|');
            sb.Append("externalId=").Append(offer.ExternalId ?? string.Empty).Append('|');
            sb.Append("title=").Append(offer.Title ?? string.Empty).Append('|');
            sb.Append("brand=").Append(offer.Brand ?? string.Empty).Append('|');
            sb.Append("seller=").Append(offer.Seller ?? string.Empty).Append('|');
            sb.Append("variantKey=").Append(offer.VariantKey).Append('|');
            sb.Append("price=").Append(offer.Price?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).Append('|');
            sb.Append("priceWithDiscount=").Append(offer.PriceWithDiscount?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).Append('|');
            sb.Append("stock=").Append(offer.StockStatus ?? string.Empty).Append('|');
            sb.Append("qty=").Append(offer.Quantity?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).Append('|');
            sb.Append("currency=").Append(offer.Currency ?? string.Empty);

            return Hashing.ComputeSha256(sb.ToString());
        }
    }
}
