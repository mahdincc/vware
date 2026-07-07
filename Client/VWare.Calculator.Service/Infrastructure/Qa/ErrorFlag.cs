namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Standard error flag tokens for QA output.
/// These compact tokens are written to the ErrorFlag column in the QA sheet.
/// </summary>
public static class ErrorFlagTokens
{
    // Supplier/Price errors
    public const string NO_SUPPLIER_DATA = "NO_SUPPLIER_DATA";
    public const string NO_BUYPRICE = "NO_BUYPRICE";
    public const string BUYPRICE_ZERO = "BUYPRICE_ZERO";

    // BuyBox errors
    public const string NO_BUYBOX = "NO_BUYBOX";
    public const string NO_BUYBOX_FLOOR_ONLY = "NO_BUYBOX_FLOOR_ONLY";
    public const string FLOOR_ABOVE_BUYBOX = "FLOOR_ABOVE_BUYBOX";

    // Engine errors
    public const string ENGINE_NULL = "ENGINE_NULL";
    public const string ZERO_PRICE = "ZERO_PRICE";

    // Product lookup errors
    public const string SNP_LOOKUP_FAIL = "SNP_LOOKUP_FAIL";
    public const string SNP_UNIQID_NOT_FOUND = "SNP_UNIQID_NOT_FOUND";

    // Category/Profile errors
    public const string NO_PROFILE_DEFAULT = "NO_PROFILE_DEFAULT";
    public const string CATEGORY_MISSING = "CATEGORY_MISSING";

    // Crawler/Color errors
    public const string CRAWL_COLOR_MISMATCH = "CRAWL_COLOR_MISMATCH";
    public const string CRAWL_WARRANTY_MISMATCH = "CRAWL_WARRANTY_MISMATCH";
    public const string CRAWL_STALE = "CRAWL_STALE";

    // Sheet errors
    public const string SHEET_ROW_NOT_FOUND = "SHEET_ROW_NOT_FOUND";
    public const string SHEET_WRITE_FAIL = "SHEET_WRITE_FAIL";
    public const string SHEET_EMPTY_LINK = "SHEET_EMPTY_LINK";
    public const string SHEET_INVALID_ID = "SHEET_INVALID_ID";

    // Exception
    public const string EXCEPTION = "EXCEPTION";
}

/// <summary>
/// Aggregates error flags during item processing.
/// Thread-safe for single-item processing context.
/// </summary>
public class ErrorFlagAggregator
{
    private readonly HashSet<string> _flags = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Adds an error flag token.
    /// </summary>
    public void Add(string token)
    {
        if (!string.IsNullOrWhiteSpace(token))
        {
            _flags.Add(token);
        }
    }

    /// <summary>
    /// Adds an error flag token with optional condition.
    /// </summary>
    public void AddIf(bool condition, string token)
    {
        if (condition)
        {
            Add(token);
        }
    }

    /// <summary>
    /// Checks if a specific flag is present.
    /// </summary>
    public bool Has(string token) => _flags.Contains(token);

    /// <summary>
    /// Returns true if any errors have been recorded.
    /// </summary>
    public bool HasErrors => _flags.Count > 0;

    /// <summary>
    /// Gets the count of error flags.
    /// </summary>
    public int Count => _flags.Count;

    /// <summary>
    /// Returns the compact error string for the QA sheet.
    /// Empty string if no errors.
    /// </summary>
    public string ToErrorString()
    {
        if (_flags.Count == 0)
            return string.Empty;

        return string.Join("|", _flags.OrderBy(f => f));
    }

    /// <summary>
    /// Returns all flags as a list.
    /// </summary>
    public IReadOnlyList<string> GetFlags() => _flags.ToList();

    /// <summary>
    /// Clears all flags.
    /// </summary>
    public void Clear() => _flags.Clear();
}
