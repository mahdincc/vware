using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Clients;
using Crawler.Providers;
using Xunit;

namespace Crawler.Tests
{
    public class Mobile140FixtureTests
    {
        private const string ColorBlue = "\u0622\u0628\u06cc";
        private const string ColorGray = "\u0637\u0648\u0633\u06cc";
        private const string ColorBlack = "\u0645\u0634\u06a9\u06cc";
        private readonly Mobile140ProductMapper _mapper = new();

        [Fact]
        public void ParseMobilePart_ShouldUseCashPrice()
        {
            var path = FindFixturePath("in stock mobile part product page.html", ".html");
            var product = LoadProductFromHtml(path);
            var url = Mobile140ProductMapper.ResolveProductUrl(string.Empty, product.Slug);
            var products = _mapper.MapToProducts(product, url, product.Slug ?? string.Empty);

            var item = Assert.Single(products);
            Assert.True(item.IsInBox);
            Assert.Equal(759000L, item.PriceWithDiscount);
        }

        [Fact]
        public void ParsePowerbank_ShouldUseDiscountedCashPrice()
        {
            var path = FindFixturePath("in stock powerbank product page.html", ".html");
            var product = LoadProductFromHtml(path);
            var url = Mobile140ProductMapper.ResolveProductUrl(string.Empty, product.Slug);
            var products = _mapper.MapToProducts(product, url, product.Slug ?? string.Empty);

            var item = Assert.Single(products);
            Assert.True(item.IsInBox);
            Assert.Equal(1497390L, item.PriceWithDiscount);
        }

        [Fact]
        public void ParseSmartwatchPreview_ShouldUseCashPrice()
        {
            var path = FindFixturePath("Product-Preview in stock smartwatch product page.txt", ".txt");
            var raw = File.ReadAllText(path);
            Assert.True(TryExtractResponseJson(raw, out var json));
            Assert.True(_mapper.TryParseProductPreviewJson(json, out var preview));
            var product = preview!.Data!;
            var url = Mobile140ProductMapper.ResolveProductUrl(string.Empty, product.Slug);
            var products = _mapper.MapToProducts(product, url, product.Slug ?? string.Empty);

            var item = Assert.Single(products);
            Assert.True(item.IsInBox);
            Assert.Equal(7599000L, item.PriceWithDiscount);
        }

        [Fact]
        public void ParseMobileVariants_ShouldExposeColorPrices()
        {
            var path = FindFixturePath("A17", ".html");
            var product = LoadProductFromHtml(path);
            var url = Mobile140ProductMapper.ResolveProductUrl(string.Empty, product.Slug);
            var products = _mapper.MapToProducts(product, url, product.Slug ?? string.Empty);

            Assert.Equal(3, products.Count);

            var priceByColor = products
                .Where(p => !string.IsNullOrWhiteSpace(p.Color))
                .ToDictionary(p => p.Color.Trim(), p => p.PriceWithDiscount);

            Assert.True(priceByColor.TryGetValue(ColorBlue, out var bluePrice));
            Assert.Equal(19777000L, bluePrice);
            Assert.True(priceByColor.TryGetValue(ColorGray, out var grayPrice));
            Assert.Equal(19822000L, grayPrice);
            Assert.True(priceByColor.TryGetValue(ColorBlack, out var blackPrice));
            Assert.Equal(19888000L, blackPrice);
        }

        [Fact]
        public void ParseOutOfStock_ShouldKeepCashPrice()
        {
            var path = FindFixturePath("A05", ".html");
            var product = LoadProductFromHtml(path);
            var url = Mobile140ProductMapper.ResolveProductUrl(string.Empty, product.Slug);
            var products = _mapper.MapToProducts(product, url, product.Slug ?? string.Empty);

            Assert.True(products.Count > 0);
            foreach (var item in products)
            {
                Assert.False(item.IsInBox);
                Assert.Equal("out-of-stock", item.Status);
                Assert.Equal(9799000L, item.PriceWithDiscount);
            }
        }

        private Mobile140Product LoadProductFromHtml(string path)
        {
            var html = File.ReadAllText(path);
            Assert.True(_mapper.TryParseProductFromNextData(html, out var product));
            Assert.NotNull(product);
            return product!;
        }

