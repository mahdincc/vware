namespace TapsiShop.ItemCreator.Models
{
    public class TapsiCreateSourceItem
    {
        public string SourceSimpleProductId { get; set; } = default!;

        public long BaseFinalPrice { get; set; }

        public string? ColorName { get; set; }
    }
}
