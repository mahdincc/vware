using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Solution-wide guardrail tests to enforce time policy across the entire codebase.
///
/// Time Policy:
/// - Store UTC, display Tehran via IAppClock
/// - No DateTime.Now (use DateTimeOffset.UtcNow or IAppClock)
/// - No DateTimeOffset.Now (use DateTimeOffset.UtcNow)
/// - No .ToFa() Persian date conversion (use IAppClock.FormatTehran with Gregorian format)
///
/// See docs/TimePolicy.md for full policy documentation.
/// </summary>
public class SolutionTimePolicyGuardrailTests
{
    // Pattern matches DateTime.Now (but not DateTime.UtcNow)
    private static readonly Regex DateTimeNowPattern = new(
        @"\bDateTime\.Now\b",
        RegexOptions.Compiled);

    // Pattern matches DateTimeOffset.Now (but not DateTimeOffset.UtcNow)
    private static readonly Regex DateTimeOffsetNowPattern = new(
        @"\bDateTimeOffset\.Now\b",
        RegexOptions.Compiled);

    // Pattern matches DateTime.Today (server-timezone dependent)
    private static readonly Regex DateTimeTodayPattern = new(
        @"\bDateTime\.Today\b",
        RegexOptions.Compiled);

    // Pattern for ToFa Persian date conversion
    private static readonly Regex ToFaPattern = new(
        @"\.ToFa\s*\(",
        RegexOptions.Compiled);

    // Pattern for TimeZoneInfo.Local (server-timezone dependent)
    private static readonly Regex TimeZoneLocalPattern = new(
        @"\bTimeZoneInfo\.Local\b",
        RegexOptions.Compiled);

    // Pattern for DateTime.Parse without DateTimeStyles (risky - can produce Unspecified Kind)
    // Only matches simple Parse(string) calls, not the overloads with IFormatProvider/DateTimeStyles
    private static readonly Regex DateTimeParsePattern = new(
        @"\bDateTime\.Parse\s*\(\s*[^,)]+\s*\)",
        RegexOptions.Compiled);

    // Solution root (relative to test bin directory)
    private static readonly string SolutionRoot = GetSolutionRoot();

    // Directories to scan (relative to solution root)
    private static readonly string[] ScanRoots =
    {
        "Client",
        "Services",
        "Domains"
    };

    // Additional Viravin.* directories at solution root
    private static readonly string ViravinPattern = "Viravin.*";

    // Files/patterns to exclude from scanning
    private static readonly string[] ExcludedPatterns =
    {
        @"[\\/]obj[\\/]",
        @"[\\/]bin[\\/]",
        @"[\\/]\.vs[\\/]",
        @"\.backup$",
        @"\.Tests\.cs$",
        @"GuardrailTests\.cs$",
        @"TimePolicyGuardrailTests\.cs$",
        // Generated files
        @"\.Designer\.cs$",
        @"\.g\.cs$",
        @"\.generated\.cs$"
    };

    // Whitelisted files that are allowed to use prohibited patterns (legacy exceptions)
    // Add paths here ONLY if absolutely necessary and document why
    private static readonly string[] WhitelistedFiles =
    {
        // Cache expiration files use DateTimeOffset.Now for local timing - safe but not ideal
        // TODO: Refactor these to use injected IAppClock in a future cleanup
        @"Cache\CacheService.cs",          // Cache expiration timing
        @"Cache\CacheManager.cs",          // Cache expiration timing
        @"Infrastructure\Price.cs",        // Cache expiration in price lookups
        @"Infrastructure\Core.cs",         // Cache expiration timing (line 745)
        @"Providers\SnappShopProvider.cs", // Cache timing in crawler
        @"Providers\ZitroProvider.cs",     // Crawled timestamp (legacy)
        @"Handlers\UpdateHandler.cs",      // Telegram bot timing
        @"TapsiShop.Service\Worker.cs",    // TapsiShop worker cache timing
    };

    [Fact]
    public void Solution_Should_Not_Use_DateTime_Now()
    {
        var violations = ScanForPattern(DateTimeNowPattern, "DateTime.Now");

        violations.Should().BeEmpty(
            "DateTime.Now is prohibited. Use DateTimeOffset.UtcNow or IAppClock.UtcNow/TehranNow instead.\n" +
            "See docs/TimePolicy.md for guidance.\n\n" +
            $"Found {violations.Count} violation(s):\n" +
            string.Join("\n", violations.Take(20)));
    }

    [Fact]
    public void Solution_Should_Not_Use_DateTimeOffset_Now()
    {
        var violations = ScanForPattern(DateTimeOffsetNowPattern, "DateTimeOffset.Now");

        violations.Should().BeEmpty(
            "DateTimeOffset.Now is prohibited. Use DateTimeOffset.UtcNow instead.\n" +
            "See docs/TimePolicy.md for guidance.\n\n" +
            $"Found {violations.Count} violation(s):\n" +
            string.Join("\n", violations.Take(20)));
    }