        private static string FindFixturePath(string contains, string extension)
        {
            var root = GetFixtureRoot();
            var matches = Directory.EnumerateFiles(root, "*" + extension, SearchOption.TopDirectoryOnly)
                .Where(path => Path.GetFileName(path).Contains(contains, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count == 0)
            {
                throw new FileNotFoundException($"Fixture matching '{contains}' not found under {root}.");
            }

            return matches[0];
        }

        private static string GetFixtureRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Viravin.sln")))
            {
                directory = directory.Parent;
            }

            if (directory == null)
            {
                throw new DirectoryNotFoundException("Unable to locate repo root containing Viravin.sln.");
            }

            return Path.Combine(directory.FullName, "Test", "VWare.Crawler.Lab", "Fixtures", "mobile140");
        }

        private static bool TryExtractResponseJson(string raw, out string json)
        {
            json = string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var markerIndex = raw.IndexOf("response body", StringComparison.OrdinalIgnoreCase);
            var start = markerIndex >= 0 ? raw.IndexOf('{', markerIndex) : raw.IndexOf('{');
            if (start < 0)
            {
                var trimmed = raw.Trim();
                if (trimmed.StartsWith("{", StringComparison.Ordinal))
                {
                    json = trimmed;
                    return true;
                }

                return false;
            }

            var end = raw.LastIndexOf('}');
            if (end <= start)
            {
                return false;
            }

            json = raw.Substring(start, end - start + 1).Trim();
            return !string.IsNullOrWhiteSpace(json);
        }
    }

    public class Mobile140ApiClientTests
    {
        [Fact]
        public async Task GetProductPreviewAsync_SendsExpectedHeadersAndBody()
        {
            const string responseJson = "{\"data\":{\"id\":1,\"slug\":\"test-slug\",\"title\":\"Test\",\"variants\":[{\"id\":1,\"options\":[{\"id\":1,\"amount\":123,\"stock\":\"inStock\",\"isShowPrice\":true,\"rebate\":{\"amount\":0}}]}]}}";
            using var handler = new StubHandler(responseJson);
            using var httpClient = new HttpClient(handler)
            {
                BaseAddress = new Uri("https://services.mobile140.com/client/")
            };
            var apiClient = new Mobile140ApiClient(httpClient, new Mobile140ApiClientOptions());

            var response = await apiClient.GetProductPreviewAsync("test-slug");

            Assert.NotNull(response);
            Assert.NotNull(handler.Request);

            var request = handler.Request!;
            Assert.False(request.Headers.Contains("Authorization"));
            Assert.Equal("https://mobile140.com/", request.Headers.Referrer?.ToString());

            Assert.True(request.Headers.TryGetValues("Domain", out var domain));
            Assert.Contains("mobile140.com", domain);

            Assert.True(request.Headers.TryGetValues("Origin", out var origin));
            Assert.Contains("https://mobile140.com", origin);

            Assert.Contains("application/json", request.Headers.Accept.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.False(string.IsNullOrWhiteSpace(request.Headers.UserAgent.ToString()));

            var payloadJson = handler.RequestBody ?? string.Empty;
            using var doc = JsonDocument.Parse(payloadJson);
            var root = doc.RootElement;
            Assert.Equal("test-slug", root.GetProperty("slug").GetString());
            Assert.Equal(2, root.EnumerateObject().Count());

            var types = root.GetProperty("types");
            Assert.Equal(2, types.GetArrayLength());
            Assert.Equal(JsonValueKind.Null, types[0].ValueKind);
            Assert.Equal("zarinplus", types[1].GetString());
        }

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly string _responseJson;

            public HttpRequestMessage? Request { get; private set; }
            public string? RequestBody { get; private set; }

            public StubHandler(string responseJson)
            {
                _responseJson = responseJson;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Request = request;
                if (request.Content != null)
                {
                    RequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
                }

                var response = new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new StringContent(_responseJson, System.Text.Encoding.UTF8, "application/json")
                };
                return response;
            }
        }
    }
}
