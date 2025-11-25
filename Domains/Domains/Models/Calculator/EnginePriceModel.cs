namespace Domains.Models.Calculator
{
    public class EnginePriceModel
    {
        public long PurchasePrice { get; set; }
        public long SellingPrice { get; set; }
        public decimal FloorPrice { get; set; }
        public bool IsNoCompetitor { get; set; }

        public string? Link { get; set; } = null;
        public long? MainPrice { get; set; } = null;
        public Domains.Enums.Shop Shop { get; set; }

        public System.Guid? ProductId { get; set; } = null;
    }
}
