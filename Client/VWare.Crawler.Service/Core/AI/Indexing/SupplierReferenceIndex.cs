using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Domains.Enums;

namespace VWare.Crawler.Service.Core.AI.Indexing;

/// <summary>
/// Container for indexed supplier products per category.
/// Supports Save/Load JSON and provides lookup indexes for efficient matching.
/// </summary>
public class SupplierReferenceIndex
{
    /// <summary>Supplier name (e.g., "Mobile140", "Farnaa").</summary>
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>Category code (e.g., "Mobile", "Laptop").</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Category name/label.</summary>
    public string CategoryName { get; set; } = string.Empty;

    /// <summary>When the index was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When the index was last updated.</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Total number of products indexed.</summary>
    public int TotalProducts { get; set; }

    /// <summary>Number of products with high extraction confidence.</summary>
    public int HighConfidenceCount { get; set; }

    /// <summary>Number of products with medium extraction confidence.</summary>
    public int MediumConfidenceCount { get; set; }

    /// <summary>Number of products with low extraction confidence.</summary>
    public int LowConfidenceCount { get; set; }

    /// <summary>All indexed products.</summary>
    public List<SupplierProduct> Products { get; set; } = new();

    // Runtime indexes (not serialized)
    [JsonIgnore]
    public Dictionary<string, List<SupplierProduct>> ByBrand { get; private set; } = new();

    [JsonIgnore]
    public Dictionary<string, SupplierProduct> ByUrl { get; private set; } = new();

    [JsonIgnore]
    public Dictionary<string, List<SupplierProduct>> ByPartNumber { get; private set; } = new();

    [JsonIgnore]
    public Dictionary<string, List<SupplierProduct>> ByModel { get; private set; } = new();

    /// <summary>
    /// Builds runtime lookup indexes for efficient querying.
    /// Call this after loading from JSON or after adding products.
    /// </summary>
    public void BuildIndexes()
    {
        ByBrand = Products
            .Where(p => !string.IsNullOrEmpty(p.BrandCode))
            .GroupBy(p => p.BrandCode.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        ByUrl = Products
            .Where(p => !string.IsNullOrEmpty(p.Url))
            .GroupBy(p => p.Url)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        ByPartNumber = Products
            .Where(p => !string.IsNullOrEmpty(p.PartNumber))
            .GroupBy(p => NormalizePartNumber(p.PartNumber!))
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        ByModel = Products
            .Where(p => !string.IsNullOrEmpty(p.Model))
            .GroupBy(p => NormalizeModel(p.Model!))
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gets products that are suitable for matching (medium+ confidence).
    /// </summary>
    public IEnumerable<SupplierProduct> GetMatchableProducts() =>
        Products.Where(p => p.ExtractionConfidence >= 40);

    /// <summary>
    /// Gets products by brand code.
    /// </summary>
    public List<SupplierProduct> GetByBrand(string brandCode)
    {
        if (string.IsNullOrEmpty(brandCode)) return new List<SupplierProduct>();
        return ByBrand.TryGetValue(brandCode.ToLowerInvariant(), out var products)
            ? products
            : new List<SupplierProduct>();
    }

    /// <summary>
    /// Gets product by URL.
    /// </summary>
    public SupplierProduct? GetByUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return null;
        return ByUrl.TryGetValue(url, out var product) ? product : null;
    }

    /// <summary>
    /// Gets products by part number.
    /// </summary>
    public List<SupplierProduct> GetByPartNumber(string partNumber)
    {
        if (string.IsNullOrEmpty(partNumber)) return new List<SupplierProduct>();
        var normalized = NormalizePartNumber(partNumber);
        return ByPartNumber.TryGetValue(normalized, out var products)
            ? products
            : new List<SupplierProduct>();
    }

    /// <summary>
    /// Gets unique brands in the index.
    /// </summary>
    public Dictionary<string, int> GetBrandCounts() =>
        ByBrand.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Count);

    /// <summary>
    /// Updates confidence counts based on current products.
    /// </summary>
    public void UpdateCounts()
    {
        TotalProducts = Products.Count;
        HighConfidenceCount = Products.Count(p => p.ExtractionConfidence >= 70);
        MediumConfidenceCount = Products.Count(p => p.ExtractionConfidence >= 40 && p.ExtractionConfidence < 70);
        LowConfidenceCount = Products.Count(p => p.ExtractionConfidence < 40);
    }

    private static string NormalizePartNumber(string pn) =>
        Regex.Replace(pn.ToUpperInvariant(), @"[\s\-_]", "");

    private static string NormalizeModel(string model) =>
        Regex.Replace(model.ToUpperInvariant(), @"[\s\-_]", "");
}

/// <summary>
/// Collection of supplier indexes across all categories.
/// </summary>
public class SupplierIndexCollection
{
    /// <summary>Supplier name.</summary>
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>Shop enum value.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Shop Shop { get; set; }

    /// <summary>When the collection was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Total products across all categories.</summary>
    public int TotalProducts => Indexes.Sum(i => i.Value.TotalProducts);

