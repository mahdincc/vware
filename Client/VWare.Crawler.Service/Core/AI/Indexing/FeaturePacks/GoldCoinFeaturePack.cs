namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Feature pack for Gold Coins and Bullion.
/// </summary>
public sealed class GoldCoinFeaturePack : BaseFeaturePack
{
    #region Hard Reject Fields (mismatch => reject)
    /// <summary>Asset kind. Required: Coin | Bar | Bullion | MeltedGold</summary>
    public string AssetKind { get; set; } = "Coin";

    /// <summary>Coin type (Quarter/Half/Full/Gram). Hard Reject.</summary>
    public string? CoinType { get; set; }

    /// <summary>Design (Old/New). Hard Reject.</summary>
    public string? Design { get; set; }

    /// <summary>Mint year type (Before 1386 / specific year). Hard Reject.</summary>
    public string? MintYearType { get; set; }

    /// <summary>Issuer (BaharAzadi/Emami/Parsian). Hard Reject.</summary>
    public string? Issuer { get; set; }

    /// <summary>Weight in grams. Hard Reject if present.</summary>
    public double? WeightGram { get; set; }

    /// <summary>Purity (24/22/18). Hard Reject if present.</summary>
    public int? Purity { get; set; }
    #endregion

    #region Soft Fields (helps if present)
    /// <summary>Packaging type (capsule/blister).</summary>
    public string? Packaging { get; set; }
    #endregion

    #region Non-Identity Metadata
    /// <summary>Offer type (Cash/Installment). NOT for matching.</summary>
    public string? OfferType { get; set; }
    #endregion

    public override string? GetDiscriminator() => AssetKind;

    public override string GetVariantMatchSignature()
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(CoinType)) parts.Add(CoinType);
        if (!string.IsNullOrEmpty(Design)) parts.Add(Design);
        if (WeightGram.HasValue) parts.Add($"{WeightGram}g");
        if (Purity.HasValue) parts.Add($"{Purity}K");

        return string.Join("-", parts);
    }

    public override Dictionary<string, object?> GetHardRejectFields() => new()
    {
        ["AssetKind"] = AssetKind,
        ["CoinType"] = CoinType,
        ["Design"] = Design,
        ["MintYearType"] = MintYearType,
        ["Issuer"] = Issuer,
        ["WeightGram"] = WeightGram,
        ["Purity"] = Purity,
    };

    public override Dictionary<string, object?> GetSoftFields() => new()
    {
        ["Packaging"] = Packaging,
    };
}
