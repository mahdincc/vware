using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services;
using Viravin.TapsiShop.Service.Services.Interfaces;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests
{
    public class TapsiProductsSyncServiceTests
    {
        [Fact]
        public async Task SyncProductsToRobotSheetAsync_exact_name_match_updates_rows()
        {
            var tapsiRows = new List<IList<object>>
            {
                new List<object> { "hsin1", "sku-old", "SKU-1", "id1", "Test Product 123" }
            };

            var robotRows = new List<IList<object>>
            {
                new List<object> { "  Test Product ۱۲۳  " }
            };

            var (service, capturedRanges, sheetMock) = CreateService(tapsiRows, robotRows);

            await service.SyncProductsToRobotSheetAsync();

            Assert.Single(capturedRanges);
            Assert.Equal("Robot - Data Model!Q2:S2", capturedRanges[0].Range);
            Assert.True(capturedRanges[0].Values.First().SequenceEqual(new List<object> { "hsin1", "id1", "SKU-1" }));
            sheetMock.Verify(s => s.UpdateCellsAsync("sheet", It.IsAny<IEnumerable<ValueRange>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task SyncProductsToRobotSheetAsync_fuzzy_match_with_whitespace_and_case_differences()
        {
            // Tests that fuzzy matching handles whitespace normalization and case differences
            // Both names normalize to the same tokens, so Jaccard=1.0 (100%) and models match
            var tapsiRows = new List<IList<object>>
            {
                new List<object> { "hsin1", "sku-old", "sku1", "id1", "Galaxy A54 128GB" }
            };

            var robotRows = new List<IList<object>>
            {
                new List<object> { "  galaxy  a54   128gb  " }
            };

            var (service, capturedRanges, _) = CreateService(tapsiRows, robotRows);

            await service.SyncProductsToRobotSheetAsync();

            Assert.Single(capturedRanges);
            Assert.True(capturedRanges[0].Values.First().SequenceEqual(new List<object> { "hsin1", "id1", "sku1" }));
        }

        [Fact]
        public async Task SyncProductsToRobotSheetAsync_rejects_fuzzy_match_when_spelling_differs()
        {
            // Tests that fuzzy matching correctly REJECTS matches with significant spelling differences
            // "Phone" vs "Fone" creates Jaccard=4/6=66.7%, which is below MinScoreForMatch=95%
            // Production behavior: only near-exact matches (>95% similarity) are accepted
            var tapsiRows = new List<IList<object>>
            {
                new List<object> { "hsin1", "sku-old", "sku1", "id1", "Super Phone Ultra Max 128gb" }
            };

            var robotRows = new List<IList<object>>
            {
                new List<object> { "Super Fone Ultra Max 128gb" }
            };

            var (service, capturedRanges, sheetMock) = CreateService(tapsiRows, robotRows);

            await service.SyncProductsToRobotSheetAsync();

            // Should NOT match due to insufficient similarity
            Assert.Empty(capturedRanges);
            sheetMock.Verify(s => s.UpdateCellsAsync(It.IsAny<string>(), It.IsAny<IEnumerable<ValueRange>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task SyncProductsToRobotSheetAsync_skips_when_similarity_below_threshold()
        {
            var tapsiRows = new List<IList<object>>
            {
                new List<object> { "hsin1", "sku-old", "sku1", "id1", "Super Phone Ultra Max 128gb" }
            };

            var robotRows = new List<IList<object>>
            {
                new List<object> { "Super Phone Ultra 128gb" }
            };

            var options = new RobotSheetSyncOptions
            {
                SpreadsheetId = "sheet",
                SheetName = "Robot - Data Model",
                DataRange = "Robot - Data Model!A2:S",
                StartRowIndex = 2,
                NameColumnIndex = 1,
                HsinColumnIndex = 17,
                TapsiIdColumnIndex = 18,
                TapsiSkuColumnIndex = 19,
                MatchStrategy = "Fuzzy",
                MatchThreshold = 0.9,
                TapsiDataRange = "Tpasi.Shop!A2:L",
                TapsiNameColumnIndex = 5
            };

            var (service, capturedRanges, sheetMock) = CreateService(tapsiRows, robotRows, options);

            await service.SyncProductsToRobotSheetAsync();

            Assert.Empty(capturedRanges);
            sheetMock.Verify(s => s.UpdateCellsAsync(It.IsAny<string>(), It.IsAny<IEnumerable<ValueRange>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task SyncProductsToRobotSheetAsync_skips_when_structured_fields_conflict()
        {
            var tapsiRows = new List<IList<object>>
            {
                new List<object> { "hsin1", "sku-old", "sku1", "id1", "Apple iPhone 16" }
            };

            var robotRows = new List<IList<object>>
            {
                new List<object> { "", "", "", "Samsung Galaxy S24", "", "Samsung" }
            };

            var (service, capturedRanges, _) = CreateService(tapsiRows, robotRows);

            await service.SyncProductsToRobotSheetAsync();

            Assert.Empty(capturedRanges);
        }

        private static (TapsiProductsSyncService Service, List<ValueRange> CapturedRanges, Mock<IRobotSheetClient> SheetMock) CreateService(
            List<IList<object>> tapsiRows,
            List<IList<object>> robotRows,
            RobotSheetSyncOptions? overrideOptions = null)
        {
            var sheetMock = new Mock<IRobotSheetClient>();
            sheetMock.SetupSequence(s => s.GetRowsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(tapsiRows)
                .ReturnsAsync(robotRows);

            var capturedRanges = new List<ValueRange>();
            sheetMock.Setup(s => s.UpdateCellsAsync(It.IsAny<string>(), It.IsAny<IEnumerable<ValueRange>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask)
                .Callback<string, IEnumerable<ValueRange>, string, CancellationToken>((_, ranges, _, _) => capturedRanges.AddRange(ranges));

            var options = overrideOptions ?? new RobotSheetSyncOptions();
            options.SpreadsheetId = string.IsNullOrWhiteSpace(options.SpreadsheetId) ? "sheet" : options.SpreadsheetId;
            options.SheetName = string.IsNullOrWhiteSpace(options.SheetName) ? "Robot - Data Model" : options.SheetName;
            options.DataRange = string.IsNullOrWhiteSpace(options.DataRange) ? "Robot - Data Model!A2:S" : options.DataRange;
            options.TapsiDataRange = string.IsNullOrWhiteSpace(options.TapsiDataRange) ? "Tpasi.Shop!A2:L" : options.TapsiDataRange;
            options.StartRowIndex = options.StartRowIndex <= 0 ? 2 : options.StartRowIndex;
            options.TapsiStartRowIndex = options.TapsiStartRowIndex <= 0 ? 2 : options.TapsiStartRowIndex;
            options.NameColumnIndex = overrideOptions == null ? 1 : options.NameColumnIndex <= 0 ? 1 : options.NameColumnIndex;
            options.CategoryColumnIndex = options.CategoryColumnIndex <= 0 ? 5 : options.CategoryColumnIndex;
            options.BrandColumnIndex = options.BrandColumnIndex <= 0 ? 6 : options.BrandColumnIndex;
            options.ColorColumnIndex = options.ColorColumnIndex <= 0 ? 14 : options.ColorColumnIndex;
            options.WarrantyColumnIndex = options.WarrantyColumnIndex <= 0 ? 15 : options.WarrantyColumnIndex;
            options.PartNumberColumnIndex = options.PartNumberColumnIndex < 0 ? 0 : options.PartNumberColumnIndex;
            options.HsinColumnIndex = options.HsinColumnIndex <= 0 ? 17 : options.HsinColumnIndex;
            options.TapsiIdColumnIndex = options.TapsiIdColumnIndex <= 0 ? 18 : options.TapsiIdColumnIndex;
            options.TapsiSkuColumnIndex = options.TapsiSkuColumnIndex <= 0 ? 19 : options.TapsiSkuColumnIndex;
            options.TapsiNameColumnIndex = options.TapsiNameColumnIndex <= 0 ? 5 : options.TapsiNameColumnIndex;
            options.TapsiProductIdColumnIndex = options.TapsiProductIdColumnIndex <= 0 ? 4 : options.TapsiProductIdColumnIndex;
            options.TapsiNewSkuColumnIndex = options.TapsiNewSkuColumnIndex <= 0 ? 3 : options.TapsiNewSkuColumnIndex;
            options.TapsiCurrentSkuColumnIndex = options.TapsiCurrentSkuColumnIndex <= 0 ? 2 : options.TapsiCurrentSkuColumnIndex;
            options.TapsiHsinColumnIndex = options.TapsiHsinColumnIndex <= 0 ? 1 : options.TapsiHsinColumnIndex;

            if (string.IsNullOrWhiteSpace(options.MatchStrategy))
            {
                options.MatchStrategy = "Fuzzy";
            }

            if (options.MatchThreshold == 0)
            {
                options.MatchThreshold = 0.65;
            }

            var sheetOptions = Microsoft.Extensions.Options.Options.Create(options);
            var syncSettings = new TapsiSyncSettings(); // Uses production default: MinScoreForMatch = 95
            var service = new TapsiProductsSyncService(sheetMock.Object, sheetOptions, syncSettings, NullLogger<TapsiProductsSyncService>.Instance);

            return (service, capturedRanges, sheetMock);
        }
    }
}
