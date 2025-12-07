using Crawler.Interfaces;
using Crawler.Models.Zitro;
using Crawler.Providers;
using Crawler.Services.Zitro;
using Domains.Enums;
using Domains.Models.Crawler;
using Serilog;

return await MainAsync(args);

static async Task<int> MainAsync(string[] args)
{
    ConfigureLogging();

    try
    {
        var (shopName, urls, categoryUrl, maxPages, showHelp, writeSheet, sheetId, sheetName, credentialsPath) = ParseArgs(args);

        if (showHelp)
        {
            PrintUsage();
            return 0;
        }

        if (string.Equals(shopName, "ZitroCategory", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(categoryUrl))
            {
                Console.WriteLine("Missing --category-url argument.");
                PrintUsage();
                return 1;
            }

            if (writeSheet)
            {
                if (string.IsNullOrWhiteSpace(sheetId) || string.IsNullOrWhiteSpace(credentialsPath))
                {
                    Console.WriteLine("Sheet writing requested but --sheet-id or --credentials is missing.");
                    return 1;
                }
            }

            var categoryProvider = CreateProvider("Zitro") as ZitroProvider;
            if (categoryProvider is null)
            {
                Console.WriteLine("Failed to initialize Zitro provider.");
                return 1;
            }

            ZitroSheetService? sheetService = null;
            if (writeSheet)
            {
                var sheetOptions = new ZitroSheetOptions
                {
                    SpreadsheetId = sheetId!,
                    SheetName = string.IsNullOrWhiteSpace(sheetName) ? "Zitro.Products" : sheetName!,
                    CredentialsPath = credentialsPath!
                };
                sheetService = new ZitroSheetService(sheetOptions);
            }

            var ingestionService = new ZitroCategoryIngestionService(categoryProvider);
            var ingestionOptions = new ZitroCategoryIngestionOptions
            {
                CategoryUrl = categoryUrl!.Trim(),
                MaxPages = maxPages.GetValueOrDefault(20),
                WriteToSheet = writeSheet,
                SheetService = sheetService
            };

            try
            {
                await ingestionService.IngestAsync(ingestionOptions);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"  Error while ingesting category: {ex.Message}");
                return 1;
            }

            return 0;
        }

        if (urls.Count == 0)
        {
            PrintUsage();
            return 1;
        }

        if (string.IsNullOrWhiteSpace(shopName))
        {
            Console.WriteLine("Missing --shop argument.");
            PrintUsage();
            return 1;
        }

        var provider = CreateProvider(shopName);
        if (provider is null)
        {
            Console.WriteLine($"Unsupported shop '{shopName}'.");
            return 1;
        }

        foreach (var url in urls)
        {
            if (writeSheet)
            {
                if (string.IsNullOrWhiteSpace(sheetId) || string.IsNullOrWhiteSpace(credentialsPath))
                {
                    Console.WriteLine("Sheet writing requested but --sheet-id or --credentials is missing.");
                    return 1;
                }

                if (provider is not ZitroProvider zitroProvider)
                {
                    Console.WriteLine("Sheet writing is only implemented for Zitro.");
                    return 1;
                }

                var options = new ZitroSheetOptions
                {
                    SpreadsheetId = sheetId!,
                    SheetName = string.IsNullOrWhiteSpace(sheetName) ? "Zitro.Products" : sheetName!,
                    CredentialsPath = credentialsPath!
                };

                var sheetService = new ZitroSheetService(options);
                var syncService = new ZitroProductSyncService(zitroProvider, sheetService);
                await ProcessUrlAndSyncAsync(syncService, url);
            }
            else
            {
                await ProcessUrlAsync(provider, url);
            }
        }

        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Unexpected error: {ex.Message}");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static (string? Shop, List<string> Urls, string? CategoryUrl, int? MaxPages, bool ShowHelp, bool WriteSheet, string? SheetId, string? SheetName, string? CredentialsPath) ParseArgs(string[] args)
{
    string? shop = null;
    List<string> urls = new();
    string? categoryUrl = null;
    int? maxPages = null;
    bool showHelp = false;
    bool writeSheet = false;
    string? sheetId = null;
    string? sheetName = null;
    string? credentials = null;

    for (int i = 0; i < args.Length; i++)
    {
        var arg = args[i];
        switch (arg)
        {
            case "--shop":
                if (i + 1 < args.Length)
                {
                    shop = args[++i];
                }
                else
                {
                    Console.WriteLine("Missing value for --shop.");
                }
                break;
            case "--url":
                if (i + 1 < args.Length)
                {
                    urls.Add(args[++i]);
                }
                else
                {
                    Console.WriteLine("Missing value for --url.");
                }
                break;
            case "--category-url":
                if (i + 1 < args.Length)
                {
                    categoryUrl = args[++i];
                }
                else
                {
                    Console.WriteLine("Missing value for --category-url.");
                }
                break;
            case "--max-pages":
                if (i + 1 < args.Length)
                {
                    if (int.TryParse(args[++i], out var pages))
                    {
                        maxPages = pages;
                    }
                    else
                    {
                        Console.WriteLine("Invalid value for --max-pages.");
                    }
                }
                else
                {
                    Console.WriteLine("Missing value for --max-pages.");
                }
                break;
            case "--write-sheet":
                writeSheet = true;
                break;
            case "--sheet-id":
                if (i + 1 < args.Length)
                {
                    sheetId = args[++i];
                }
                else
                {
                    Console.WriteLine("Missing value for --sheet-id.");
                }
                break;
            case "--sheet-name":
                if (i + 1 < args.Length)
                {
                    sheetName = args[++i];
                }
                else
                {
                    Console.WriteLine("Missing value for --sheet-name.");
                }
                break;
            case "--credentials":
                if (i + 1 < args.Length)
                {
                    credentials = args[++i];
                }
                else
                {
                    Console.WriteLine("Missing value for --credentials.");
                }
                break;
            case "-h":
            case "--help":
                showHelp = true;
                break;
            default:
                Console.WriteLine($"Ignoring unknown argument '{arg}'.");
                break;
        }
    }

    return (shop, urls, categoryUrl, maxPages, showHelp, writeSheet, sheetId, sheetName, credentials);
}

static IShopFactory? CreateProvider(string shopName)
{
    if (!Enum.TryParse<Shop>(shopName, true, out var shop))
    {
        return null;
    }

    return shop switch
    {
        Shop.Zitro => new ZitroProvider(true, new CrawlerOptions
        {
            Method = CrawlerMethod.HtmlAgilityPack,
            Delay = 0m,
            RepeatCount = 1,
            ShowChrome = false,
            BatchSizeForRunTasks = 1
        }),
        _ => null
    };
}

static async Task ProcessUrlAsync(IShopFactory provider, string url)
{
    if (string.IsNullOrWhiteSpace(url))
    {
        Console.WriteLine("URL is empty; skipping.");
        return;
    }

    Console.WriteLine($"URL: {url}");

    try
    {
        var products = await provider.GetDataAsync(url);
        if (products == null || products.Count == 0)
        {
            Console.WriteLine("No variants parsed for this URL.");
            Console.WriteLine();
            return;
        }

        Console.WriteLine($"Parsed {products.Count} variants:");
        foreach (var product in products)
        {
            var warranty = product.Guarantee ?? product.Warranty ?? string.Empty;
            var status = product.Status ?? string.Empty;
            var partNumber = product.PartNumber ?? string.Empty;

            Console.WriteLine($"  Color={product.Color} | Warranty={warranty} | Price={product.Price} | Status={status} | PartNumber={partNumber}");
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"  Error while crawling: {ex.Message}");
    }

    Console.WriteLine();
}

static async Task ProcessUrlAndSyncAsync(ZitroProductSyncService syncService, string url)
{
    if (string.IsNullOrWhiteSpace(url))
    {
        Console.WriteLine("URL is empty; skipping.");
        return;
    }

    Console.WriteLine($"URL: {url}");

    try
    {
        var result = await syncService.CrawlAndSyncAsync(url);
        if (!result.Success)
        {
            Console.WriteLine($"  Error while crawling/sync: {result.ErrorMessage}");
            return;
        }

        if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            Console.WriteLine($"  Warning: {result.ErrorMessage}");
        }

        var products = result.Variants;
        if (products == null || products.Count == 0)
        {
            Console.WriteLine("No variants parsed for this URL.");
            return;
        }

        Console.WriteLine($"Parsed {products.Count} variants (synced to sheet):");
        foreach (var product in products)
        {
            var warranty = product.Guarantee ?? product.Warranty ?? string.Empty;
            var status = product.Status ?? string.Empty;
            var partNumber = product.PartNumber ?? string.Empty;

            Console.WriteLine($"  Color={product.Color} | Warranty={warranty} | Price={product.Price} | Status={status} | PartNumber={partNumber}");
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"  Error while crawling/sync: {ex.Message}");
    }

    Console.WriteLine();
}

static void PrintUsage()
{
    Console.WriteLine("Crawler Lab usage:");
    Console.WriteLine("  --shop <ShopName>    (required, case-insensitive)");
    Console.WriteLine("  --url <Url>          (required, can be provided multiple times)");
    Console.WriteLine("Optional (Zitro sheet sync):");
    Console.WriteLine("  --write-sheet --sheet-id <SpreadSheetId> --credentials <Path> [--sheet-name Zitro.Products]");
    Console.WriteLine("Optional (Zitro category ingestion):");
    Console.WriteLine("  --shop ZitroCategory --category-url <Url> [--max-pages <Pages>] [--write-sheet --sheet-id <SpreadSheetId> --credentials <Path> [--sheet-name Zitro.Products]] (max-pages defaults to 20)");
    Console.WriteLine("Example:");
    Console.WriteLine("  dotnet run -- --shop Zitro --url https://zitro.ir/products/6162");
    Console.WriteLine("  dotnet run -- --shop Zitro --url https://zitro.ir/products/6162 --write-sheet --sheet-id <id> --credentials <path-to-json>");
}

static void ConfigureLogging()
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console()
        .CreateLogger();
}
