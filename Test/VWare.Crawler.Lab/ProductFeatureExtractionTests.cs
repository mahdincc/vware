using System;
using System.Linq;
using VWare.Crawler.Service.Core.AI;

namespace VWare.Crawler.Lab.Tests;

/// <summary>
/// Tests for product feature extraction and matching.
/// Run these tests using the Lab CLI or convert to xUnit/NUnit later.
/// </summary>
public static class ProductFeatureExtractionTests
{
    /// <summary>
    /// Runs all feature extraction tests.
    /// </summary>
    public static void RunAll()
    {
        Console.WriteLine("Running ProductFeatureExtractionTests...");

        TestBrandExtraction();
        TestStorageExtraction();
        TestRamExtraction();
        TestNetworkExtraction();
        TestVariantExtraction();
        TestColorExtraction();
        TestPersianDigitConversion();
        TestSearchQueryGeneration();

        Console.WriteLine("All ProductFeatureExtractionTests passed!");
    }

    public static void TestBrandExtraction()
    {
        var testCases = new[]
        {
            ("گوشی موبایل سامسونگ مدل Galaxy A54 5G", "Samsung"),
            ("Xiaomi Redmi Note 13 Pro 256GB", "Xiaomi"),
            ("آیفون 15 پرو مکس 256 گیگابایت", "Apple"),
            ("POCO X6 Pro 5G 512GB", "Xiaomi"),
            ("Huawei Nova 12 SE", "Huawei"),
            ("گوشی موبایل شیائومی Redmi 13C", "Xiaomi"),
        };

        foreach (var (title, expectedBrand) in testCases)
        {
            var features = ProductFeatureExtractor.ExtractFromTitle(title);
            if (!string.Equals(features.Brand, expectedBrand, StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception($"Brand extraction failed for '{title}': expected '{expectedBrand}', got '{features.Brand}'");
            }
        }

        Console.WriteLine("  ✓ TestBrandExtraction passed");
    }

    public static void TestStorageExtraction()
    {
        var testCases = new[]
        {
            ("Samsung Galaxy A54 256GB", 256),
            ("Xiaomi Redmi Note 13 Pro 128 GB RAM 8", 128),
            ("iPhone 15 512GB", 512),
            ("گوشی ۱۲۸ گیگابایت", 128), // Persian digits
        };

        foreach (var (title, expectedStorage) in testCases)
        {
            var features = ProductFeatureExtractor.ExtractFromTitle(title);
            if (features.StorageGb != expectedStorage)
            {
                throw new Exception($"Storage extraction failed for '{title}': expected {expectedStorage}, got {features.StorageGb}");
            }
        }

        Console.WriteLine("  ✓ TestStorageExtraction passed");
    }

    public static void TestRamExtraction()
    {
        var testCases = new[]
        {
            ("Samsung Galaxy A54 256GB 8GB RAM", 8),
            ("Xiaomi 8/256 GB", 8),
            ("iPhone 15 Pro RAM: 8GB", 8),
        };

        foreach (var (title, expectedRam) in testCases)
        {
            var features = ProductFeatureExtractor.ExtractFromTitle(title);
            if (features.RamGb != expectedRam)
            {
                throw new Exception($"RAM extraction failed for '{title}': expected {expectedRam}, got {features.RamGb}");
            }
        }

        Console.WriteLine("  ✓ TestRamExtraction passed");
    }

    public static void TestNetworkExtraction()
    {
        var testCases = new[]
        {
            ("Samsung Galaxy A54 5G", NetworkType.FiveG),
            ("Xiaomi Redmi 13C 4G LTE", NetworkType.FourG),
            ("iPhone 15 Pro 5G Dual SIM", NetworkType.FiveG),
        };

        foreach (var (title, expectedNetwork) in testCases)
        {
            var features = ProductFeatureExtractor.ExtractFromTitle(title);
            if (features.Network != expectedNetwork)
            {
                throw new Exception($"Network extraction failed for '{title}': expected {expectedNetwork}, got {features.Network}");
            }
        }

        Console.WriteLine("  ✓ TestNetworkExtraction passed");
    }

    public static void TestVariantExtraction()
    {
        var testCases = new (string title, string[] expectedVariants)[]
        {
            ("Xiaomi Redmi Note 13 Pro", new[] { "Pro" }),
            ("Samsung Galaxy S24 Ultra", new[] { "Ultra" }),
            ("iPhone 15 Pro Max", new[] { "Pro", "Max" }),
            ("Xiaomi 14 Lite", new[] { "Lite" }),
            ("Samsung Galaxy A54 5G", Array.Empty<string>()),
        };

        foreach (var (title, expectedVariants) in testCases)
        {
            var features = ProductFeatureExtractor.ExtractFromTitle(title);
            var actualVariants = features.Variants.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var expectedSet = expectedVariants.ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (!actualVariants.SetEquals(expectedSet))
            {
                throw new Exception($"Variant extraction failed for '{title}': expected [{string.Join(", ", expectedVariants)}], got [{string.Join(", ", features.Variants)}]");
            }
        }

        Console.WriteLine("  ✓ TestVariantExtraction passed");
    }

    public static void TestColorExtraction()
    {
        var testCases = new (string title, string[] expectedColors)[]
        {
            ("Samsung Galaxy A54 Black", new[] { "Black" }),
            ("iPhone 15 Pro مشکی", new[] { "Black" }),
            ("Xiaomi Redmi Note 13 Purple بنفش", new[] { "Purple" }),
            ("Samsung Galaxy S24 Titanium Gray", new[] { "Gray" }),
        };

        foreach (var (title, expectedColors) in testCases)
        {
            var features = ProductFeatureExtractor.ExtractFromTitle(title);

            foreach (var expected in expectedColors)
            {
                if (!features.Colors.Contains(expected, StringComparer.OrdinalIgnoreCase))
                {
                    throw new Exception($"Color extraction failed for '{title}': expected to find '{expected}' in [{string.Join(", ", features.Colors)}]");
                }
            }
        }

        Console.WriteLine("  ✓ TestColorExtraction passed");
    }

    public static void TestPersianDigitConversion()
    {
        var testCases = new[]
        {
            ("۱۲۳۴۵", "12345"),
            ("٠١٢٣٤٥٦٧٨٩", "0123456789"),
            ("گوشی ۱۲۸ گیگ", "گوشی 128 گیگ"),
        };

        foreach (var (input, expected) in testCases)
        {
            var result = ProductFeatureExtractor.NormalizeText(input);
            if (result != expected)
            {
                throw new Exception($"Persian digit conversion failed: '{input}' -> expected '{expected}', got '{result}'");
            }
        }

        Console.WriteLine("  ✓ TestPersianDigitConversion passed");
    }

    public static void TestSearchQueryGeneration()
    {
        var features = new ProductFeatures
        {
            Title = "Samsung Galaxy A54 5G 256GB 8GB RAM",
            Brand = "Samsung",
            Model = "Galaxy A54",
            StorageGb = 256,
            RamGb = 8,
            Network = NetworkType.FiveG,
            Variants = new HashSet<string>()
        };

        var query = features.ToSearchQuery();
        if (!query.Contains("Samsung") || !query.Contains("Galaxy A54") || !query.Contains("256GB"))
        {
            throw new Exception($"Search query generation failed: '{query}' doesn't contain expected parts");
        }

        var signature = features.ToSignature();
        if (!signature.Contains("Samsung") || !signature.Contains("Galaxy A54"))
        {
            throw new Exception($"Signature generation failed: '{signature}'");
        }

        Console.WriteLine("  ✓ TestSearchQueryGeneration passed");
    }
}

/// <summary>
/// Tests for product matching logic.
/// </summary>
public static class ProductMatchingTests
{
    public static void RunAll()
    {
        Console.WriteLine("Running ProductMatchingTests...");

        TestExactMatch();
        TestBrandMismatchRejection();
        TestVariantMismatchRejection();
        TestStorageMismatchRejection();

        Console.WriteLine("All ProductMatchingTests passed!");
    }

