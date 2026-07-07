using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Core;
using Crawler.Interfaces;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using FluentAssertions;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Execution;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Shops;
using VWare.Crawler.Service.Sinks;
using Xunit;

namespace VWare.Crawler.Service.Tests
{
    public sealed class CrawlersQaRecordBuilderTests
    {
        [Fact]
        public void Build_UsesMatchingColorVariant()
        {
            var plan = BuildPlan();
            var attempt = BuildAttempt("Blue");
            var parseResult = BuildParseResult(new List<ProductShopViewModel>
            {
                CreateProduct("Red", 100, "PN-RED"),
                CreateProduct("Blue", 200, "PN-BLUE"),
                CreateProduct("Green", 150, "PN-GREEN")
            });

            var record = CrawlersQaRecordBuilder.Build(plan, attempt, parseResult);

            record.PriceRaw.Should().Be(200m);
            record.VariantKey.Should().Be("PN-BLUE");
            record.QaVariantMatchStatus.Should().Be("ExactColorOnly");
        }

        [Fact]
        public void Build_PrefersWarrantyMatchAndLowestPrice()
        {
            var plan = BuildPlan();
            var attempt = BuildAttempt("Blue", warrantyMonths: 18);
            var parseResult = BuildParseResult(new List<ProductShopViewModel>
            {
                CreateProduct("Blue", 150, "PN-B18-A", warranty: "18 months"),
                CreateProduct("Blue", 120, "PN-B18-B", warranty: "18 months"),
                CreateProduct("Blue", 90, "PN-B12", warranty: "12 months")
            });

            var record = CrawlersQaRecordBuilder.Build(plan, attempt, parseResult);

            record.PriceRaw.Should().Be(120m);
            record.VariantKey.Should().Be("PN-B18-B");
            record.QaVariantMatchStatus.Should().Be("ExactColor+Warranty");
        }

        [Fact]
        public void Build_ReturnsNullPrice_WhenNoColorMatch()
        {
            var plan = BuildPlan();
            var attempt = BuildAttempt("Purple");
            var parseResult = BuildParseResult(new List<ProductShopViewModel>
            {
                CreateProduct("Red", 100, "PN-RED"),
                CreateProduct("Blue", 200, "PN-BLUE")
            });

            var record = CrawlersQaRecordBuilder.Build(plan, attempt, parseResult);

            // Strict matching: no color match means no price returned
            record.PriceRaw.Should().BeNull();
            record.QaVariantMatchStatus.Should().Be("NoColorMatch");
        }

        [Fact]
        public void Build_UsesPartNumberMatch_WhenProvided()
        {
            var plan = BuildPlan();
            var attempt = BuildAttempt(string.Empty, requestedPartNumber: "PN-2");
            var parseResult = BuildParseResult(new List<ProductShopViewModel>
            {
                CreateProduct("Red", 100, "PN-1"),
                CreateProduct("Blue", 200, "PN-2")
            });

            var record = CrawlersQaRecordBuilder.Build(plan, attempt, parseResult);

            record.PriceRaw.Should().Be(200m);
            record.VariantKey.Should().Be("PN-2");
            record.QaVariantMatchStatus.Should().Be("PartNumberMatch");
        }

        private static CrawlPlan BuildPlan()
        {
            return new CrawlPlan
            {
                Request = new CrawlRunRequest { Source = CrawlSource.Live },
                Attempts = Array.Empty<CrawlAttempt>(),
                ResultSink = new StubResultSink()
            };
        }

        private static CrawlAttempt BuildAttempt(string requestedColor, int? warrantyMonths = null, string? requestedPartNumber = null)
        {
            var context = BuildRobotSheetContext(requestedColor, warrantyMonths, requestedPartNumber);

            return new CrawlAttempt
            {
                Target = new CrawlTarget
                {
                    Shop = Shop.Digikala,
                    Url = "https://example.com/item"
                },
                ShopProfile = BuildProfile(),
                NormalizedLink = "https://example.com/item",
                RobotSheetContext = context
            };
        }

