using Crawler.Infrastructure.Policies;
using Crawler.Models.Shops;
using Crawler.Providers;
using Xunit;

namespace Crawler.Tests
{
    public class KalamikProviderTests : IDisposable
    {
        private readonly KalamikProvider _provider = new();

        public KalamikProviderTests()
        {
            KalamikPolicy.Shared.ResetForTesting();
            _provider.ResetAbortStateForTesting();
        }

        [Fact]
        public void ParseProductHtml_ShouldParseFields_WhenHtmlIsValid()
        {
            const string url = "https://www.kalamik.com/fa/product/test";
            const string priceDigits = "۸۵۸۵۰۰۰";
            var html = $@"
<html>
  <head>
    <script type=""application/ld+json"">
    {{
        ""@context"": ""https://schema.org/"",
        ""@type"": ""Product"",
        ""name"": ""Test Phone"",
        ""sku"": ""SKU123"",
        ""offers"": {{
            ""price"": ""8585000"",
            ""priceCurrency"": ""IRT"",
            ""availability"": ""https://schema.org/InStock""
        }}
    }}
    </script>
  </head>
  <body>
    <div class=""productPageSingle"">
        <span class=""innerPageTitle"">Test Phone</span>
        <h2 class=""innerPageSubTitle"">Test Phone EN</h2>
        <div class=""productPage__data"">
            <div class=""productPage__data--code"">
                <span class=""code_product change-code"">SKU123</span>
            </div>
        </div>
    </div>
    <div class=""productPage__item__price"">
        <span class=""productPage__item__price--new"">
            <span>{priceDigits}</span>
        </span>
    </div>
    <div class=""colors"">
        <label class=""colorBox__label"">
            <input type=""radio"" data-val=""1"" data-title=""قرمز"">
        </label>
    </div>
    <button class=""productPage__item--btn buy_link""></button>
  </body>
</html>";

            var result = _provider.ParseProductHtml(url, html);

            Assert.Equal(KalamikCrawlStatus.Success, result.Status);
            Assert.False(result.IsBlocked);
            Assert.Equal(8585000, result.Price);
            Assert.True(result.Available);
            Assert.Equal("Test Phone", result.Title);
            Assert.Equal("SKU123", result.Sku);
            Assert.NotEmpty(result.Colors);
            Assert.Equal(html.Length, result.RawHtmlLength);
        }

        [Fact]
        public void ParseProductHtml_ShouldMarkDefaultColor()
        {
            const string url = "https://www.kalamik.com/fa/product/test";
            var html = @"
<html>
  <body>
    <div class=""productPageSingle"">
        <span class=""innerPageTitle"">Test Phone</span>
    </div>
    <div class=""productPage__item__price"">
        <span class=""productPage__item__price--new"">
            <span>100000</span>
        </span>
    </div>
    <div class=""colors"">
        <label class=""colorBox__label"">
            <input type=""radio"" data-val=""1"" data-title=""Red"" checked>
        </label>
        <label class=""colorBox__label"">
            <input type=""radio"" data-val=""2"" data-title=""Blue"">
        </label>
    </div>
    <button class=""productPage__item--btn buy_link""></button>
  </body>
</html>";

            var result = _provider.ParseProductHtml(url, html);

            Assert.Equal(2, result.ColorOptions.Count);
            Assert.True(result.ColorOptions[0].IsDefault);
            Assert.False(result.ColorOptions[1].IsDefault);
        }

        public void Dispose()
        {
            KalamikPolicy.Shared.ResetForTesting();
            _provider.ResetAbortStateForTesting();
        }
    }
}
