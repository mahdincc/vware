using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Viravin.TapsiShop.Service.Models.TapsiShop;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services;
using Viravin.TapsiShop.Service.Services.Interfaces;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests
{
    public class TapsiProductsSyncServiceTests
    {
        [Fact]
        public async Task SyncProductsToRobotSheetAsync_updates_matching_rows()
        {
            var products = new List<TapsiProductItem>
            {
                new() { Id = "id1", Hsin = "hsin1", Sku = "SKU-1" },
                new() { Id = "id2", Hsin = "hsin2", Sku = "sku-2" }
            };

            var rows = new List<IList<object>>
            {
                new List<object> { "a", "b", "c", "d", "SKU-1" },
                new List<object> { "x", "y", "z", "w", "sku-2" },
                new List<object> { "no", "match" }
            };

            var apiMock = new Mock<ITapsiShopApiClient>();
            apiMock.Setup(a => a.GetAllProductsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(products);

            var sheetMock = new Mock<IRobotSheetClient>();
            sheetMock.Setup(s => s.GetRowsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(rows);

            var capturedRanges = new List<ValueRange>();
            sheetMock.Setup(s => s.UpdateCellsAsync(It.IsAny<string>(), It.IsAny<IEnumerable<ValueRange>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask)
                .Callback<string, IEnumerable<ValueRange>, string, CancellationToken>((_, ranges, _, _) =>
                {
                    capturedRanges.AddRange(ranges);
                });

            var sheetOptions = Microsoft.Extensions.Options.Options.Create(new RobotSheetSyncOptions
            {
                SpreadsheetId = "sheet",
                SheetName = "Robot - Data Model",
                DataRange = "Robot - Data Model!A2:S",
                StartRowIndex = 2,
                MatchSkuColumnIndex = 5,
                HsinColumnIndex = 17,
                TapsiIdColumnIndex = 18,
                TapsiSkuColumnIndex = 19
            });

            var tapsiOptions = Microsoft.Extensions.Options.Options.Create(new TapsiShopOptions());
            var service = new TapsiProductsSyncService(apiMock.Object, sheetMock.Object, sheetOptions, tapsiOptions, NullLogger<TapsiProductsSyncService>.Instance);

            await service.SyncProductsToRobotSheetAsync();

            Assert.Equal(2, capturedRanges.Count);
            Assert.Contains(capturedRanges, r => r.Range == "Robot - Data Model!Q2:S2" && r.Values.First().SequenceEqual(new List<object> { "hsin1", "id1", "SKU-1" }));
            Assert.Contains(capturedRanges, r => r.Range == "Robot - Data Model!Q3:S3" && r.Values.First().SequenceEqual(new List<object> { "hsin2", "id2", "sku-2" }));
        }
    }
}
