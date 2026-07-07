using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SnappShopAdmin.Models;

#region List
public class ProductListModel
{
    [JsonProperty("status")]
    public bool Status { get; set; }

    [JsonProperty("data")]
    public List<ProductList_Data>? Data { get; set; }

    [JsonProperty("meta")]
    public ProductList_Meta Meta { get; set; }
}

public class ProductList_Data
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("vendor_product_info_id")]
    public string? VendorProductInfoId { get; set; }

    [JsonProperty("product_id")]
    public string ProductId { get; set; }

    [JsonProperty("parent_product_id")]
    public string ParentProductId { get; set; }

    [JsonProperty("product_number")]
    public long ProductNumber { get; set; }

    [JsonProperty("sku")]
    public string? Sku { get; set; }

    [JsonProperty("active")]
    public bool Active { get; set; }

    [JsonProperty("capacity")]
    public string? Capacity { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("warehouse_stock")]
    public string WarehouseStock { get; set; }

    [JsonProperty("is_original")]
    public bool IsOriginal { get; set; }

    [JsonProperty("is_blacklist")]
    public bool IsBlacklist { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("title_en")]
    public string? TitleEn { get; set; }

    [JsonProperty("url")]
    public string Url { get; set; }

    [JsonProperty("thumbnail")]
    public string Thumbnail { get; set; }

    [JsonProperty("price")]
    public int Price { get; set; }

    [JsonProperty("warranty")]
    public ProductList_Warranty? Warranty { get; set; }

    [JsonProperty("discount")]
    public ProductList_Data_Discount? Discount { get; set; }

    [JsonProperty("promotion")]
    public object? Promotion { get; set; }

    //[JsonProperty("variation_attributes")]
    //public List<object>? VariationAttributes { get; set; }

    [JsonProperty("variation_attributes")]
    public List<ProductList_VariationAttribute> VariationAttributes { get; set; }

    [JsonProperty("created_at")]
    public DateTime CreatedAt { get; set; }

    [JsonProperty("category")]
    public ProductList_Category? Category { get; set; }

    [JsonProperty("brand")]
    public ProductList_Brand? Brand { get; set; }
}

public class ProductList_Category
{
    [JsonProperty("id")]
    public string? Id { get; set; }

    [JsonProperty("title")]
    public string? Title { get; set; }
}

public class ProductList_Brand
{
    [JsonProperty("id")]
    public string? Id { get; set; }

    [JsonProperty("title")]
    public string? Title { get; set; }

    [JsonProperty("title_en")]
    public string? TitleEn { get; set; }
}

public class ProductList_Data_Discount
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("special_price")]
    public long SpecialPrice { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("vendor_share")]
    public long VendorShare { get; set; }

    [JsonProperty("percent")]
    public decimal? Percent { get; set; }

    [JsonProperty("start_at")]
    public string StartAt { get; set; }

    [JsonProperty("end_at")]
    public string EndAt { get; set; }

    [JsonProperty("created_at")]
    public string CreatedAt { get; set; }

    [JsonProperty("updated_at")]
    public string UpdatedAt { get; set; }
}

public class ProductList_VariationAttribute
{
    [JsonProperty("attribute")]
    public ProductList_VariationAttribute_Attribute Attribute { get; set; }

    [JsonProperty("value")]
    public ProductList_VariationAttribute_Value Value { get; set; }
}

public class ProductList_VariationAttribute_Attribute
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("unit")]
    public object Unit { get; set; }

    [JsonProperty("swatch_type")]
    public string SwatchType { get; set; }
}

public class ProductList_VariationAttribute_Value
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("swatch_value")]
    public string SwatchValue { get; set; }
}

public class ProductList_Warranty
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
    public string Description { get; set; }
}

public class ProductList_Meta
{
    [JsonProperty("pagination")]
    public ProductList_Pagination Pagination { get; set; }
}

public class ProductList_Pagination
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
    public int? TotalPages { get; set; }

    [JsonProperty("links")]
    public ProductList_Pagination_Links Links { get; set; }
}

public class ProductList_Pagination_Links
{
    [JsonProperty("next")]
    public string? Next { get; set; }

    [JsonProperty("previous")]
    public string? Previous { get; set; }
}
#endregion

#region Status
public class ProductChangeStatusModel
{
    [JsonProperty("status")]
    public string Status { get; set; }
}
#endregion

#region Product
public class Product
{
    private string? _warrantyId;

    [JsonIgnore]
    public string? WarrantyId
    {
        get => _warrantyId;
        set
        {
            _warrantyId = value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                GuaranteeIds ??= new List<string>();
                if (!GuaranteeIds.Any(id => string.Equals(id, value, StringComparison.OrdinalIgnoreCase)))
                {
                    GuaranteeIds.Add(value);
                }
            }
        }
    }

    [JsonProperty("guarantee_ids")]
    public List<string> GuaranteeIds { get; set; } = new()
    {
        "warranty-nqPLwq",
        "warranty-5DzM4q"
    };

    [JsonProperty("lead_time")]
    public int LeadTime { get; set; }

    [JsonProperty("product_id")]
    public string ProductId { get; set; }

    [JsonProperty("packaging_height")]
    public int PackagingHeight { get; set; }

    [JsonProperty("packaging_length")]
    public int PackagingLength { get; set; }

    [JsonProperty("packaging_weight")]
    public int PackagingWeight { get; set; }

    [JsonProperty("packaging_width")]
    public int PackagingWidth { get; set; }

    [JsonProperty("has_express_delivery")]
    public bool HasExpressDelivery { get; set; }

    [JsonProperty("variations")]
    public List<Product_Variation> Variations { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("price")]
    public long Price { get; set; }

    [JsonProperty("capacity")]
    public int Capacity { get; set; }

    [JsonProperty("sku")]
    public string Sku { get; set; }
}

