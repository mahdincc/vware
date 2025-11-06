using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace SnappShopAdmin.Models;

public class OrderListModel
{
    [JsonProperty("status")]
    public bool Status { get; set; }

    [JsonProperty("data")]
    public List<OrderList_Data> Data { get; set; }

    [JsonProperty("meta")]
    public OrderList_Meta Meta { get; set; }
}

public class OrderList_Data
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("product_title")]
    public string ProductTitle { get; set; }

    [JsonProperty("order_package_number")]
    public long OrderPackageNumber { get; set; }

    [JsonProperty("product_number")]
    public long ProductNumber { get; set; }

    [JsonProperty("quantity")]
    public int Quantity { get; set; }

    [JsonProperty("total_price")]
    public long TotalPrice { get; set; }

    [JsonProperty("total_discount")]
    public long TotalDiscount { get; set; }

    [JsonProperty("final_price")]
    public long FinalPrice { get; set; }

    [JsonProperty("final_shipping_fee")]
    public object? FinalShippingFee { get; set; }

    [JsonProperty("delivery_type")]
    public string DeliveryType { get; set; }

    [JsonProperty("status")]
    public string Status { get; set; }

    [JsonProperty("created_at")]
    public string CreatedAt { get; set; }

    [JsonProperty("is_consigned")]
    public bool IsConsigned { get; set; }
}

public class OrderList_Meta
{
    [JsonProperty("pagination")]
    public OrderList_Meta_Pagination Pagination { get; set; }
}

public class OrderList_Meta_Pagination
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
    public OrderList_Meta_Pagination_Links Links { get; set; }
}

public class OrderList_Meta_Pagination_Links
{
    [JsonProperty("next")]
    public string? Next { get; set; }

    [JsonProperty("previous")]
    public string? Previous { get; set; }
}
