using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Exporters;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Orchestration;
using VWare.Crawler.Service.Persistence;
using Xunit;
using SettingsModel = Domains.Models.Calculator.SettingsModel;

namespace VWare.Crawler.Service.Tests
{
    public class SheetFirstWarrantyTests
    {
        [Fact]
        public async Task SheetWarranty_ShortCircuitsResolver_WhenGuaranteePresent()
        {
            var resolverMock = new Mock<ISnappShopWarrantyResolver>(MockBehavior.Strict);
            var uninitializedSettings = (SettingsModel)FormatterServices.GetUninitializedObject(typeof(SettingsModel));
            var settingsMonitor = Mock.Of<IOptionsMonitor<SettingsModel>>(m => m.CurrentValue == uninitializedSettings);

            var crawler = new RobotSheetCrawler(
                new CrawlerServiceSettings(),
                settingsMonitor,
                null!,
                null!,
                null!,
                Mock.Of<INormalizer>(),
                Mock.Of<ICrawlRepository>(),
                new Application.Persistence.ApplicationDbContext(),
                null!,
                new SupplierPriceSelector(),
                NullCrawlerQaExporter.Instance,
                resolverMock.Object,
                Options.Create(new SnappShopWarrantyOptions
                {
                    ValidateWithApi = false,
                    AllowApiFallbackWhenSheetMissing = true
                }),
                NullLogger<RobotSheetCrawler>.Instance);

            var schema = BuildSchema();
            var row = new RobotDataModelRow(schema, new List<string?> { "24 ماه" }, 2);

            var method = typeof(RobotSheetCrawler)
                .GetMethod("ResolveWarrantyAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            var resolutionTask = (Task<WarrantyResolution>)method.Invoke(
                crawler,
                new object[] { row, CancellationToken.None })!;

            var resolution = await resolutionTask;

            Assert.Equal(24, resolution.WarrantyMonths);
            Assert.Equal("sheet", resolution.Source);
            resolverMock.Verify(
                r => r.ResolveAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        private static RobotDataModelSchema BuildSchema()
        {
            var guaranteeColumn = new RobotSheetColumn(0, "12-Snappshop Guarantee", "snappshopguarantee");

            return new RobotDataModelSchema(
                new[] { guaranteeColumn },
                snappShopStatusColumn: null,
                tapsiShopStatusColumn: null,
                snappShopIdColumn: null,
                snappShopLinkColumn: null,
                snappShopColorColumn: null,
                snappShopGuaranteeColumn: guaranteeColumn,
                snappShopNameColumn: null,
                tapsiShopHsinColumn: null,
                tapsiShopIdColumn: null,
                tapsiShopSkuColumn: null,
                purchasedPriceColumn: null,
                offlineInput1Column: null,
                offlineInput2Column: null,
                chargerPriceColumn: null,
                supplierColumns: new SupplierColumnDefinition[0]);
        }
    }
}
