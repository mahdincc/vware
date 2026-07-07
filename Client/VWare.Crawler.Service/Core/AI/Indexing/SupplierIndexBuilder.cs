using System.Net.Http;
using Domains.Enums;
using Domains.ViewModels;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Shops;

namespace VWare.Crawler.Service.Core.AI.Indexing;

/// <summary>
/// Builds supplier product indexes from URLs, fixtures, or crawler results.
/// </summary>
public class SupplierIndexBuilder
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ShopParserRegistry? _parserRegistry;
    private readonly ILogger<SupplierIndexBuilder> _logger;
    private readonly SupplierProductIndexer _indexer;

    private const int DelayBetweenRequestsMs = 500;
    private const int MaxRetries = 3;

    public SupplierIndexBuilder(
        IHttpClientFactory httpClientFactory,
        ILogger<SupplierIndexBuilder> logger,
        ShopParserRegistry? parserRegistry = null)
    {
        _httpClientFactory = httpClientFactory;
        _parserRegistry = parserRegistry;
        _logger = logger;
        _indexer = new SupplierProductIndexer();
    }

    /// <summary>
    /// Builds an index from a file containing product URLs (one per line).
    /// </summary>
    public async Task<SupplierIndexCollection> BuildFromUrlFileAsync(
        Shop supplier,
        string urlsFilePath,
        int? maxProducts = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(urlsFilePath))
        {
            throw new FileNotFoundException($"URLs file not found: {urlsFilePath}");
        }

        var urls = (await File.ReadAllLinesAsync(urlsFilePath, cancellationToken))
            .Select(line => line.Trim())
            .Where(line => !string.IsNullOrEmpty(line) && !line.StartsWith("#"))
            .Where(line => Uri.TryCreate(line, UriKind.Absolute, out _))
            .ToList();

        _logger.LogInformation("Loaded {Count} URLs from {File}", urls.Count, urlsFilePath);

        return await BuildFromUrlsAsync(supplier, urls, maxProducts, cancellationToken);
    }

    /// <summary>
    /// Builds an index from a list of product URLs by fetching and parsing each.
    /// </summary>
    public async Task<SupplierIndexCollection> BuildFromUrlsAsync(
        Shop supplier,
        IEnumerable<string> urls,
        int? maxProducts = null,
        CancellationToken cancellationToken = default)
    {
        var parser = _parserRegistry?.Resolve(supplier);
        if (parser == null)
        {
            throw new InvalidOperationException($"No parser registered for shop: {supplier}");
        }

        var collection = new SupplierIndexCollection
        {
            SupplierName = supplier.ToString(),
            Shop = supplier
        };

        var httpClient = _httpClientFactory.CreateClient("SupplierCrawler");
        var urlList = urls.ToList();
        var processed = 0;
        var successful = 0;
        var failed = 0;

        if (maxProducts.HasValue)
        {
            urlList = urlList.Take(maxProducts.Value).ToList();
        }

        _logger.LogInformation("Building index for {Supplier} from {Count} URLs", supplier, urlList.Count);

        foreach (var url in urlList)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            processed++;

            try
            {
                var html = await FetchHtmlAsync(httpClient, url, cancellationToken);
                if (string.IsNullOrEmpty(html))
                {
                    failed++;
                    continue;
                }

                // Create a CrawlFetchResult to use with ParseAsync
                var fetchResult = new CrawlFetchResult
                {
                    RawContent = html,
                    Target = new CrawlTarget { Url = url, Shop = supplier },
                    CapturedAtUtc = DateTime.UtcNow
                };

                var parseResult = await parser.ParseAsync(fetchResult, cancellationToken);
                if (!parseResult.IsSuccess || parseResult.Products.Count == 0)
                {
                    _logger.LogWarning("Failed to parse product from {Url}", url);
                    failed++;
                    continue;
                }

                // Get the first product from parse result
                var viewModel = parseResult.Products.First();

                // Ensure URL is set
                if (string.IsNullOrEmpty(viewModel.Link))
                {
                    viewModel.Link = url;
                }

                var product = _indexer.ExtractFromProductShopViewModel(supplier, viewModel);
                if (string.IsNullOrEmpty(product.CategoryCode) || product.CategoryCode == "Unknown")
                {
                    _logger.LogDebug("Unknown category for {Url}: {Title}", url, viewModel.Name);
                    failed++;
                    continue;
                }

                var index = collection.GetOrCreateIndex(product.CategoryCode);
                index.Products.Add(product);
                successful++;

                if (processed % 50 == 0)
                {
                    _logger.LogInformation("Progress: {Processed}/{Total} URLs ({Successful} indexed)",
                        processed, urlList.Count, successful);
                }

                // Rate limiting
                await Task.Delay(DelayBetweenRequestsMs, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error processing {Url}", url);
                failed++;
            }
        }

        collection.BuildAllIndexes();

        _logger.LogInformation("Index build complete for {Supplier}:", supplier);
        _logger.LogInformation("  Total processed: {Processed}", processed);
        _logger.LogInformation("  Successful: {Successful}", successful);
        _logger.LogInformation("  Failed: {Failed}", failed);
        foreach (var (category, index) in collection.Indexes)
        {
            _logger.LogInformation("  {Category}: {Count} products", category, index.Products.Count);
        }

        return collection;
    }

    /// <summary>
    /// Builds an index from existing fixture files.
    /// </summary>
    public async Task<SupplierIndexCollection> BuildFromFixturesAsync(
        Shop supplier,
        string fixturesDirectory,
        int? maxProducts = null,
        CancellationToken cancellationToken = default)
    {
        var parser = _parserRegistry?.Resolve(supplier);
        if (parser == null)
        {
            throw new InvalidOperationException($"No parser registered for shop: {supplier}");
        }

        var collection = new SupplierIndexCollection
        {
            SupplierName = supplier.ToString(),
            Shop = supplier
        };

        // Find fixture files (HTML or TXT)
        var fixtureFiles = new List<string>();
        var supplierName = supplier.ToString();
        var supplierDir = Path.Combine(fixturesDirectory, supplierName);

        // Try case-insensitive directory match
        if (!Directory.Exists(supplierDir) && Directory.Exists(fixturesDirectory))
        {
            var subdirs = Directory.GetDirectories(fixturesDirectory);
            var matchedDir = subdirs.FirstOrDefault(d =>
                Path.GetFileName(d).Equals(supplierName, StringComparison.OrdinalIgnoreCase));
            if (matchedDir != null)
            {
                supplierDir = matchedDir;
            }
        }

        if (Directory.Exists(supplierDir))
        {
            fixtureFiles.AddRange(Directory.GetFiles(supplierDir, "*.html", SearchOption.AllDirectories));
            fixtureFiles.AddRange(Directory.GetFiles(supplierDir, "*.htm", SearchOption.AllDirectories));
            fixtureFiles.AddRange(Directory.GetFiles(supplierDir, "*.txt", SearchOption.AllDirectories));
        }
        else if (Directory.Exists(fixturesDirectory))
        {
            // Check for files directly in fixtures directory matching supplier pattern
            fixtureFiles.AddRange(Directory.GetFiles(fixturesDirectory, $"*{supplier}*.html", SearchOption.AllDirectories));
            fixtureFiles.AddRange(Directory.GetFiles(fixturesDirectory, $"*{supplier}*.txt", SearchOption.AllDirectories));
        }

        if (fixtureFiles.Count == 0)
        {
            _logger.LogWarning("No fixture files found for {Supplier} in {Directory}", supplier, fixturesDirectory);
            return collection;
        }

        _logger.LogInformation("Found {Count} fixture files for {Supplier}", fixtureFiles.Count, supplier);

        if (maxProducts.HasValue)
        {
            fixtureFiles = fixtureFiles.Take(maxProducts.Value).ToList();
        }

        var processed = 0;
        var successful = 0;

        foreach (var file in fixtureFiles)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            processed++;

            try
            {
                var html = await File.ReadAllTextAsync(file, cancellationToken);

                // Create a CrawlFetchResult for ParseAsync
                var fetchResult = new CrawlFetchResult
                {
                    RawContent = html,
                    Target = new CrawlTarget { Url = file, Shop = supplier },
                    CapturedAtUtc = DateTime.UtcNow
                };

                var parseResult = await parser.ParseAsync(fetchResult, cancellationToken);
                if (!parseResult.IsSuccess || parseResult.Products.Count == 0)
                {
                    _logger.LogDebug("Failed to parse fixture: {File}", file);
                    continue;
                }

                var viewModel = parseResult.Products.First();

                // Extract URL from filename if not in content
                if (string.IsNullOrEmpty(viewModel.Link))
                {
                    viewModel.Link = ExtractUrlFromFilename(file, supplier);
                }

                var product = _indexer.ExtractFromProductShopViewModel(supplier, viewModel);
                if (string.IsNullOrEmpty(product.CategoryCode) || product.CategoryCode == "Unknown")
                    continue;

                var index = collection.GetOrCreateIndex(product.CategoryCode);
                index.Products.Add(product);
                successful++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error processing fixture: {File}", file);
            }
        }

        collection.BuildAllIndexes();

        _logger.LogInformation("Fixture indexing complete for {Supplier}: {Successful}/{Processed} files",
            supplier, successful, processed);

        return collection;
    }

    /// <summary>
    /// Builds an index from already parsed ProductShopViewModels.
    /// </summary>
    public SupplierIndexCollection BuildFromViewModels(
        Shop supplier,
        IEnumerable<ProductShopViewModel> viewModels)
    {
        return _indexer.IndexCrawlResults(supplier, viewModels);
    }

    /// <summary>
    /// Saves a collection to a directory.
    /// </summary>
    public async Task SaveCollectionAsync(SupplierIndexCollection collection, string directoryPath)
    {
        await SupplierIndexSerializer.SaveCollectionAsync(collection, directoryPath);
        _logger.LogInformation("Saved index collection to {Directory}", directoryPath);
    }

    /// <summary>
    /// Loads a collection from a directory.
    /// </summary>
    public async Task<SupplierIndexCollection?> LoadCollectionAsync(string directoryPath, string supplierName)
    {
        var collection = await SupplierIndexSerializer.LoadCollectionAsync(directoryPath, supplierName);
        if (collection.TotalProducts > 0)
        {
            _logger.LogInformation("Loaded index for {Supplier}: {Count} products",
                supplierName, collection.TotalProducts);
        }
        return collection;
    }

    #region Helper Methods

    private async Task<string?> FetchHtmlAsync(HttpClient httpClient, string url, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxRetries; attempt++)
        {
            try
            {
                var response = await httpClient.GetAsync(url, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    if ((int)response.StatusCode == 429) // Too Many Requests
                    {
                        await Task.Delay(5000 * attempt, cancellationToken);
                        continue;
                    }
                    _logger.LogDebug("HTTP {Status} for {Url}", response.StatusCode, url);
                    return null;
                }

                return await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (Exception ex) when (attempt < MaxRetries)
            {
                _logger.LogDebug(ex, "Attempt {Attempt} failed for {Url}", attempt, url);
                await Task.Delay(1000 * attempt, cancellationToken);
            }
        }

        return null;
    }

    private static string? ExtractUrlFromFilename(string filePath, Shop supplier)
    {
        var fileName = Path.GetFileNameWithoutExtension(filePath);

        // Try to extract product ID or slug from filename
        // Common patterns: product_12345.html, 12345.txt, samsung-galaxy-s24.html
        return supplier switch
        {
            Shop.Mobile140 => $"https://mobile140.com/product/{fileName}",
            Shop.Farnaa => $"https://farnaa.com/product/{fileName}",
            Shop.GooshiOnline => $"https://gooshionline.com/product/{fileName}",
            Shop.TechnoLife => $"https://technolife.ir/product/{fileName}",
            Shop.Lipak => $"https://lipak.ir/product/{fileName}",
            _ => null
        };
    }

    #endregion
}

/// <summary>
/// Factory methods for creating SupplierIndexBuilder.
/// </summary>
public static class SupplierIndexBuilderFactory
{
    /// <summary>
    /// Creates a builder with full service dependencies.
    /// </summary>
    public static SupplierIndexBuilder Create(
        IHttpClientFactory httpClientFactory,
        ILoggerFactory loggerFactory,
        ShopParserRegistry parserRegistry)
    {
        return new SupplierIndexBuilder(
            httpClientFactory,
            loggerFactory.CreateLogger<SupplierIndexBuilder>(),
            parserRegistry);
    }

    /// <summary>
    /// Creates a builder without parser registry (for loading only).
    /// </summary>
    public static SupplierIndexBuilder CreateForLoadingOnly(
        IHttpClientFactory httpClientFactory,
        ILoggerFactory loggerFactory)
    {
        return new SupplierIndexBuilder(
            httpClientFactory,
            loggerFactory.CreateLogger<SupplierIndexBuilder>(),
            null);
    }
}