    [Fact]
    public void Solution_Should_Not_Use_ToFa_Persian_Dates()
    {
        var violations = ScanForPattern(ToFaPattern, ".ToFa()");

        violations.Should().BeEmpty(
            ".ToFa() Persian date conversion is prohibited. Use IAppClock.FormatTehran() with Gregorian format.\n" +
            "See docs/TimePolicy.md for guidance.\n\n" +
            $"Found {violations.Count} violation(s):\n" +
            string.Join("\n", violations.Take(20)));
    }

    [Fact]
    public void Solution_Should_Not_Use_DateTime_Today()
    {
        var violations = ScanForPattern(DateTimeTodayPattern, "DateTime.Today");

        violations.Should().BeEmpty(
            "DateTime.Today is prohibited. It depends on server timezone.\n" +
            "Use DateTimeOffset.UtcNow.Date or IAppClock.TehranNow.Date instead.\n" +
            "See docs/TimePolicy.md for guidance.\n\n" +
            $"Found {violations.Count} violation(s):\n" +
            string.Join("\n", violations.Take(20)));
    }

    [Fact]
    public void Solution_Should_Not_Use_TimeZoneInfo_Local()
    {
        var violations = ScanForPattern(TimeZoneLocalPattern, "TimeZoneInfo.Local");

        violations.Should().BeEmpty(
            "TimeZoneInfo.Local is prohibited. It depends on server timezone.\n" +
            "Use explicit timezone (IAppClock.BusinessTimeZone or TimeZoneInfo.Utc) instead.\n" +
            "See docs/TimePolicy.md for guidance.\n\n" +
            $"Found {violations.Count} violation(s):\n" +
            string.Join("\n", violations.Take(20)));
    }

    [Fact]
    public void Solution_Should_Not_Use_DateTime_Parse_Without_Styles()
    {
        var violations = ScanForPattern(DateTimeParsePattern, "DateTime.Parse(string)");

        violations.Should().BeEmpty(
            "DateTime.Parse(string) without DateTimeStyles is prohibited.\n" +
            "Use TimeGuards.ParseIso8601ToUtc() or specify DateTimeStyles.RoundtripKind.\n" +
            "See docs/TimePolicy.md for guidance.\n\n" +
            $"Found {violations.Count} violation(s):\n" +
            string.Join("\n", violations.Take(20)));
    }

    private static List<string> ScanForPattern(Regex pattern, string patternName)
    {
        var violations = new List<string>();
        var scannedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Scan main directories
        foreach (var root in ScanRoots)
        {
            var dir = Path.Combine(SolutionRoot, root);
            if (Directory.Exists(dir) && scannedDirs.Add(dir))
            {
                ScanDirectory(dir, pattern, violations);
            }
        }

        // Scan Viravin.* directories
        foreach (var dir in Directory.EnumerateDirectories(SolutionRoot, ViravinPattern))
        {
            if (scannedDirs.Add(dir))
            {
                ScanDirectory(dir, pattern, violations);
            }
        }

        return violations;
    }

    private static void ScanDirectory(string directory, Regex pattern, List<string> violations)
    {
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories);
        }
        catch (Exception)
        {
            return; // Skip directories we can't access
        }

        foreach (var file in files)
        {
            if (ShouldExcludeFile(file))
                continue;

            ScanFile(file, pattern, violations);
        }
    }

    private static void ScanFile(string filePath, Regex pattern, List<string> violations)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(filePath);
        }
        catch (Exception)
        {
            return; // Skip files we can't read
        }

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.TrimStart();

            // Skip single-line comments
            if (trimmed.StartsWith("//"))
                continue;

            // Skip XML doc comments
            if (trimmed.StartsWith("///"))
                continue;

            if (pattern.IsMatch(line))
            {
                var relativePath = Path.GetRelativePath(SolutionRoot, filePath);
                violations.Add($"  {relativePath}:{i + 1}: {trimmed.TrimEnd()}");
            }
        }
    }

    private static bool ShouldExcludeFile(string filePath)
    {
        // Check excluded patterns first (bin/obj/etc)
        foreach (var pattern in ExcludedPatterns)
        {
            if (Regex.IsMatch(filePath, pattern, RegexOptions.IgnoreCase))
                return true;
        }

        // Check whitelisted files (partial path matching)
        var relativePath = Path.GetRelativePath(SolutionRoot, filePath);
        foreach (var whitelisted in WhitelistedFiles)
        {
            // Match if the relative path contains the whitelisted pattern
            if (relativePath.Contains(whitelisted, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string GetSolutionRoot()
    {
        // Navigate from test bin/Debug/net9.0 to solution root
        // Client/VWare.Calculator.Service.Tests/bin/Debug/net9.0 -> solution root
        var testDir = AppContext.BaseDirectory;
        var current = new DirectoryInfo(testDir);

        // Go up until we find the solution root (contains .sln or has Client + Services directories)
        while (current != null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, "Client")) &&
                Directory.Exists(Path.Combine(current.FullName, "Services")))
            {
                return current.FullName;
            }

            // Also check for .sln file
            if (current.GetFiles("*.sln").Length > 0)
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        // Fallback: assume we're in Client/VWare.Calculator.Service.Tests/bin/Debug/net9.0
        return Path.GetFullPath(Path.Combine(testDir, "..", "..", "..", "..", ".."));
    }
}
