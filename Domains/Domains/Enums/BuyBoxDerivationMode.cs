namespace Domains.Enums;

/// <summary>
/// Indicates how the BuyBox winner was determined.
/// Used for confidence tracking in QA.
/// </summary>
public enum BuyBoxDerivationMode
{
    /// <summary>
    /// Could not determine BuyBox winner.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// BuyBox determined from IsInBox flag (highest confidence).
    /// </summary>
    InBox = 1,

    /// <summary>
    /// BuyBox determined from SellerRank == 1 (high confidence).
    /// </summary>
    Rank1 = 2,

    /// <summary>
    /// BuyBox inferred from lowest in-stock price (low confidence).
    /// </summary>
    FallbackLowest = 3
}
