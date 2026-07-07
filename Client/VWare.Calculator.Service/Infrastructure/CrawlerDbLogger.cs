using System;
using System.Threading.Tasks;
using Domains.Models.Calculator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Viravin.Calculator.Infrastructure
{
    public class CrawlerDbLogger
    {
        private readonly string _connectionString;

        public CrawlerDbLogger(IConfiguration configuration)
        {
            // اسم کانکشن: DefaultConnection
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                               ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing");
        }

        public async Task<int> EnsureProductAsync(string snappShopId, string? color, string? name, string? shopCode)
        {
            using var db = new VWareDbContext(_connectionString);

            // تلاش برای پیدا کردن محصول
            var existing = await db.CrawlerProducts
                .FirstOrDefaultAsync(p => p.SnappShopId == snappShopId && p.SnappShopColor == color);

            if (existing != null)
                return existing.Id;

            var entity = new CrawlerProduct
            {
                SnappShopId = snappShopId,
                SnappShopColor = color,
                SnappShopName = name,
                ShopCode = shopCode,
                CreatedAt = DateTime.UtcNow
            };

            db.CrawlerProducts.Add(entity);
            await db.SaveChangesAsync();

            return entity.Id;
        }

        public async Task SaveCrawlerResultAsync(
            int productId,
            string shopName,
            string? url,
            string? color,
            bool? isInBox,
            long? price,
            long? priceWithDiscount,
            decimal? discountPercent,
            bool isSuccess,
            string? errorMessage)
        {
            using var db = new VWareDbContext(_connectionString);

            var entity = new CrawlerResultEntity
            {
                ProductId = productId,
                ShopName = shopName,
                Url = url,
                Color = color,
                IsInBox = isInBox,
                Price = price,
                PriceWithDiscount = priceWithDiscount,
                DiscountPercent = discountPercent,
                IsSuccess = isSuccess,
                ErrorMessage = errorMessage,
                CrawledAt = DateTime.UtcNow
            };

            db.CrawlerResults.Add(entity);
            await db.SaveChangesAsync();
        }
    }
}
