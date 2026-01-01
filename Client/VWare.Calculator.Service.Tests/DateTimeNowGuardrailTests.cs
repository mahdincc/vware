using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Guardrail tests to prevent usage of DateTime.Now in the codebase.
/// DateTime.Now uses server-local time which can cause timezone bugs.
/// Use IAppClock.TehranNow or IAppClock.UtcNow instead.
/// </summary>
public class DateTimeNowGuardrailTests
{
    // Pattern matches DateTime.Now but not DateTime.Now.Date (which is slightly different)
    // We want to catch: DateTime.Now, DateTime.Now.Something
    // But allow: DateTime.UtcNow
    private static readonly Regex DateTimeNowPattern = new(
        @"DateTime\.Now(?!Date)(?!\s*\.\s*Date\b)",
        RegexOptions.Compiled);

    // Pattern for ToFa Persian date conversion
    private static readonly Regex ToFaPattern = new(
        @"\.ToFa\s*\(",
        RegexOptions.Compiled);

    // Directories to scan (relative to test project)
    private static readonly string[] SourceDirectories =
    {
        @"..\..\..\..\VWare.Calculator.Service",
        @"..\..\..\..\..\Viravin.Calculator",
        @"..\..\..\..\..\Services\Calculator"
    };

    // Files/patterns to exclude from scanning
    private static readonly string[] ExcludedPatterns =
    {
        @"\.backup$",
        @"\\obj\\",
        @"\\bin\\",
        @"\.Tests\.cs$",
        @"GuardrailTests\.cs$"
    };

    [Fact]
    public void Calculator_Service_Should_Not_Use_DateTime_Now()
    {
        // Arrange
        var violations = new List<string>();
        var testDir = AppContext.BaseDirectory;

        foreach (var relativeDir in SourceDirectories)
        {
            var sourceDir = Path.GetFullPath(Path.Combine(testDir, relativeDir));
            if (!Directory.Exists(sourceDir))
                continue;

            var csFiles = Directory.GetFiles(sourceDir, "*.cs", SearchOption.AllDirectories);

            foreach (var file in csFiles)
            {
                if (ShouldExcludeFile(file))
                    continue;

                var content = File.ReadAllText(file);
                var lines = content.Split('\n');

                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];

                    // Skip comments
                    if (line.TrimStart().StartsWith("//"))
                        continue;

                    if (DateTimeNowPattern.IsMatch(line))
                    {
                        var relativePath = Path.GetRelativePath(sourceDir, file);
                        violations.Add($"{relativePath}:{i + 1}: {line.Trim()}");
                    }
                }
            }
        }

        // Assert
        violations.Should().BeEmpty(
            "DateTime.Now is prohibited. Use IAppClock.TehranNow or Stopwatch for duration tracking. " +
            $"Found {violations.Count} violation(s):\n" +
            string.Join("\n", violations.Take(20)));
    }

    [Fact]
    public void Calculator_Service_Should_Not_Use_ToFa_Persian_Dates()
    {
        // Arrange
        var violations = new List<string>();
        var testDir = AppContext.BaseDirectory;

        foreach (var relativeDir in SourceDirectories)
        {
            var sourceDir = Path.GetFullPath(Path.Combine(testDir, relativeDir));
            if (!Directory.Exists(sourceDir))
                continue;

            var csFiles = Directory.GetFiles(sourceDir, "*.cs", SearchOption.AllDirectories);

            foreach (var file in csFiles)
            {
                if (ShouldExcludeFile(file))
                    continue;

                var content = File.ReadAllText(file);
                var lines = content.Split('\n');

                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];

                    // Skip comments
                    if (line.TrimStart().StartsWith("//"))
                        continue;

                    if (ToFaPattern.IsMatch(line))
                    {
                        var relativePath = Path.GetRelativePath(sourceDir, file);
                        violations.Add($"{relativePath}:{i + 1}: {line.Trim()}");
                    }
                }
            }
        }

        // Assert
        violations.Should().BeEmpty(
            ".ToFa() Persian date conversion is prohibited. Use IAppClock.FormatTehran() with Gregorian format. " +
            $"Found {violations.Count} violation(s):\n" +
            string.Join("\n", violations.Take(20)));
    }

    private static bool ShouldExcludeFile(string filePath)
    {
        foreach (var pattern in ExcludedPatterns)
        {
            if (Regex.IsMatch(filePath, pattern, RegexOptions.IgnoreCase))
                return true;
        }
        return false;
    }
}
