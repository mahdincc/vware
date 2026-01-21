using System.Text.Json;
using VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

namespace VWare.Crawler.Service.Core.AI.Indexing;

/// <summary>
/// Test runner for SnappShop to Digikala matching using CSV data.
/// </summary>
public static class MatchingTestRunner
{
    /// <summary>
    /// Runs matching test using Robot CSV data.
    /// </summary>
    public static async Task<int> RunFromCsvAsync(
        string csvPath,
        string digikalaReferencePath,
        int? maxProducts = null,
        string? outputPath = null,
        string? categoryFilter = null)
    {
        Console.WriteLine("=== SnappShop to Digikala Matching Test ===");
        Console.WriteLine();

        // Load Digikala references
        Console.WriteLine($"Loading Digikala references from: {digikalaReferencePath}");
        var digikalaIndexes = new List<DigikalaReferenceIndex>();

        foreach (var file in Directory.GetFiles(digikalaReferencePath, "digikala_*_reference.json"))
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                var index = JsonSerializer.Deserialize<DigikalaReferenceIndex>(json);
                if (index != null)
                {
                    index.BuildIndexes();
                    digikalaIndexes.Add(index);
                    Console.WriteLine($"  Loaded {Path.GetFileName(file)}: {index.TotalProducts} products");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  Error loading {file}: {ex.Message}");
            }
        }

        var totalDigikala = digikalaIndexes.Sum(i => i.TotalProducts);
        Console.WriteLine($"  Total Digikala products: {totalDigikala}");
        Console.WriteLine();

        // Create matcher
        var matcher = FeaturePackMatcherBuilder.FromIndexes(digikalaIndexes);

        // Load CSV and extract SnappShop products
        Console.WriteLine($"Loading SnappShop products from CSV: {csvPath}");
        if (!string.IsNullOrEmpty(categoryFilter))
            Console.WriteLine($"  Filtering by category: {categoryFilter}");
        var snappShopProducts = LoadSnappShopProductsFromCsv(csvPath, maxProducts, categoryFilter);
        Console.WriteLine($"  Loaded {snappShopProducts.Count} products");
        Console.WriteLine();

        // Index SnappShop products
        Console.WriteLine("Indexing SnappShop products...");
        var snappShopIndexer = new SnappShopIndexer();
        var snappShopIndexes = new Dictionary<string, SnappShopReferenceIndex>();

        foreach (var product in snappShopProducts)
        {
            if (string.IsNullOrEmpty(product.CategoryCode) || product.CategoryCode == "Unknown")
                continue;

            if (!snappShopIndexes.TryGetValue(product.CategoryCode, out var index))
            {
                index = new SnappShopReferenceIndex
                {
                    CategoryCode = product.CategoryCode,
                    CategoryName = product.CategoryCode
                };
                snappShopIndexes[product.CategoryCode] = index;
            }

            index.Products.Add(product);
        }

        foreach (var index in snappShopIndexes.Values)
        {
            index.TotalProducts = index.Products.Count;
            index.HighConfidenceCount = index.Products.Count(p => p.CategoryConfidence == CategoryConfidence.High);
            index.MediumConfidenceCount = index.Products.Count(p => p.CategoryConfidence == CategoryConfidence.Medium);
            index.LowConfidenceCount = index.Products.Count(p => p.CategoryConfidence == CategoryConfidence.Low);
            index.BuildIndexes();
            Console.WriteLine($"  {index.CategoryCode}: {index.TotalProducts} products (High: {index.HighConfidenceCount}, Medium: {index.MediumConfidenceCount})");
        }
        Console.WriteLine();

        // Run matching
        Console.WriteLine("Running matching...");
        var results = matcher.MatchAllIndexes(snappShopIndexes.Values);

        // Print results
        Console.WriteLine();
        Console.WriteLine("=== MATCHING RESULTS ===");
        Console.WriteLine();

        int totalProducts = 0;
        int totalConfident = 0;
        int totalProbable = 0;
        int totalNoMatch = 0;

