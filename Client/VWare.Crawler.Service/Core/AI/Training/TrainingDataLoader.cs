using System.Text;
using System.Text.RegularExpressions;
using Domains.Enums;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.Core.AI.Training;

/// <summary>
/// Loads verified product-to-link mappings from the Robot Data Model CSV
/// to use as training data for the link matcher.
/// </summary>
public sealed class TrainingDataLoader
{
    private readonly ILogger<TrainingDataLoader> _logger;

    // Column indices in the CSV (0-based)
    private const int SnappshopNameColumn = 7;  // "8-Snappshop Name"
    private const int BrandColumn = 3;          // "4-Brand"
    private const int CategoryColumn = 2;       // "3-Category"
    private const int ColorColumn = 10;         // "11-SnappShop Color"
    private const int Mobile140LinkColumn = 16; // "21-Mobile140 Links"
    private const int GooshiOnlineLinkColumn = 34; // "54-Gooshi Online Links"
    private const int FarnaaLinkColumn = 22;    // "34-Farnaa Link"
    private const int TechnolifeLinkColumn = 24; // "37-Technolife Link"
    private const int KalamikLinkColumn = 46;   // "74-Kalamik Links"
    private const int DigikalaLinkColumn = 48;  // "77-Digikala Links"

    public TrainingDataLoader(ILogger<TrainingDataLoader> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Loads all verified mappings from the CSV file.
    /// </summary>
    public async Task<TrainingDataSet> LoadFromCsvAsync(
        string csvPath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(csvPath))
        {
            _logger.LogError("Training data CSV not found: {Path}", csvPath);
            return new TrainingDataSet();
        }

        var mappings = new List<VerifiedProductMapping>();
        var lineNumber = 0;

        try
        {
            using var reader = new StreamReader(csvPath, Encoding.UTF8);

            // Skip header
            await reader.ReadLineAsync(cancellationToken);
            lineNumber++;

            while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken);
                lineNumber++;

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var columns = ParseCsvLine(line);
                var productName = GetColumnValue(columns, SnappshopNameColumn);

                if (string.IsNullOrWhiteSpace(productName))
                    continue;

                var brand = GetColumnValue(columns, BrandColumn);
                var category = GetColumnValue(columns, CategoryColumn);
                var color = GetColumnValue(columns, ColorColumn);

                // Extract links for each supplier
                var supplierLinks = new Dictionary<Shop, string>();

                AddLinkIfValid(supplierLinks, Shop.Mobile140, GetColumnValue(columns, Mobile140LinkColumn));
                AddLinkIfValid(supplierLinks, Shop.GooshiOnline, GetColumnValue(columns, GooshiOnlineLinkColumn));
                AddLinkIfValid(supplierLinks, Shop.Farnaa, GetColumnValue(columns, FarnaaLinkColumn));
                AddLinkIfValid(supplierLinks, Shop.TechnoLife, GetColumnValue(columns, TechnolifeLinkColumn));
                AddLinkIfValid(supplierLinks, Shop.Kalamik, GetColumnValue(columns, KalamikLinkColumn));
                AddLinkIfValid(supplierLinks, Shop.Digikala, GetColumnValue(columns, DigikalaLinkColumn));

                if (supplierLinks.Count == 0)
                    continue;

                mappings.Add(new VerifiedProductMapping
                {
                    SourceProductName = productName,
                    Brand = brand,
                    Category = category,
                    Color = color,
                    VerifiedLinks = supplierLinks,
                    RowNumber = lineNumber
                });
            }

            _logger.LogInformation(
                "Loaded {Count} verified mappings from training data",
                mappings.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load training data from CSV at line {Line}", lineNumber);
        }

        return new TrainingDataSet(mappings);
    }

    /// <summary>
    /// Loads mappings for a specific shop.
    /// </summary>
    public async Task<IReadOnlyList<VerifiedProductMapping>> LoadForShopAsync(
        string csvPath,
        Shop shop,
        CancellationToken cancellationToken = default)
    {
        var dataSet = await LoadFromCsvAsync(csvPath, cancellationToken);
        return dataSet.GetMappingsForShop(shop);
    }

    private static void AddLinkIfValid(Dictionary<Shop, string> links, Shop shop, string? link)
    {
        if (string.IsNullOrWhiteSpace(link))
            return;

        var trimmed = link.Trim();

        // Skip placeholder values
        if (trimmed == "-" || trimmed.Equals("no", StringComparison.OrdinalIgnoreCase))
            return;

        // Validate it looks like a URL
        if (!trimmed.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            return;

        links[shop] = trimmed;
    }

    private static string? GetColumnValue(IReadOnlyList<string> columns, int index)
    {
        if (index < 0 || index >= columns.Count)
            return null;

        var value = columns[index]?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var values = new List<string>();
        if (string.IsNullOrEmpty(line))
            return values;

        var sb = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                values.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }

        values.Add(sb.ToString());
        return values;
    }
}

