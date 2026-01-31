using System;

namespace Domains
{
    /// <summary>
    /// Append-only price history for supplier offers.
    /// Each crawl that detects a price or status change appends a new event.
    /// </summary>
    public class SupplierPriceEvent
    {
        public long Id { get; set; }

        public Guid OfferId { get; set; }

        public decimal? Price { get; set; }

        public string StockStatus { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        public DateTime EventAtUtc { get; set; }

        public Guid? CrawlerRunId { get; set; }

        public virtual SupplierOffer? Offer { get; set; }
    }
}
