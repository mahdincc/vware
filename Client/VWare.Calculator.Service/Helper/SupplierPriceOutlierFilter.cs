using Domains.Enums;
using System.Collections.ObjectModel;

namespace VWare.Calculator.Service.Helper;

/// <summary>
/// Provides median-based filtering to drop supplier prices that are outliers both
/// against the current batch and against the most recent market price.
/// Thresholds are configurable via parameters to allow future tuning without code changes.
/// </summary>
public static class SupplierPriceOutlierFilter
{
    /// <summary>
    /// Filters supplier offers whose prices are outliers compared to the batch median and the historical price.
    /// Falls back to the original list when all offers are removed.
    /// </summary>
    /// <param name="offers">Supplier offers for a single product.</param>
    /// <param name="lastMarketPrice">Last stored market price for the product (0 or null to disable history check).</param>
    /// <param name="batchThreshold">Maximum allowed relative deviation from the batch median (e.g., 0.15m = 15%).</param>
    /// <param name="historyLowerFactor">Lower bound multiplier for historical price (e.g., 0.6m = 60%).</param>
    /// <param name="historyUpperFactor">Upper bound multiplier for historical price (e.g., 1.4m = 140%).</param>
    public static SupplierPriceOutlierFilterResult Filter(
        IReadOnlyCollection<SupplierPriceItem> offers,
        decimal? lastMarketPrice,
        decimal batchThreshold = 0.15m,
        decimal historyLowerFactor = 0.6m,
        decimal historyUpperFactor = 1.4m)
    {
        if (offers == null)
        {
            throw new ArgumentNullException(nameof(offers));
        }

        var validOffers = offers.Where(o => o.SupplierPrice > 0).ToList();
        if (validOffers.Count == 0)
        {
            return BuildResult(validOffers, Array.Empty<SupplierPriceItem>(), baseline: 0, usedFallback: false);
        }

        var sortedPrices = validOffers
            .Select(o => o.SupplierPrice)
            .OrderBy(p => p)
            .ToList();

        var baseline = GetMedian(sortedPrices);
        if (baseline <= 0)
        {
            return BuildResult(validOffers, Array.Empty<SupplierPriceItem>(), baseline, usedFallback: false);
        }

        var filtered = new List<SupplierPriceItem>();
        var removed = new List<SupplierPriceItem>();

        foreach (var offer in validOffers)
        {
            var deviationBatch = Math.Abs(offer.SupplierPrice - baseline) / baseline;
            var isBatchOutlier = deviationBatch > batchThreshold;

            var isHistoryOutlier = false;
            if (lastMarketPrice.HasValue && lastMarketPrice.Value > 0)
            {
                var lowerBound = lastMarketPrice.Value * historyLowerFactor;
                var upperBound = lastMarketPrice.Value * historyUpperFactor;
                isHistoryOutlier = offer.SupplierPrice < lowerBound || offer.SupplierPrice > upperBound;
            }

            if (isBatchOutlier && isHistoryOutlier)
            {
                removed.Add(offer);
                continue;
            }

            filtered.Add(offer);
        }

        var usedFallback = filtered.Count == 0 && validOffers.Count > 0;
        if (usedFallback)
        {
            filtered = validOffers;
        }

        return BuildResult(filtered, removed, baseline, usedFallback);
    }

    /// <summary>
    /// Expects values sorted in ascending order and returns the median.
    /// </summary>
    public static decimal GetMedian(List<decimal> sortedValues)
    {
        if (sortedValues == null)
        {
            throw new ArgumentNullException(nameof(sortedValues));
        }

        if (sortedValues.Count == 0)
        {
            return 0;
        }

        var middle = sortedValues.Count / 2;
        if (sortedValues.Count % 2 == 1)
        {
            return sortedValues[middle];
        }

        return (sortedValues[middle - 1] + sortedValues[middle]) / 2m;
    }

    private static SupplierPriceOutlierFilterResult BuildResult(
        IEnumerable<SupplierPriceItem> filtered,
        IEnumerable<SupplierPriceItem> removed,
        decimal baseline,
        bool usedFallback)
    {
        var filteredList = filtered.ToList();
        var removedList = removed.ToList();

        return new SupplierPriceOutlierFilterResult
        {
            FilteredOffers = new ReadOnlyCollection<SupplierPriceItem>(filteredList),
            RemovedOffers = new ReadOnlyCollection<SupplierPriceItem>(removedList),
            BaselinePrice = baseline,
            UsedFallback = usedFallback
        };
    }
}

public sealed record SupplierPriceItem
{
    public Guid? ProductId { get; init; }

    public string ProductCode { get; init; } = string.Empty;

    public Guid? CrawlerId { get; init; }

    public string Seller { get; init; } = string.Empty;

    public Shop Shop { get; init; }

    public decimal SupplierPrice { get; init; }

    public DateTime? InsertDateTime { get; init; }
}

public sealed record SupplierPriceOutlierFilterResult
{
    public required IReadOnlyList<SupplierPriceItem> FilteredOffers { get; init; }

    public required IReadOnlyList<SupplierPriceItem> RemovedOffers { get; init; }

    public decimal BaselinePrice { get; init; }

    public bool UsedFallback { get; init; }
}