        foreach (var batch in results)
        {
            totalProducts += batch.TotalProducts;
            totalConfident += batch.ConfidentMatches;
            totalProbable += batch.ProbableMatches;
            totalNoMatch += batch.NoMatches;

            Console.WriteLine($"Category: {batch.SnappShopCategory}");
            Console.WriteLine($"  Total: {batch.TotalProducts}");
            Console.WriteLine($"  Confident: {batch.ConfidentMatches} ({batch.ConfidentMatchRate:F1}%)");
            Console.WriteLine($"  Probable: {batch.ProbableMatches} ({batch.ProbableMatchRate:F1}%)");
            Console.WriteLine($"  No Match: {batch.NoMatches} ({batch.NoMatchRate:F1}%)");
            Console.WriteLine();

            // Show sample matches
            var samples = batch.Results
                .Where(r => r.IsConfidentMatch || r.IsProbableMatch)
                .Take(5)
                .ToList();

            if (samples.Any())
            {
                Console.WriteLine("  Sample matches:");
                foreach (var match in samples)
                {
                    var icon = match.IsConfidentMatch ? "[CONFIDENT]" : "[PROBABLE]";
                    Console.WriteLine($"    {icon} Score: {match.Score}");
                    Console.WriteLine($"      SnappShop: {match.SnappShopProduct.TitleFa}");
                    Console.WriteLine($"      Digikala:  {match.DigikalaProduct?.TitleFa ?? "N/A"}");
                    Console.WriteLine($"      URL: {match.DigikalaUrl ?? "N/A"}");
                    Console.WriteLine();
                }
            }
        }

        // Summary
        Console.WriteLine("=== SUMMARY ===");
        Console.WriteLine($"Total Products: {totalProducts}");
        Console.WriteLine($"Confident Matches: {totalConfident} ({(totalProducts > 0 ? totalConfident * 100.0 / totalProducts : 0):F1}%)");
        Console.WriteLine($"Probable Matches: {totalProbable} ({(totalProducts > 0 ? totalProbable * 100.0 / totalProducts : 0):F1}%)");
        Console.WriteLine($"No Match: {totalNoMatch} ({(totalProducts > 0 ? totalNoMatch * 100.0 / totalProducts : 0):F1}%)");

        // Export results if output path specified
        if (!string.IsNullOrEmpty(outputPath))
        {
            Directory.CreateDirectory(outputPath);
            await ExportResultsAsync(results, outputPath);
            Console.WriteLine();
            Console.WriteLine($"Results exported to: {outputPath}");
        }