    /// <summary>Indexes by category code.</summary>
    public Dictionary<string, SupplierReferenceIndex> Indexes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or creates an index for the specified category.
    /// </summary>
    public SupplierReferenceIndex GetOrCreateIndex(string categoryCode)
    {
        if (Indexes.TryGetValue(categoryCode, out var existing))
            return existing;

        var index = new SupplierReferenceIndex
        {
            SupplierName = SupplierName,
            CategoryCode = categoryCode,
            CategoryName = categoryCode
        };
        Indexes[categoryCode] = index;
        return index;
    }

    /// <summary>
    /// Builds all runtime indexes.
    /// </summary>
    public void BuildAllIndexes()
    {
        foreach (var index in Indexes.Values)
        {
            index.BuildIndexes();
            index.UpdateCounts();
        }
    }

    /// <summary>
    /// Gets all matchable products across categories.
    /// </summary>
    public IEnumerable<SupplierProduct> GetAllMatchableProducts() =>
        Indexes.Values.SelectMany(i => i.GetMatchableProducts());

    /// <summary>
    /// Gets all products for a specific category.
    /// </summary>
    public IEnumerable<SupplierProduct> GetProductsByCategory(string categoryCode) =>
        Indexes.TryGetValue(categoryCode, out var index)
            ? index.Products
            : Enumerable.Empty<SupplierProduct>();
}

/// <summary>
/// Provides JSON serialization support for supplier indexes.
/// </summary>
public static class SupplierIndexSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>
    /// Saves a supplier index to a JSON file.
    /// </summary>
    public static async Task SaveIndexAsync(SupplierReferenceIndex index, string filePath)
    {
        index.UpdatedAt = DateTime.UtcNow;
        index.UpdateCounts();

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var json = JsonSerializer.Serialize(index, JsonOptions);
        await File.WriteAllTextAsync(filePath, json);
    }

    /// <summary>
    /// Loads a supplier index from a JSON file.
    /// </summary>
    public static async Task<SupplierReferenceIndex?> LoadIndexAsync(string filePath)
    {
        if (!File.Exists(filePath))
            return null;

        var json = await File.ReadAllTextAsync(filePath);
        var index = JsonSerializer.Deserialize<SupplierReferenceIndex>(json, JsonOptions);
        index?.BuildIndexes();
        return index;
    }

    /// <summary>
    /// Saves an index collection to a directory (one file per category).
    /// </summary>
    public static async Task SaveCollectionAsync(SupplierIndexCollection collection, string directoryPath)
    {
        Directory.CreateDirectory(directoryPath);

        foreach (var (categoryCode, index) in collection.Indexes)
        {
            var fileName = $"{collection.SupplierName.ToLowerInvariant()}_{categoryCode.ToLowerInvariant()}_index.json";
            var filePath = Path.Combine(directoryPath, fileName);
            await SaveIndexAsync(index, filePath);
        }

        // Also save a manifest file
        var manifest = new
        {
            collection.SupplierName,
            Shop = collection.Shop.ToString(),
            collection.CreatedAt,
            collection.TotalProducts,
            Categories = collection.Indexes.Keys.ToList()
        };
        var manifestPath = Path.Combine(directoryPath, $"{collection.SupplierName.ToLowerInvariant()}_manifest.json");
        var manifestJson = JsonSerializer.Serialize(manifest, JsonOptions);
        await File.WriteAllTextAsync(manifestPath, manifestJson);
    }

    /// <summary>
    /// Loads an index collection from a directory.
    /// </summary>
    public static async Task<SupplierIndexCollection> LoadCollectionAsync(string directoryPath, string supplierName)
    {
        var collection = new SupplierIndexCollection
        {
            SupplierName = supplierName
        };

        var pattern = $"{supplierName.ToLowerInvariant()}_*_index.json";
        foreach (var file in Directory.GetFiles(directoryPath, pattern))
        {
            var index = await LoadIndexAsync(file);
            if (index != null)
            {
                collection.Indexes[index.CategoryCode] = index;
            }
        }

        // Try to parse shop from supplier name
        if (Enum.TryParse<Shop>(supplierName, true, out var shop))
        {
            collection.Shop = shop;
        }

        return collection;
    }

    /// <summary>
    /// Loads all supplier collections from a directory.
    /// </summary>
    public static async Task<List<SupplierIndexCollection>> LoadAllCollectionsAsync(string directoryPath)
    {
        var collections = new List<SupplierIndexCollection>();
        var manifestFiles = Directory.GetFiles(directoryPath, "*_manifest.json");

        foreach (var manifestFile in manifestFiles)
        {
            var supplierName = Path.GetFileNameWithoutExtension(manifestFile).Replace("_manifest", "");
            var collection = await LoadCollectionAsync(directoryPath, supplierName);
            if (collection.Indexes.Count > 0)
            {
                collections.Add(collection);
            }
        }

        return collections;
    }
}
