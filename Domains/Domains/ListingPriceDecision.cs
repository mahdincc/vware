using System;

namespace Domains
{
    /// <summary>
    /// Records every price change decision made by the Calculator for a marketplace listing.
    /// Provides a full audit trail of why prices were changed.
    /// </summary>
    public class ListingPriceDecision
    {
        public long Id { get; set; }

        public Guid ListingId { get; set; }

        public decimal? PreviousPrice { get; set; }

        public decimal NewPrice { get; set; }

        /// <summary>
        /// Human-readable reason, e.g. "Supplier Farnaa price: 12000000 + margin"
        /// </summary>
        public string? Reason { get; set; }

        public Guid? BestSupplierOfferId { get; set; }

        public Guid? CalculatorRunId { get; set; }

        public DateTime DecisionAtUtc { get; set; }

        public DateTime? AppliedAtUtc { get; set; }

        public virtual MarketplaceListing? Listing { get; set; }
    }
}
