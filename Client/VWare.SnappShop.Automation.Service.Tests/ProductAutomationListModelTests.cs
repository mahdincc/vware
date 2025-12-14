using Newtonsoft.Json;
using SnappShopAdmin.Models;
using Xunit;

namespace VWare.SnappShop.Automation.Service.Tests;

public class ProductAutomationListModelTests
{
    [Theory]
    [InlineData("123", "123")]
    [InlineData("\"cdXw34\"", "cdXw34")]
    [InlineData("{\"id\":\"cdXw34\"}", "cdXw34")]
    [InlineData("{\"value\":123}", "123")]
    public void Deserialize_ProductList_AllowsFlexibleDiscountShapes(string discountJson, string expectedValue)
    {
        var payload = BuildPayload(discountJson);
        var model = JsonConvert.DeserializeObject<ProductAutomationListModel>(payload);

        Assert.NotNull(model);
        Assert.NotNull(model!.Data);
        Assert.Single(model.Data!);

        var product = model.Data![0];
        Assert.Equal("prod-1", product.Id);
        Assert.NotNull(product.Discount);
        Assert.Contains(expectedValue, product.Discount!.ToString());
        Assert.True(model.Status);
        Assert.NotNull(model.Meta);
        Assert.NotNull(model.Meta.Pagination);
    }

    private static string BuildPayload(string discountJson)
    {
        return $@"{{
  ""status"": true,
  ""data"": [
    {{
      ""id"": ""prod-1"",
      ""sku"": ""sku-1"",
      ""active"": true,
      ""capacity"": 1,
      ""stock"": 2,
      ""warehouse_stock"": 3,
      ""title"": ""Sample"",
      ""title_en"": ""Sample"",
      ""thumbnail"": ""thumb"",
      ""price"": 1200,
      ""warranty"": {{
        ""id"": ""w-1"",
        ""title"": ""w"",
        ""company_title"": ""company"",
        ""duration"": ""12"",
        ""description"": ""desc""
      }},
      ""discount"": {discountJson},
      ""variation_attributes"": [],
      ""created_at"": ""2024-01-01T00:00:00Z""
    }}
  ],
  ""meta"": {{
    ""pagination"": {{
      ""total"": 1,
      ""count"": 1,
      ""per_page"": 10,
      ""current_page"": 1,
      ""total_pages"": 1,
      ""links"": {{ ""next"": null, ""previous"": null }}
    }}
  }}
}}";
    }
}
