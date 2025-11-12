using Newtonsoft.Json;
using System.Collections.Generic;

namespace TestSnappShopAdmin.Models;

public class SnappShopPagination
{
    [JsonProperty("current_page")]
    public int CurrentPage { get; set; }

    [JsonProperty("total")]
    public int Total { get; set; }

    [JsonProperty("total_pages")]
    public int TotalPages { get; set; }

    [JsonProperty("count")]
    public int Count { get; set; }

    [JsonProperty("per_page")]
    public int PerPage { get; set; }
}

public class SnappShopItem
{
    [JsonProperty("id")]
    public string Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; }

    [JsonProperty("href")]
    public string Href { get; set; }
}

public class SnappShopData
{
    [JsonProperty("pagination")]
    public SnappShopPagination Pagination { get; set; }

    [JsonProperty("items")]
    public List<SnappShopItem> Items { get; set; }
}