        private static RobotSheetAttemptContext BuildRobotSheetContext(
            string requestedColor,
            int? warrantyMonths,
            string? requestedPartNumber)
        {
            var columns = new List<RobotSheetColumn>
            {
                new RobotSheetColumn(0, "Link", "link")
            };
            var schema = new RobotDataModelSchema(
                columns,
                snappShopStatusColumn: null,
                tapsiShopStatusColumn: null,
                snappShopIdColumn: null,
                snappShopLinkColumn: null,
                snappShopColorColumn: null,
                snappShopGuaranteeColumn: null,
                snappShopNameColumn: null,
                tapsiShopHsinColumn: null,
                tapsiShopIdColumn: null,
                tapsiShopSkuColumn: null,
                purchasedPriceColumn: null,
                offlineInput1Column: null,
                offlineInput2Column: null,
                chargerPriceColumn: null,
                supplierColumns: Array.Empty<SupplierColumnDefinition>());
            var row = new RobotDataModelRow(schema, new string?[columns.Count], 1);
            var supplier = new SupplierColumnDefinition("Digikala", "digikala", Shop.Digikala, columns[0], null, null, null);
            var mapping = new ShopMapping
            {
                Shop = Shop.Digikala,
                LinkColumn = 0,
                ColorColumn = 0
            };
            var warrantyTitle = warrantyMonths.HasValue ? $"{warrantyMonths.Value} months" : null;
            var warranty = new WarrantyResolution(warrantyTitle, warrantyMonths, "sheet", null);

            return new RobotSheetAttemptContext(
                Row: row,
                Supplier: supplier,
                Mapping: mapping,
                OriginalLink: "https://example.com/item",
                NormalizedLink: "https://example.com/item",
                RequestedColor: requestedColor ?? string.Empty,
                SupplierColorProvided: !string.IsNullOrWhiteSpace(requestedColor),
                SupplierColorRaw: requestedColor ?? string.Empty,
                SnappColor: requestedColor ?? string.Empty,
                SupplierPartNumber: requestedPartNumber,
                Warranty: warranty,
                ShouldCrawl: true);
        }

        private static CrawlParseResult BuildParseResult(IReadOnlyList<ProductShopViewModel> products)
        {
            return new CrawlParseResult
            {
                FetchResult = new CrawlFetchResult
                {
                    Target = new CrawlTarget
                    {
                        Shop = Shop.Digikala,
                        Url = "https://example.com/item"
                    },
                    CapturedAtUtc = DateTime.UtcNow
                },
                Products = products,
                IsSuccess = true
            };
        }

        private static ProductShopViewModel CreateProduct(string color, long price, string partNumber, string? warranty = null, string status = "InStock")
        {
            return new ProductShopViewModel
            {
                Link = "https://example.com/item",
                Name = "Test Product",
                Category = "Test",
                Brand = "TestBrand",
                Seller = "TestSeller",
                SellerLink = "https://example.com/seller",
                DeliveryType = "Standard",
                Color = color,
                Price = price,
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = "IRT",
                Warranty = warranty,
                PartNumber = partNumber,
                Status = status
            };
        }

        private static ShopRuntimeProfile BuildProfile()
        {
            return new ShopRuntimeProfile
            {
                Shop = Shop.Digikala,
                Method = CrawlerMethod.Selenium,
                Options = new CrawlerOptions
                {
                    RepeatCount = 1,
                    Delay = 0.5m
                },
                IsActive = true,
                Creator = new StubShopCreator()
            };
        }

        private sealed class StubResultSink : IResultSink
        {
            public Task BeginRunAsync(CrawlPlan plan, CancellationToken cancellationToken) => Task.CompletedTask;

            public Task OnAttemptCompletedAsync(
                CrawlPlan plan,
                CrawlAttempt attempt,
                CrawlParseResult parseResult,
                CancellationToken cancellationToken) => Task.CompletedTask;

            public Task EndRunAsync(
                CrawlPlan plan,
                IReadOnlyDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
                IReadOnlyDictionary<Shop, CrawlRunSummary> summaries,
                CancellationToken cancellationToken) => Task.CompletedTask;
        }

        private sealed class StubShopCreator : ShopCreator
        {
            public override IShopFactory FactoryMethod() => new StubShopFactory();
        }

        private sealed class StubShopFactory : IShopFactory
        {
            public string Name => "Stub";

            public ConsoleColor Color => ConsoleColor.White;

            public string BaseUrl => "https://example.com";

            public bool IsActive { get; set; }

            public CrawlerOptions? Options { get; set; }

            public string? Username => null;

            public string? Password => null;

            public Task<List<ProductShopViewModel>> GetDataAsync(string url)
                => Task.FromResult(new List<ProductShopViewModel>());
        }
    }
}
