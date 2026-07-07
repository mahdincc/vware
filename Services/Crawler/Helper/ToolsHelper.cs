namespace Crawler.Helper
{
    public static class ToolsHelper
    {
        public static int GetPercentage(long price, long priceWithDiscount)
        {
            try
            {
                decimal discount = price - priceWithDiscount;
                decimal discountPercentage = (discount / price) * 100;
                return (int)Math.Ceiling(discountPercentage);
            }
            catch
            {
                return 0;
            }
        }
    }
}