    public static void TestExactMatch()
    {
        var source = new ProductFeatures
        {
            Brand = "Samsung",
            Model = "Galaxy A54",
            StorageGb = 256,
            RamGb = 8,
            Network = NetworkType.FiveG,
            Variants = new HashSet<string>()
        };

        var candidate = new ProductFeatures
        {
            Brand = "Samsung",
            Model = "Galaxy A54",
            StorageGb = 256,
            RamGb = 8,
            Network = NetworkType.FiveG,
            Variants = new HashSet<string>()
        };

        // Note: Full matching requires ClaudeClient, this tests the model structure
        var result = FeatureMatchResult.Match(10.0, new FeatureScores
        {
            Brand = 2.0,
            Model = 3.0,
            Storage = 1.0,
            Ram = 1.0,
            Network = 0.5
        });

        if (!result.PassesHardChecks || result.Score < 9.0)
        {
            throw new Exception("Exact match should pass with high score");
        }

        Console.WriteLine("  ✓ TestExactMatch passed");
    }

    public static void TestBrandMismatchRejection()
    {
        var result = FeatureMatchResult.Reject("brand_mismatch");

        if (result.PassesHardChecks || result.Score > 0)
        {
            throw new Exception("Brand mismatch should be rejected");
        }

        if (!result.Reasons.Contains("brand_mismatch"))
        {
            throw new Exception("Rejection reason should be recorded");
        }

        Console.WriteLine("  ✓ TestBrandMismatchRejection passed");
    }

    public static void TestVariantMismatchRejection()
    {
        var result = FeatureMatchResult.Reject("variant_mismatch");

        if (result.PassesHardChecks)
        {
            throw new Exception("Variant mismatch should be rejected");
        }

        Console.WriteLine("  ✓ TestVariantMismatchRejection passed");
    }

    public static void TestStorageMismatchRejection()
    {
        var result = FeatureMatchResult.Reject("storage_mismatch");

        if (result.PassesHardChecks)
        {
            throw new Exception("Storage mismatch should be rejected");
        }

        Console.WriteLine("  ✓ TestStorageMismatchRejection passed");
    }
}
