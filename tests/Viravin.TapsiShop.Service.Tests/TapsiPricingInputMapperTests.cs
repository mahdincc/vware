using Domains.Enums;
using Domains.ViewModels.TapsiShop;
using Microsoft.Extensions.Options;
using OptionsFactory = Microsoft.Extensions.Options.Options;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Core.Models;
using Viravin.TapsiShop.Service.Options;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests
{
    public class TapsiPricingInputMapperTests
    {
        [Fact]
        public async Task MapAsync_ResolvesKnownCategory()
        {
            var mapper = CreateMapper(new Dictionary<string, string>
            {
                ["موبایل"] = "mobile"
            });

            var row = new List<object> { "HSIN", "SKU", "موبایل" };
            var input = await mapper.MapAsync(row, 2);

            Assert.NotNull(input);
            Assert.Equal("mobile", input!.CategoryKey);
            Assert.Equal("mobile", input.CategoryProfile.CategoryKey);
        }

        [Fact]
        public async Task MapAsync_UnmappedCategoryFallbacksToDefault()
        {
            var mapper = CreateMapper(new Dictionary<string, string>());

            var row = new List<object> { "HSIN", "SKU", "unknown" };
            var input = await mapper.MapAsync(row, 3);

            Assert.NotNull(input);
            Assert.Equal("default", input!.CategoryKey);
            Assert.Equal("default", input.CategoryProfile.CategoryKey);
        }

        private static TapsiPricingInputMapper CreateMapper(Dictionary<string, string> mappings)
        {
            var stubProvider = new StubSupplierPriceProvider();
            var settings = OptionsFactory.Create(new SettingsViewModel
            {
                RepetitionPerDay = "1",
                GoogleSpreadSheetID = "spreadsheet",
                SheetName = "sheet",
                SheetColumnRange = "A:C",
                TapsiShopAuthorization = "token",
                TapsiShopStock = 2,
                StartIndexOnGoogleSheet = 1,
                SnappshopLinkColumn = 0,
                StatusColumn = 0,
                SnappshopColorColumn = 0,
                TapsiShopHsinColumn = 0,
                TapsiShopSpecialPriceRate = "1",
                TapsiShopSkuColumn = 1,
                CustomProductCount = 0,
                TapsiShopGetMethodPageCount = 1,
                TaskDelay = 0,
                ShowChrome = false,
                PriceBalanceType = PriceBalanceType.Sum,
                PriceBalancePercentage = 0,
                BatchSizeForRunTasks = 1,
                ViravinNameInSnappShop = "V"
            });

            var categorySource = OptionsFactory.Create(new TapsiCategorySourceOptions
            {
                CategoryNameColumnIndex = 3,
                Normalization = "Trim"
            });

            var categoryPricingOptions = new TapsiCategoryPricingOptions
            {
                CategoryProfiles = new List<CategoryPricingProfile>
                {
                    new()
                    {
                        CategoryKey = "mobile",
                        CategoryName = "Mobile",
                        CommissionRate = 2m,
                        InfrastructureFeeRate = 0.3m,
                        TargetMarginPercent = 10m,
                        MinMarginPercent = 7m,
                        MaxMarginPercent = 20m,
                        ExtraBufferPercent = 0m
                    }
                },
                DefaultProfile = new CategoryPricingProfile
                {
                    CategoryKey = "default",
                    CategoryName = "Default",
                    CommissionRate = 3m,
                    InfrastructureFeeRate = 0.3m,
                    TargetMarginPercent = 15m,
                    MinMarginPercent = 10m,
                    MaxMarginPercent = 20m,
                    ExtraBufferPercent = 0m
                }
            };

            var resolver = new CategoryProfileResolver(OptionsFactory.Create(categoryPricingOptions));

            return new TapsiPricingInputMapper(stubProvider, settings, categorySource, mappings, resolver);
        }

        private sealed class StubSupplierPriceProvider : ITapsiSupplierPriceProvider
        {
            public Task<SupplierPriceResult?> GetSupplierPriceAsync(string sku, IReadOnlyList<object>? sheetRow = null, CancellationToken cancellationToken = default)
            {
                return Task.FromResult<SupplierPriceResult?>(new SupplierPriceResult
                {
                    SupplierPriceRial = 1_000_000m,
                    ChosenPriceToman = 100_000m,
                    ChosenSupplierName = "Mobile140"
                });
            }
        }
    }
}
