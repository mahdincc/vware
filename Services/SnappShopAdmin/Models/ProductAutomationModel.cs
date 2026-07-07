using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SnappShopAdmin.Models;

#region List
public class ProductAutomationListModel
{
    [JsonProperty("status")]
    public bool Status { get; set; }

    [JsonProperty("data")]
    public List<ProductAutomationList_Data>? Data { get; set; }

    [JsonProperty("meta")]
    public ProductAutomation_Meta Meta { get; set; }
}

public class ProductAutomationList_Data
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("sku")]
    public string? Sku { get; set; }

    [JsonProperty("active")]
    public bool Active { get; set; }

    [JsonProperty("capacity")]
    public int? Capacity { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("warehouse_stock")]
    public int WarehouseStock { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("title_en")]
    public string? TitleEn { get; set; }

    [JsonProperty("url")]
    public string? Url { get; set; }

    [JsonProperty("product_number")]
    public long? ProductNumber { get; set; }

    [JsonProperty("thumbnail")]
    public string? Thumbnail { get; set; }

    [JsonProperty("price")]
    public long Price { get; set; }

    [JsonProperty("warranty")]
    public ProductAutomationList_Data_Warranty Warranty { get; set; }

    [JsonProperty("discount")]
    public JToken? Discount { get; set; }

    [JsonProperty("variation_attributes")]
    public List<ProductAutomationList_Data_VariationAttribute>? VariationAttributes { get; set; }

    [JsonProperty("created_at")]
    public DateTime CreatedAt { get; set; }
}

public class ProductAutomationList_Data_Warranty
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("company_title")]
    public string CompanyTitle { get; set; }

    [JsonProperty("duration")]
    public string? Duration { get; set; }

    [JsonProperty("description")]
    public string? Description { get; set; }
}

public class ProductAutomationList_Data_VariationAttribute
{
    [JsonProperty("attribute")]
    public ProductAutomationList_Data_VariationAttribute_Attribute Attribute { get; set; }

    [JsonProperty("value")]
    public ProductAutomationList_Data_VariationAttribute_Value Value { get; set; }
}

public class ProductAutomationList_Data_VariationAttribute_Attribute
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("unit")]
    public object? Unit { get; set; }

    [JsonProperty("swatch_type")]
    public string SwatchType { get; set; }
}

public class ProductAutomationList_Data_VariationAttribute_Value
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("swatch_value")]
    public string SwatchValue { get; set; }
}

public class ProductAutomation_Meta
{
    [JsonProperty("pagination")]
    public ProductAutomation_Meta_Pagination Pagination { get; set; }
}

public class ProductAutomation_Meta_Pagination
{
    [JsonProperty("total")]
    public int Total { get; set; }

    [JsonProperty("count")]
    public int Count { get; set; }

    [JsonProperty("per_page")]
    public int PerPage { get; set; }

    [JsonProperty("current_page")]
    public int CurrentPage { get; set; }

    [JsonProperty("total_pages")]
    public int TotalPages { get; set; }

    [JsonProperty("links")]
    public ProductAutomation_Meta_Pagination_Links Links { get; set; }
}

public class ProductAutomation_Meta_Pagination_Links
{
    [JsonProperty("next")]
    public string? Next { get; set; }

    [JsonProperty("previous")]
    public string? Previous { get; set; }
}
#endregion

#region Product Update
public class ProductAutomationLUpdateModel
{
    [JsonProperty("products")]
    public List<ProductAutomationLUpdate_Product> Products { get; set; }
}

public class ProductAutomationLUpdate_Product
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("sku")]
    public string Sku { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("price")]
    public long Price { get; set; }

    [JsonProperty("capacity")]
    public int? Capacity { get; set; } = null;

    //[JsonProperty("special_price")]
   // public long? SpecialPrice { get; set; } = null;

    //[JsonProperty("special_price_start_at")]
    //public string? SpecialPriceStartAt { get; set; } = null;

    //[JsonProperty("special_price_end_at")]
    //public string? SpecialPriceEndAt { get; set; } = null;

    //[JsonProperty("special_price_stock")]
    //public int? SpecialPriceStock { get; set; } = null;

    //[JsonProperty("has_discount")]
    //public ProductUpdate_HasDiscount? HasDiscount { get; set; } = null;
}

public class ProductAutomationLUpdateResponseModel
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("sku")]
    public string Sku { get; set; }

    [JsonProperty("status")]
    public bool Status { get; set; }

    [JsonProperty("messages")]
    public List<string> Messages { get; set; }
}

#endregion

#region Product Update

public class ProductAutomationChangeUpdateModel
{
    [JsonProperty("products")]
    public List<ProductAutomationChangeUpdate_Product> Products { get; set; }
}
public class ProductAutomationChangeUpdate_Product
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("price")]
    public long Price { get; set; }
}
#endregion