public class Product_Variation
{
    [JsonProperty("attribute_id")]
    public string AttributeId { get; set; }

    [JsonProperty("attribute_value")]
    public string AttributeValue { get; set; }
}

public class ProductResponseModel
{
    [JsonProperty("inventory_product_id")]
    public string InventoryProductId { get; set; }
}
#endregion

#region Product Update
public class ProductUpdateModel
{
    [JsonProperty("price")]
    public long Price { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("sku")]
    public string Sku { get; set; }

    [JsonProperty("capacity")]
    public int Capacity { get; set; }

    [JsonProperty("lead_time")]
    public int LeadTime { get; set; }

    [JsonProperty("has_discount")]
    public ProductUpdate_HasDiscount HasDiscount { get; set; }

    [JsonProperty("has_express_delivery")]
    public bool HasExpressDelivery { get; set; }

    [JsonProperty("warehouse_stock")]
    public string WarehouseStock { get; set; }

    [JsonProperty("special_price")]
    public long? SpecialPrice { get; set; }

    [JsonProperty("special_price_start_at")]
    public string? SpecialPriceStartAt { get; set; }

    [JsonProperty("special_price_end_at")]
    public string? SpecialPriceEndAt { get; set; }

    [JsonProperty("special_price_stock")]
    public int? SpecialPriceStock { get; set; }

    [JsonProperty("active")]
    public bool Active { get; set; }

    [JsonProperty("packaging_height")]
    public int PackagingHeight { get; set; }

    [JsonProperty("packaging_width")]
    public int PackagingWidth { get; set; }

    [JsonProperty("packaging_weight")]
    public int PackagingWeight { get; set; }

    [JsonProperty("packaging_length")]
    public int PackagingLength { get; set; }
}

public class ProductUpdate_HasDiscount
{
    [JsonProperty("value")]
    public string Value { get; set; }

    [JsonProperty("label")]
    public string Label { get; set; }

    [JsonProperty("id")]
    public string Id { get; set; }
}
#endregion

#region Info
public class ProductInfoModel_Root
{
    [JsonProperty("status")]
    public bool Status { get; set; }

    [JsonProperty("data")]
    public ProductInfoModel_Data Data { get; set; }
}

public class ProductInfoModel_Data
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("vendor_product_info_id")]
    public string? VendorProductInfoId { get; set; }

    [JsonProperty("product_id")]
    public string ProductId { get; set; }

    [JsonProperty("parent_product_id")]
    public string ParentProductId { get; set; }

    [JsonProperty("product_number")]
    public long ProductNumber { get; set; }

    [JsonProperty("sku")]
    public string Sku { get; set; }

    [JsonProperty("active")]
    public bool Active { get; set; }

    [JsonProperty("capacity")]
    public int Capacity { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("warehouse_stock")]
    public int WarehouseStock { get; set; }

    [JsonProperty("is_original")]
    public bool? IsOriginal { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("title_en")]
    public string? TitleEn { get; set; }

    [JsonProperty("url")]
    public string Url { get; set; }

    [JsonProperty("thumbnail")]
    public string Thumbnail { get; set; }

    [JsonProperty("price")]
    public int Price { get; set; }

    [JsonProperty("warranty")]
    public ProductInfoModel_Warranty? Warranty { get; set; }

    [JsonProperty("discount")]
    public object? Discount { get; set; }

    [JsonProperty("promotion")]
    public object? Promotion { get; set; }

    [JsonProperty("variation_attributes")]
    public List<ProductInfoModel_VariationAttributes>? VariationAttributes { get; set; }

    [JsonProperty("created_at")]
    public string CreatedAt { get; set; }

    [JsonProperty("lead_time")]
    public int LeadTime { get; set; }

    [JsonProperty("has_express_delivery")]
    public bool HasExpressDelivery { get; set; }

    [JsonProperty("width")]
    public int Width { get; set; }

    [JsonProperty("height")]
    public int Height { get; set; }

    [JsonProperty("length")]
    public int Length { get; set; }

    [JsonProperty("weight")]
    public int Weight { get; set; }

    [JsonProperty("category")]
    public ProductInfoModel_Category? Category { get; set; }

    [JsonProperty("brand")]
    public ProductInfoModel_Brand? Brand { get; set; }

    [JsonProperty("parent_product_number")]
    public long? ParentProductNumber { get; set; }

    [JsonProperty("has_competitive_buy_box")]
    public bool HasCompetitiveBuyBox { get; set; }

    [JsonProperty("buy_box")]
    public long? BuyBox { get; set; }

    [JsonProperty("is_buy_box_adjustment_enabled")]
    public bool IsBuyBoxAdjustmentEnabled { get; set; }
}

public class ProductInfoModel_Warranty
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
    public string Description { get; set; }
}

public class ProductInfoModel_VariationAttributes
{
    [JsonProperty("attribute")]
    public ProductInfoModel_VariationAttributes_Attribute? Attribute { get; set; }

    [JsonProperty("value")]
    public ProductInfoModel_VariationAttributes_Value? Value { get; set; }
}

public class ProductInfoModel_VariationAttributes_Attribute
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("unit")]
    public string? Unit { get; set; }

    [JsonProperty("swatch_type")]
    public string SwatchType { get; set; }
}

public class ProductInfoModel_VariationAttributes_Value
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("swatch_value")]
    public string SwatchValue { get; set; }
}

public class ProductInfoModel_Category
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

public class ProductInfoModel_Brand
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

#endregion
