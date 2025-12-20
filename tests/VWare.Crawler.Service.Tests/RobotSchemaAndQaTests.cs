using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Crawler.Core;
using Crawler.Interfaces;
using Domains.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Execution;
using VWare.Crawler.Service.Shops;
using VWare.Crawler.Service.Sinks;
using VWare.Crawler.Service.Sources;
using Xunit;

namespace VWare.Crawler.Service.Tests
{
    public class RobotSchemaAndQaTests
    {
        [Fact]
        public void SchemaDiscovery_IgnoresNonSupplierHeaders()
        {
            var schema = BuildSchema(
                "2-Normallized Name",
                "3-Category",
                "4-Brand",
                "54-Gooshi Online Links");

            Assert.Single(schema.SupplierColumns);
            Assert.Equal(Shop.GooshiOnline, schema.SupplierColumns[0].Shop);
        }

        [Fact]
        public void UnknownSupplierHeaders_DoNotCreateAttempts()
        {
            var schema = BuildSchema("81-TTAria Link");
            Assert.Empty(schema.SupplierColumns);

            var row = new RobotDataModelRow(schema, new List<string?> { "https://example.test/item" }, 2);
            var attempts = BuildAttempts(schema, row, BuildMappings(Shop.GooshiOnline));

            Assert.Equal(0, attempts);
        }

        [Fact]
        public void EmptySupplierLink_SkipsAttempts()
        {
            var schema = BuildSchema("54-Gooshi Online Links");
            var row = new RobotDataModelRow(schema, new List<string?> { string.Empty }, 2);
            var attempts = BuildAttempts(schema, row, BuildMappings(Shop.GooshiOnline));

            Assert.Equal(0, attempts);
        }

        [Fact]
        public void QaExporter_UsesCanonicalHeaderOrder()
        {
            var legacyField = typeof(GoogleSheetsCrawlerQaExporter)
                .GetField("LegacyHeaders", BindingFlags.Static | BindingFlags.NonPublic);
            var qaField = typeof(GoogleSheetsCrawlerQaExporter)
                .GetField("QaHeaders", BindingFlags.Static | BindingFlags.NonPublic);

            var legacyHeaders = (IReadOnlyList<string>)legacyField!.GetValue(null)!;
            var qaHeaders = (IReadOnlyList<string>)qaField!.GetValue(null)!;

            var expected = new[]
            {
                "Snappshop ID",
                "HSIN",
                "SupplierName",
                "Link",
                "Color",
                "Warranty",
                "PriceRaw",
                "LastCrawledAt",
                "StatusOrError"
            };

            var expectedQa = new[]
            {
                "RecordedAt",
                "CorrelationId",
                "RunId",
                "Environment",
                "Source",
                "Shop",
                "Method",
                "Url",
                "UrlHash",
                "Host",
                "SKU",
                "VariantKey",
                "ColorRequested",
                "WarrantyMonthsRequested",
                "AttemptNo",
                "MaxAttempts",
                "DurationMs",
                "QueuedMs",
                "DelaySeconds",
                "HttpStatus",
                "ErrorCode",
                "ErrorType",
                "ErrorMessageShort",
                "BlockedHint",
                "Outcome",
                "PriceRaw",
                "PriceCurrency",
                "PriceType",
                "Stock",
                "Title",
                "ParseVersion",
                "DbWrite",
                "DbKey",
                "QaWrite",
                "Notes"
            };

            Assert.Equal(expected, legacyHeaders);
            Assert.Equal(expectedQa, qaHeaders);
        }

        private static RobotDataModelSchema BuildSchema(params string[] headers)
        {
            var reader = new GoogleSheetRobotDataModelReader(
                null!,
                NullLogger<GoogleSheetRobotDataModelReader>.Instance);

            var method = typeof(GoogleSheetRobotDataModelReader)
                .GetMethod("BuildSchema", BindingFlags.Instance | BindingFlags.NonPublic)!;

            var headerRow = headers.Select(header => (string?)header).ToList();
            return (RobotDataModelSchema)method.Invoke(reader, new object[] { headerRow })!;
        }

        private static int BuildAttempts(
            RobotDataModelSchema schema,
            RobotDataModelRow row,
            IReadOnlyDictionary<Shop, ShopMapping> mappings)
        {
            var inputSource = CreateInputSource();
            var rowContext = CreateRowContext(row);
            var rowContexts = CreateRowContextList(rowContext);

            var method = typeof(RobotSheetInputSource)
                .GetMethod("BuildSupplierAttempts", BindingFlags.Instance | BindingFlags.NonPublic)!;

            var attempts = method.Invoke(
                inputSource,
                new[] { rowContexts, schema, mappings, null })!;

            return ((ICollection)attempts).Count;
        }

        private static RobotSheetInputSource CreateInputSource()
        {
            return (RobotSheetInputSource)FormatterServices.GetUninitializedObject(typeof(RobotSheetInputSource));
        }

        private static IReadOnlyDictionary<Shop, ShopMapping> BuildMappings(Shop shop)
        {
            var creator = new DummyShopCreator
            {
                IsActive = true,
                Options = new Domains.Models.Crawler.CrawlerOptions
                {
                    Method = CrawlerMethod.HtmlAgilityPack,
                    RepeatCount = 1,
                    Delay = 0
                }
            };

            var profile = new ShopRuntimeProfile
            {
                Shop = shop,
                Options = creator.Options!,
                Method = creator.Options!.Method,
                IsActive = true,
                Creator = creator
            };

            return new Dictionary<Shop, ShopMapping>
            {
                [shop] = new ShopMapping
                {
                    Shop = shop,
                    LinkColumn = 0,
                    ColorColumn = 0,
                    Profile = profile
                }
            };
        }

        private static object CreateRowContext(RobotDataModelRow row)
        {
            var warranty = new WarrantyResolution(null, null, null, null);
            var rowContextType = typeof(RobotSheetInputSource).GetNestedType("RowContext", BindingFlags.NonPublic)!;

            return Activator.CreateInstance(
                rowContextType,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new object[] { row, warranty },
                null)!;
        }

        private static object CreateRowContextList(object rowContext)
        {
            var rowContextType = rowContext.GetType();
            var listType = typeof(List<>).MakeGenericType(rowContextType);
            var list = (IList)Activator.CreateInstance(listType)!;
            list.Add(rowContext);
            return list;
        }

        private sealed class DummyShopCreator : ShopCreator
        {
            public override IShopFactory FactoryMethod()
            {
                return Mock.Of<IShopFactory>();
            }
        }
    }
}
