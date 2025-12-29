using Moq;
using SnappshopLinkFiller.Config;
using SnappshopLinkFiller.Models;
using SnappshopLinkFiller.Services;
using VWare.SnappShop.Client;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests.SnappshopLinkFiller
{
    public class SnappshopPanelSyncServiceTests
    {
        [Fact]
        public async Task SyncMissingProductsAsync_PaginationAndDedup_AppendsMissingRows()
        {
            var vendorId = "vendor-1";
            var settings = new AppSettings
            {
                SnappshopVendorId = vendorId,
                PanelToSheetDryRun = false
            };

            var client = new Mock<ISnappShopClient>(MockBehavior.Strict);
            var sheet = new Mock<IGoogleSheetService>(MockBehavior.Strict);

            client.Setup(c => c.GetVendorProductsAsync(vendorId, 1))
                .ReturnsAsync(new VendorProductsPage(
                    new[]
                    {
                        new VendorProduct { Id = "a", Title = "گوشی سامسونگ" },
                        new VendorProduct { Id = "b", Title = "گوشی شیائومی" }
                    },
                    1,
                    3));

            client.Setup(c => c.GetVendorProductsAsync(vendorId, 2))
                .ReturnsAsync(new VendorProductsPage(
                    new[]
                    {
                        new VendorProduct { Id = "b", Title = "گوشی شیائومی" },
                        new VendorProduct { Id = "c", Title = "گوشی سامسونگ" }
                    },
                    2,
                    3));

            client.Setup(c => c.GetVendorProductsAsync(vendorId, 3))
                .ReturnsAsync(new VendorProductsPage(
                    new[]
                    {
                        new VendorProduct { Id = "d", Title = "گوشی سامسونگ" }
                    },
                    3,
                    3));

            sheet.Setup(s => s.GetExistingSnappshopIdsAsync())
                .ReturnsAsync(new HashSet<string>(StringComparer.Ordinal) { "c" });

            sheet.Setup(s => s.AppendRowsAsync(It.IsAny<IReadOnlyList<NewSnappshopRow>>()))
                .ReturnsAsync((IReadOnlyList<NewSnappshopRow> rows) => rows.Count);

            var service = new SnappshopPanelSyncService(client.Object, sheet.Object, settings);

            var result = await service.SyncMissingProductsAsync();

            Assert.Equal(5, result.PanelTotal);
            Assert.Equal(4, result.PanelUnique);
            Assert.Equal(1, result.SheetUniqueIds);
            Assert.Equal(3, result.MissingCount);
            Assert.Equal(3, result.AppendedCount);

            sheet.Verify(
                s => s.AppendRowsAsync(It.Is<IReadOnlyList<NewSnappshopRow>>(rows => rows.Count == 3)),
                Times.Once);
        }

        [Fact]
        public async Task SyncMissingProductsAsync_DryRun_SkipsAppend()
        {
            var vendorId = "vendor-2";
            var settings = new AppSettings
            {
                SnappshopVendorId = vendorId,
                PanelToSheetDryRun = true
            };

            var client = new Mock<ISnappShopClient>(MockBehavior.Strict);
            var sheet = new Mock<IGoogleSheetService>(MockBehavior.Strict);

            client.Setup(c => c.GetVendorProductsAsync(vendorId, 1))
                .ReturnsAsync(new VendorProductsPage(
                    new[]
                    {
                        new VendorProduct { Id = "a", Title = "گوشی سامسونگ" }
                    },
                    1,
                    1));

            sheet.Setup(s => s.GetExistingSnappshopIdsAsync())
                .ReturnsAsync(new HashSet<string>(StringComparer.Ordinal));

            var service = new SnappshopPanelSyncService(client.Object, sheet.Object, settings);

            var result = await service.SyncMissingProductsAsync();

            Assert.Equal(1, result.PanelTotal);
            Assert.Equal(1, result.PanelUnique);
            Assert.Equal(1, result.MissingCount);
            Assert.Equal(0, result.AppendedCount);

            sheet.Verify(s => s.AppendRowsAsync(It.IsAny<IReadOnlyList<NewSnappshopRow>>()), Times.Never);
        }
    }
}
