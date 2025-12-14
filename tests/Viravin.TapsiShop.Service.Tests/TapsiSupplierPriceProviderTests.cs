using Application.Persistence;
using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OptionsFactory = Microsoft.Extensions.Options.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Core.Models;
using Viravin.TapsiShop.Service.Options;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests
{
    public class TapsiSupplierPriceProviderTests
    {
        [Fact]
        public async Task GetSupplierPriceAsync_ExcludesSnappShopEvenIfCheapest()
        {
            var provider = await BuildProviderAsync((db, crawler) =>
            {
                AddProduct(db, crawler, "snapp-link", 100_000m);
                AddProduct(db, crawler, "mobile-link", 200_000m);
            }, CreateSourcingOptions());

            var row = CreateRow("snapp-link", "black", "mobile-link", "black");
            var result = await provider.GetSupplierPriceAsync("SKU-123", row);

            Assert.NotNull(result);
            Assert.Equal("Mobile140", result!.ChosenSupplierName);
        }

        [Fact]
        public async Task GetSupplierPriceAsync_SelectsMinimumActiveSupplier()
        {
            var provider = await BuildProviderAsync((db, crawler) =>
            {
                AddProduct(db, crawler, "mobile-link", 1_100_000m);
                AddProduct(db, crawler, "gooshi-link", 900_000m);
            }, CreateSourcingOptions());

            var row = CreateRow("snapp-link", "black", "mobile-link", "black", "gooshi-link", "black");
            var result = await provider.GetSupplierPriceAsync("SKU-456", row);

            Assert.NotNull(result);
            Assert.Equal("GooshiShop", result!.ChosenSupplierName);
            Assert.Equal(900_000m, result.ChosenPriceToman);
            Assert.Contains(result.Candidates, c => c.SupplierName == "GooshiShop" && c.DbRowsFound);
            Assert.Contains(result.Candidates, c => c.SupplierName == "Mobile140" && c.DbRowsFound);
        }

        private static SupplierPriceColumnsOptions CreateColumns() => new SupplierPriceColumnsOptions
        {
            SnappShopLink = 0,
            SnappShopColor = 1,
            Mobile140Link = 2,
            Mobile140Color = 3,
            GooshiShopLink = 4,
            GooshiShopColor = 5
        };

        private static TapsiSupplierSourcingOptions CreateSourcingOptions()
        {
            return new TapsiSupplierSourcingOptions
            {
                ExcludeSnappShopAsSupplier = true,
                SelectionStrategy = "MinPrice",
                RequireAtLeastOneActiveSupplier = true,
                Suppliers = new Dictionary<string, SupplierToggleOptions>(StringComparer.OrdinalIgnoreCase)
                {
                    ["SnappShop"] = new SupplierToggleOptions { IsActive = true },
                    ["Mobile140"] = new SupplierToggleOptions { IsActive = true },
                    ["GooshiShop"] = new SupplierToggleOptions { IsActive = true }
                }
            };
        }

        private static async Task<TapsiSupplierPriceProvider> BuildProviderAsync(
            Action<ApplicationDbContext, Domains.Crawler> seed,
            TapsiSupplierSourcingOptions sourcingOptions)
        {
            var pricingOptions = OptionsFactory.Create(new TapsiPricingOptions { SupplierPriceMultiplier = 10m });
            var columnsOptions = OptionsFactory.Create(CreateColumns());
            var sourcing = OptionsFactory.Create(sourcingOptions);

            var services = new ServiceCollection();
            var databaseName = Guid.NewGuid().ToString();
            services.AddDbContext<ApplicationDbContext>(opts => opts.UseInMemoryDatabase(databaseName));
            services.AddSingleton(pricingOptions);
            services.AddSingleton(columnsOptions);
            services.AddSingleton(sourcing);

            var serviceProvider = services.BuildServiceProvider();
            using (var scope = serviceProvider.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var crawler = new Domains.Crawler { Title = "TestCrawler", IsActive = true };
                db.Crawlers.Add(crawler);
                await db.SaveChangesAsync();
                seed(db, crawler);
                await db.SaveChangesAsync();
            }

            return new TapsiSupplierPriceProvider(serviceProvider, pricingOptions, columnsOptions, sourcing);
        }

        private static void AddProduct(ApplicationDbContext db, Domains.Crawler crawler, string link, decimal price)
        {
            db.Products.Add(new Product
            {
                Link = link,
                Name = link,
                Seller = "TestSeller",
                Color = "black",
                Price = (long)price,
                PriceWithDiscount = (long)price,
                PriceDiscountPercent = 0,
                IsInBox = true,
                CrawlerId = crawler.Id
            });
        }

        private static List<object> CreateRow(params object[] values) => values.ToList();
    }
}