/// <summary>
/// A verified mapping between a SnappShop product and supplier links.
/// </summary>
public sealed record VerifiedProductMapping
{
    /// <summary>
    /// SnappShop product name (Persian).
    /// </summary>
    public required string SourceProductName { get; init; }

    /// <summary>
    /// Product brand.
    /// </summary>
    public string? Brand { get; init; }

    /// <summary>
    /// Product category.
    /// </summary>
    public string? Category { get; init; }

    /// <summary>
    /// Product color.
    /// </summary>
    public string? Color { get; init; }

    /// <summary>
    /// Verified links to supplier product pages, keyed by shop.
    /// </summary>
    public required IReadOnlyDictionary<Shop, string> VerifiedLinks { get; init; }

    /// <summary>
    /// Row number in source CSV for reference.
    /// </summary>
    public int RowNumber { get; init; }

    /// <summary>
    /// Extracts the URL slug from a verified link.
    /// </summary>
    public string? GetUrlSlug(Shop shop)
    {
        if (!VerifiedLinks.TryGetValue(shop, out var link))
            return null;

        return ExtractSlugFromUrl(link, shop);
    }

    private static string? ExtractSlugFromUrl(string url, Shop shop)
    {
        // Extract the product slug from the URL
        var patterns = shop switch
        {
            Shop.Mobile140 => @"mobile140\.com/product-single/([^/?\s]+)",
            Shop.GooshiOnline => @"gooshi\.online/([^/?\s]+)$",
            Shop.Farnaa => @"farnaa\.com/product/\d+/[^/]+/([^/?\s]+)",
            Shop.TechnoLife => @"technolife\.(?:com|ir)/product-(\d+/[^/?\s]+)",
            Shop.Kalamik => @"kalamik\.com/product/\d+/([^/?\s]+)",
            Shop.Digikala => @"digikala\.com/product/(dkp-[^/?\s]+)",
            _ => null
        };

        if (patterns == null)
            return null;

        var match = Regex.Match(url, patterns, RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }
}

/// <summary>
/// A set of training data with verified mappings.
/// </summary>
public sealed class TrainingDataSet
{
    private readonly IReadOnlyList<VerifiedProductMapping> _mappings;
    private readonly Dictionary<Shop, List<VerifiedProductMapping>> _byShop;

    public TrainingDataSet() : this([])
    {
    }

    public TrainingDataSet(IReadOnlyList<VerifiedProductMapping> mappings)
    {
        _mappings = mappings;
        _byShop = new Dictionary<Shop, List<VerifiedProductMapping>>();

        foreach (var mapping in mappings)
        {
            foreach (var shop in mapping.VerifiedLinks.Keys)
            {
                if (!_byShop.TryGetValue(shop, out var list))
                {
                    list = [];
                    _byShop[shop] = list;
                }
                list.Add(mapping);
            }
        }
    }

    /// <summary>
    /// All mappings in the training set.
    /// </summary>
    public IReadOnlyList<VerifiedProductMapping> AllMappings => _mappings;

    /// <summary>
    /// Total count of mappings.
    /// </summary>
    public int Count => _mappings.Count;

    /// <summary>
    /// Gets mappings that have a verified link for a specific shop.
    /// </summary>
    public IReadOnlyList<VerifiedProductMapping> GetMappingsForShop(Shop shop)
    {
        return _byShop.TryGetValue(shop, out var list) ? list : [];
    }

    /// <summary>
    /// Gets the count of verified links for a specific shop.
    /// </summary>
    public int GetCountForShop(Shop shop)
    {
        return _byShop.TryGetValue(shop, out var list) ? list.Count : 0;
    }

    /// <summary>
    /// Gets statistics about the training data.
    /// </summary>
    public TrainingDataStats GetStats()
    {
        var shopCounts = _byShop.ToDictionary(kv => kv.Key, kv => kv.Value.Count);
        var uniqueSlugs = new Dictionary<Shop, int>();

        foreach (var (shop, mappings) in _byShop)
        {
            var slugs = mappings
                .Select(m => m.GetUrlSlug(shop))
                .Where(s => !string.IsNullOrEmpty(s))
                .Distinct()
                .Count();
            uniqueSlugs[shop] = slugs;
        }

        return new TrainingDataStats
        {
            TotalMappings = _mappings.Count,
            MappingsPerShop = shopCounts,
            UniqueSlugsPerShop = uniqueSlugs
        };
    }
}

/// <summary>
/// Statistics about training data.
/// </summary>
public sealed record TrainingDataStats
{
    public int TotalMappings { get; init; }
    public IReadOnlyDictionary<Shop, int> MappingsPerShop { get; init; } = new Dictionary<Shop, int>();
    public IReadOnlyDictionary<Shop, int> UniqueSlugsPerShop { get; init; } = new Dictionary<Shop, int>();
}