        return 0;
    }

    private static List<SnappShopReferenceProduct> LoadSnappShopProductsFromCsv(string csvPath, int? maxProducts, string? categoryFilter = null)
    {
        var products = new List<SnappShopReferenceProduct>();
        var indexer = new SnappShopIndexer();
        var lines = File.ReadAllLines(csvPath);

        // Skip header
        var dataLines = lines.Skip(1);

        foreach (var line in dataLines)
        {
            try
            {
                var columns = ParseCsvLine(line);
                if (columns.Count < 12)
                    continue;

                // Column indices (0-based):
                // 2 = Category, 3 = Brand, 5 = SnappShop ID, 7 = SnappShop Name
                // 9 = SnappShop Link, 10 = Color, 11 = Guarantee

                var snappShopName = columns.Count > 7 ? columns[7]?.Trim() : null;
                if (string.IsNullOrWhiteSpace(snappShopName))
                    continue;

                var product = new SnappShopReferenceProduct
                {
                    ProductId = columns.Count > 5 ? columns[5]?.Trim() ?? "" : "",
                    TitleFa = snappShopName,
                    SnappShopCategory = columns.Count > 2 ? columns[2]?.Trim() : null,
                    Brand = columns.Count > 3 ? columns[3]?.Trim() : null,
                    Url = columns.Count > 9 ? columns[9]?.Trim() ?? "" : "",
                    Color = columns.Count > 10 ? columns[10]?.Trim() : null,
                    Guarantee = columns.Count > 11 ? columns[11]?.Trim() : null,
                };

                // Use the indexer's extraction logic
                ExtractFeaturesForProduct(product);

                // Apply category filter if specified
                if (!string.IsNullOrEmpty(categoryFilter) &&
                    !product.CategoryCode.Equals(categoryFilter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                products.Add(product);

                // Check if we've reached maxProducts after filtering
                if (maxProducts.HasValue && products.Count >= maxProducts.Value)
                    break;
            }
            catch
            {
                // Skip invalid lines
            }
        }

        return products;
    }

    private static void ExtractFeaturesForProduct(SnappShopReferenceProduct product)
    {
        var title = product.TitleFa;

        // Detect category from SnappShop category or title
        product.CategoryCode = DetectCategory(title, product.SnappShopCategory);

        // Extract brand
        if (string.IsNullOrEmpty(product.Brand))
            product.Brand = ExtractBrand(title);
        product.BrandCode = NormalizeBrandCode(product.Brand ?? "");

        // Extract model
        product.Model = ExtractModel(title, product.Brand, product.CategoryCode);

        // Extract storage/RAM for mobile/tablet
        if (product.CategoryCode is "Mobile" or "Tablet")
        {
            var (storage, ram) = ExtractStorageAndRam(title);
            product.StorageGb = storage;
            product.RamGb = ram;
        }

        // Extract color
        if (string.IsNullOrEmpty(product.Color))
            product.Color = ExtractColor(title);

        // Calculate confidence
        product.ExtractionConfidence = CalculateConfidence(product);
        product.CategoryConfidence = product.ExtractionConfidence >= 50 ? CategoryConfidence.Medium : CategoryConfidence.Low;
    }

    private static string DetectCategory(string title, string? snappShopCategory)
    {
        // Map SnappShop categories
        if (!string.IsNullOrEmpty(snappShopCategory))
        {
            var cat = snappShopCategory.ToLowerInvariant();
            if (cat.Contains("mobile") || cat.Contains("phone") || cat.Contains("گوشی"))
                return "Mobile";
            if (cat.Contains("laptop") || cat.Contains("لپ"))
                return "Laptop";
            if (cat.Contains("tablet") || cat.Contains("تبلت"))
                return "Tablet";
            if (cat.Contains("watch") || cat.Contains("ساعت"))
                return "Smartwatch";
            if (cat.Contains("handsfree") || cat.Contains("headphone") || cat.Contains("هدفون") || cat.Contains("ایرپاد"))
                return "Headphone";
            if (cat.Contains("powerbank") || cat.Contains("پاور"))
                return "PowerBank";
            if (cat.Contains("console") || cat.Contains("کنسول") || cat.Contains("playstation") || cat.Contains("ps"))
                return "Console";
            if (cat.Contains("hdd") || cat.Contains("ssd") || cat.Contains("هارد"))
                return "ExternalHDD";
            if (cat.Contains("charger") || cat.Contains("شارژر"))
                return "Charger";
            if (cat.Contains("cable") || cat.Contains("کابل"))
                return "Cable";
            if (cat.Contains("speaker") || cat.Contains("اسپیکر"))
                return "Speaker";
            if (cat.Contains("gold") || cat.Contains("سکه") || cat.Contains("طلا"))
                return "GoldCoin";
        }

        // Detect from title
        var keywords = new Dictionary<string, string[]>
        {
            ["Mobile"] = new[] { "گوشی", "موبایل", "iphone", "galaxy", "redmi", "poco" },
            ["Laptop"] = new[] { "لپ تاپ", "لپتاپ", "laptop", "notebook", "macbook" },
            ["Tablet"] = new[] { "تبلت", "tablet", "ipad" },
            ["Smartwatch"] = new[] { "ساعت هوشمند", "smartwatch", "watch", "اپل واچ" },
            ["Headphone"] = new[] { "ایرفون", "هدفون", "ایرپاد", "airpods", "buds", "هندزفری" },
            ["PowerBank"] = new[] { "پاوربانک", "powerbank", "شارژر همراه" },
            ["Console"] = new[] { "کنسول", "playstation", "ps5", "ps4", "xbox" },
            ["ExternalHDD"] = new[] { "هارد اکسترنال", "external" },
            ["Charger"] = new[] { "شارژر دیواری", "آداپتور", "adapter" },
            ["Cable"] = new[] { "کابل شارژ", "کابل تبدیل" },
            ["Speaker"] = new[] { "اسپیکر", "بلندگو", "speaker" },
            ["GoldCoin"] = new[] { "سکه", "طلا" },
        };

        foreach (var (category, kws) in keywords)
        {
            if (kws.Any(kw => title.Contains(kw, StringComparison.OrdinalIgnoreCase)))
                return category;
        }

        return "Unknown";
    }

    private static string? ExtractBrand(string title)
    {
        var brands = new[]
        {
            ("Samsung", new[] { "samsung", "سامسونگ" }),
            ("Apple", new[] { "apple", "اپل" }),
            ("Xiaomi", new[] { "xiaomi", "شیائومی", "redmi", "poco" }),
            ("Huawei", new[] { "huawei", "هواوی" }),
            ("Sony", new[] { "sony", "سونی" }),
            ("Asus", new[] { "asus", "ایسوس" }),
            ("Lenovo", new[] { "lenovo", "لنوو" }),
            ("Anker", new[] { "anker", "انکر" }),
            ("JBL", new[] { "jbl" }),
            ("Remax", new[] { "remax", "ریمکس" }),
            ("Baseus", new[] { "baseus", "بیسوس" }),
            ("Realme", new[] { "realme", "ریلمی" }),
            ("Honor", new[] { "honor", "آنر" }),
            ("OnePlus", new[] { "oneplus", "وان پلاس" }),
            ("Oppo", new[] { "oppo", "اوپو" }),
        };

        foreach (var (brand, patterns) in brands)
        {
            if (patterns.Any(p => title.Contains(p, StringComparison.OrdinalIgnoreCase)))
                return brand;
        }
        return null;
    }

    private static string NormalizeBrandCode(string brand)
    {
        if (string.IsNullOrEmpty(brand)) return "";

        var mappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["سامسونگ"] = "samsung", ["اپل"] = "apple", ["شیائومی"] = "xiaomi",
            ["Samsung"] = "samsung", ["Apple"] = "apple", ["Xiaomi"] = "xiaomi",
            ["ریلمی"] = "realme", ["Realme"] = "realme",
            ["آنر"] = "honor", ["Honor"] = "honor",
            ["اوپو"] = "oppo", ["Oppo"] = "oppo",
            ["وان پلاس"] = "oneplus", ["OnePlus"] = "oneplus",
        };

        return mappings.TryGetValue(brand, out var code) ? code : brand.ToLowerInvariant().Replace(" ", "");
    }

    private static string? ExtractModel(string title, string? brand, string category)
    {
        // Normalize Persian to English for matching
        var normalizedTitle = title
            .Replace("گلکسی", "Galaxy")
            .Replace("آیفون", "iPhone")
            .Replace("ردمی", "Redmi");

        var patterns = new[]
        {
            @"(Galaxy\s*Buds\s*\d*\s*(?:Pro|FE)?)",  // Galaxy Buds, Buds 2, Buds 3, Buds Pro, Buds FE, Buds3 FE
            @"(Galaxy\s*[A-Z]\d+(?:\s*(?:Ultra|Plus|\+|FE|5G))*)",  // Galaxy A/S/Z phones
            @"(iPhone\s*\d+(?:\s*(?:Pro\s*Max|Pro|Plus))?)",
            @"(Redmi\s*Note?\s*\d+(?:\s*(?:Pro|5G))?)",
            @"(AirPods\s*(?:Pro\s*\d*|Max)?)",
            @"(Watch\s*(?:Series\s*\d+|Ultra|SE))",
            @"(PlayStation\s*\d+|PS\d+)",
            @"(Note\s*\d+(?:\s*(?:Pro|4G|5G))?)",  // Realme Note 50, Note 60, etc.
            @"([CN]\d+(?:\s*(?:Pro|4G|5G))?)",  // Realme C61, C75, N55, etc.
            @"(GT\s*\d*\s*(?:Neo|Master|Pro)?)",  // Realme GT series
            @"(Narzo\s*\d+(?:\s*(?:Pro|5G))?)",  // Realme Narzo series
        };

        foreach (var pattern in patterns)
        {
            var match = System.Text.RegularExpressions.Regex.Match(normalizedTitle, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (match.Success)
                return match.Value;
        }
        return null;
    }

    private static (int? storage, int? ram) ExtractStorageAndRam(string title)
    {
        int? storage = null;
        int? ram = null;

        var gbMatches = System.Text.RegularExpressions.Regex.Matches(title, @"(\d+)\s*(?:GB|گیگابایت|گیگ)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var values = gbMatches.Select(m => int.TryParse(m.Groups[1].Value, out var v) ? v : 0).Where(v => v > 0).OrderByDescending(v => v).ToList();

        if (values.Count >= 2)
        {
            if (values[0] is >= 32 and <= 2048) storage = values[0];
            if (values[1] is >= 1 and <= 64) ram = values[1];
        }
        else if (values.Count == 1)
        {
            if (values[0] >= 64) storage = values[0];
        }

        return (storage, ram);
    }

    private static string? ExtractColor(string title)
    {
        var colors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["مشکی"] = "Black", ["سیاه"] = "Black", ["سفید"] = "White", ["آبی"] = "Blue",
            ["سبز"] = "Green", ["قرمز"] = "Red", ["طلایی"] = "Gold", ["نقره‌ای"] = "Silver",
            ["بنفش"] = "Purple", ["صورتی"] = "Pink", ["خاکستری"] = "Gray",
            ["black"] = "Black", ["white"] = "White", ["blue"] = "Blue",
        };

        foreach (var (pattern, color) in colors)
        {
            if (title.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                return color;
        }
        return null;
    }

    private static int CalculateConfidence(SnappShopReferenceProduct product)
    {
        int confidence = 0;
        if (!string.IsNullOrEmpty(product.BrandCode)) confidence += 25;
        if (!string.IsNullOrEmpty(product.Model)) confidence += 25;
        if (product.StorageGb.HasValue) confidence += 15;
        if (!string.IsNullOrEmpty(product.Color)) confidence += 10;
        if (product.CategoryCode != "Unknown") confidence += 25;
        return Math.Min(100, confidence);
    }

    private static List<string?> ParseCsvLine(string line)
    {
        var result = new List<string?>();
        var inQuotes = false;
        var current = "";

        for (int i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (c == ',' && !inQuotes)
            {
                result.Add(string.IsNullOrWhiteSpace(current) ? null : current);
                current = "";
            }
            else
            {
                current += c;
            }
        }
        result.Add(string.IsNullOrWhiteSpace(current) ? null : current);

        return result;
    }

    private static async Task ExportResultsAsync(List<FeaturePackBatchMatchResult> results, string outputPath)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        // Export confident matches
        var confident = results
            .SelectMany(r => r.Results)
            .Where(r => r.IsConfidentMatch)
            .Select(r => new
            {
                SnappShopTitle = r.SnappShopProduct.TitleFa,
                SnappShopUrl = r.SnappShopProduct.Url,
                DigikalaTitle = r.DigikalaProduct?.TitleFa,
                DigikalaUrl = r.DigikalaUrl,
                Score = r.Score,
                Category = r.SnappShopProduct.CategoryCode
            })
            .ToList();

        await File.WriteAllTextAsync(
            Path.Combine(outputPath, "confident_matches.json"),
            JsonSerializer.Serialize(confident, options));

        // Export no matches for analysis
        var noMatch = results
            .SelectMany(r => r.Results)
            .Where(r => !r.IsConfidentMatch && !r.IsProbableMatch)
            .Select(r => new
            {
                SnappShopTitle = r.SnappShopProduct.TitleFa,
                Category = r.SnappShopProduct.CategoryCode,
                Brand = r.SnappShopProduct.Brand,
                Model = r.SnappShopProduct.Model,
                Reason = r.NoMatchReason
            })
            .ToList();

        await File.WriteAllTextAsync(
            Path.Combine(outputPath, "no_matches.json"),
            JsonSerializer.Serialize(noMatch, options));

        Console.WriteLine($"  confident_matches.json: {confident.Count} products");
        Console.WriteLine($"  no_matches.json: {noMatch.Count} products");
    }
}
