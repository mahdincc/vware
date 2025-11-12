using Newtonsoft.Json;

namespace TestSnappShopAdmin.Models;

public class RequestSnappShopData
{
    [JsonProperty("is_available")]
    public bool IsAvailable { get; set; }

    [JsonProperty("slug")]
    public string Slug { get; set; }

    [JsonProperty("slug_2")]
    public string Slug2 { get; set; }

    [JsonProperty("render")]
    public int Render { get; set; }

    [JsonProperty("page_type")]
    public string PageType { get; set; }

    [JsonProperty("skip")]
    public int Skip { get; set; }
}
