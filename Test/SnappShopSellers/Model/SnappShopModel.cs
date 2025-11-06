using Newtonsoft.Json;
using System.Collections.Generic;

namespace SnappShopSellers.Model
{
    public class SnappShopModel
    {
        [JsonProperty("status")]
        public bool Status { get; set; }

        [JsonProperty("data")]
        public Data Data { get; set; }
    }

    public class Data
    {
        [JsonProperty("has_service")]
        public bool HasService { get; set; }

        [JsonProperty("menus")]
        public object Menus { get; set; }

        [JsonProperty("page")]
        public Page Page { get; set; }

        [JsonProperty("structure")]
        public List<Structure> Structure { get; set; }

        [JsonProperty("top_banner")]
        public object TopBanner { get; set; }
    }

    public class Page
    {
        [JsonProperty("hash_id")]
        public string HashId { get; set; }

        [JsonProperty("page_type")]
        public string PageType { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("canonical_url")]
        public string CanonicalUrl { get; set; }

        [JsonProperty("redirect_url")]
        public string RedirectUrl { get; set; }

        [JsonProperty("no_index")]
        public bool NoIndex { get; set; }

        [JsonProperty("status_code")]
        public int StatusCode { get; set; }

        [JsonProperty("device")]
        public string Device { get; set; }

        [JsonProperty("platform")]
        public string Platform { get; set; }

        [JsonProperty("source")]
        public string Source { get; set; }
    }

    public class Structure
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("section_type")]
        public string SectionType { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("image")]
        public Image Image { get; set; }

        [JsonProperty("background_color")]
        public string BackgroundColor { get; set; }

        [JsonProperty("color")]
        public string Color { get; set; }

        [JsonProperty("rating")]
        public int Rating { get; set; }

        [JsonProperty("performance")]
        public Performance Performance { get; set; }

        [JsonProperty("sort")]
        public List<Sort> Sort { get; set; }

        [JsonProperty("filter")]
        public List<Filter> Filter { get; set; }

        [JsonProperty("pagination")]
        public Pagination Pagination { get; set; }

        [JsonProperty("sub_categories")]
        public List<SubCategory>? SubCategories { get; set; }

        [JsonProperty("items")]
        public List<Item> Items { get; set; }
    }

    public class Image
    {
        [JsonProperty("src")]
        public string Src { get; set; }

        [JsonProperty("alt")]
        public string Alt { get; set; }
    }

    public class Performance
    {
        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("color")]
        public string Color { get; set; }

        [JsonProperty("icon_name")]
        public string IconName { get; set; }
    }

    public class Sort
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("is_selected")]
        public bool IsSelected { get; set; }
    }

    public class Filter
    {
        [JsonProperty("filter_id")]
        public string FilterId { get; set; }

        [JsonProperty("filter_type")]
        public string FilterType { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("icon_name")]
        public string? IconName { get; set; }

        [JsonProperty("is_emphasize")]
        public bool? IsEmphasize { get; set; }

        [JsonProperty("items")]
        public List<FilterItem>? Items { get; set; }

        [JsonProperty("defaultValue")]
        public bool? DefaultValue { get; set; }
    }

    public class FilterItem
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("is_selected")]
        public bool IsSelected { get; set; }

        [JsonProperty("second_title")]
        public string SecondTitle { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }
    }

    public class Pagination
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

    public class SubCategory
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("is_selected")]
        public bool IsSelected { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("href")]
        public string Href { get; set; }

        [JsonProperty("target")]
        public string Target { get; set; }

        [JsonProperty("rel")]
        public string Rel { get; set; }
    }

    public class Item
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("image")]
        public Image Image { get; set; }

        [JsonProperty("colors")]
        public List<Color> Colors { get; set; }

        [JsonProperty("is_fake")]
        public bool IsFake { get; set; }

        [JsonProperty("in_campaign")]
        public InCampaign InCampaign { get; set; }

        [JsonProperty("badge")]
        public string Badge { get; set; }

        [JsonProperty("price")]
        public Price Price { get; set; }

        [JsonProperty("href")]
        public string Href { get; set; }

        [JsonProperty("rel")]
        public string Rel { get; set; }

        [JsonProperty("target")]
        public string Target { get; set; }

        [JsonProperty("parent_category_name")]
        public string ParentCategoryName { get; set; }

        [JsonProperty("vendor_name")]
        public string VendorName { get; set; }

        [JsonProperty("state")]
        public State State { get; set; }
    }

    public class Color
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }
    }

    public class InCampaign
    {
        [JsonProperty("campaign_name")]
        public string CampaignName { get; set; }

        [JsonProperty("start_date")]
        public string StartDate { get; set; }

        [JsonProperty("end_date")]
        public string EndDate { get; set; }
    }

    public class Price
    {
        [JsonProperty("price")]
        public int PriceValue { get; set; }

        [JsonProperty("discounted_price")]
        public int? DiscountedPrice { get; set; }

        [JsonProperty("discount")]
        public int? Discount { get; set; }

        [JsonProperty("start_at")]
        public string StartAt { get; set; }

        [JsonProperty("end_at")]
        public string EndAt { get; set; }
    }

    public class State
    {
        [JsonProperty("rate_count")]
        public int RateCount { get; set; }

        [JsonProperty("rate")]
        public int Rate { get; set; }
    }

}
