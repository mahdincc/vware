using Newtonsoft.Json;
using System.Text.Json.Serialization;

namespace SnappShopAdmin.Models;

#region AllInfo
public class InformationModel
{
    [JsonProperty("status")]
    public bool Status { get; set; }

    [JsonProperty("data")]
    public Information_Data Data { get; set; }
}

public class Information_Data
{
    [JsonProperty("basic_info")]
    public Information_Data_BasicInfo BasicInfo { get; set; }

    [JsonProperty("attributes")]
    public Information_Data_Attributes Attributes { get; set; }

    [JsonProperty("warranties")]
    public List<Information_Data_Warranty> Warranties { get; set; }

    //[JsonProperty("buy_box")]
    //public Information_Data_BuyBox BuyBox { get; set; }

    [JsonProperty("buy_box")]
    public long? BuyBox { get; set; }
}

public class Information_Data_BasicInfo
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("title_en")]
    public string TitleEn { get; set; }

    [JsonProperty("thumbnail")]
    public string Thumbnail { get; set; }

    [JsonProperty("category")]
    public Information_Data_BasicInfo_Category Category { get; set; }

    [JsonProperty("brand")]
    public Information_Data_BasicInfo_Brand Brand { get; set; }

    [JsonProperty("is_original")]
    public bool IsOriginal { get; set; }

    [JsonProperty("product_number")]
    public long ProductNumber { get; set; }

    [JsonProperty("url")]
    public string Url { get; set; }
}

public class Information_Data_BasicInfo_Category
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("is_warranty_required")]
    public bool IsWarrantyRequired { get; set; }

    [JsonProperty("back_color")]
    public string? BackColor { get; set; }
}

public class Information_Data_BasicInfo_Brand
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("title_en")]
    public string TitleEn { get; set; }

    [JsonProperty("back_color")]
    public string? BackColor { get; set; }
}

public class Information_Data_Attributes
{
    [JsonProperty("variation")]
    public Information_Data_Attributes_Variation Variation { get; set; }
}

public class Information_Data_Attributes_Variation
{
    [JsonProperty("items")]
    public List<Information_Data_Attributes_Variation_Item> Items { get; set; }

    [JsonProperty("combinations")]
    public List<object>? Combinations { get; set; }
}

public class Information_Data_Attributes_Variation_Item
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("unit")]
    public string? Unit { get; set; }

    [JsonProperty("swatch_type")]
    public string SwatchType { get; set; }

    [JsonProperty("items")]
    public List<Information_Data_Attributes_Variation_Item_SwatchItem> Items { get; set; }
}

public class Information_Data_Attributes_Variation_Item_SwatchItem
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("swatch_value")]
    public string SwatchValue { get; set; }
}

public class Information_Data_Warranty
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("company_title")]
    public string CompanyTitle { get; set; }

    [JsonProperty("duration")]
    public string Duration { get; set; }

    [JsonProperty("description")]
    public string? Description { get; set; }
}

public class Information_Data_BuyBox
{
    [JsonProperty("price")]
    public long? Price { get; set; }

    [JsonProperty("primary")]
    public long? Primary { get; set; }

    [JsonProperty("secondary")]
    public long? Secondary { get; set; }
}

#endregion

#region SearchInfo
public class SearchInformationModel
{
    [JsonProperty("status")]
    public bool Status { get; set; }

    [JsonProperty("data")]
    public List<SearchInformation_Data> Data { get; set; }

    [JsonProperty("meta")]
    public SearchInformation_Meta Meta { get; set; }
}

public class SearchInformation_Data
{
    [JsonProperty("id")]
    public string ProductCode { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("title_en")]
    public string TitleEn { get; set; }

    [JsonProperty("thumbnail")]
    public string Thumbnail { get; set; }

    [JsonProperty("category")]
    public SearchInformation_Category Category { get; set; }

    [JsonProperty("brand")]
    public SearchInformation_Brand Brand { get; set; }

    [JsonProperty("is_original")]
    public bool IsOriginal { get; set; }

    [JsonProperty("product_number")]
    public long ProductNumber { get; set; }

    [JsonProperty("url")]
    public string Url { get; set; }

    [JsonProperty("is_blacklist")]
    public bool IsBlacklist { get; set; }
}

public class SearchInformation_Category
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("is_warranty_required")]
    public bool IsWarrantyRequired { get; set; }

    [JsonProperty("back_color")]
    public object? BackColor { get; set; }
}

public class SearchInformation_Brand
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("title_en")]
    public string TitleEn { get; set; }

    [JsonProperty("back_color")]
    public object? BackColor { get; set; }
}

public class SearchInformation_Meta
{
    [JsonProperty("pagination")]
    public SearchInformation_Meta_Pagination Pagination { get; set; }
}

public class SearchInformation_Meta_Pagination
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
    public SearchInformation_Meta_Pagination_Links Links { get; set; }
}

public class SearchInformation_Meta_Pagination_Links
{
    [JsonProperty("next")]
    public string? Next { get; set; }

    [JsonProperty("previous")]
    public string? Previous { get; set; }
}

#endregion


#region Categories
public class CategoryModel
{
    [JsonPropertyName("status")]
    public bool Status { get; set; }

    [JsonPropertyName("data")]
    public List<Category_Data> Data { get; set; }
}

public class Category_Data
{
    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; }

    [JsonPropertyName("is_warranty_required")]
    public bool IsWarrantyRequired { get; set; }

    [JsonPropertyName("back_color")]
    public string? BackColor { get; set; }
}

#endregion
