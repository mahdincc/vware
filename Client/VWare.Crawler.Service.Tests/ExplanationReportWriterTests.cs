using FluentAssertions;
using VWare.Crawler.Service.Core.AI.Training.Reports;
using Xunit;

namespace VWare.Crawler.Service.Tests;

/// <summary>
/// Tests for ExplanationReportWriter - report generation for link matcher training.
/// </summary>
public class ExplanationReportWriterTests : IDisposable
{
    private readonly string _testDir;

    public ExplanationReportWriterTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"report_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDir))
        {
            Directory.Delete(_testDir, recursive: true);
        }
    }

    #region GenerateRunId Tests

    [Fact]
    public void GenerateRunId_IsDeterministic()
    {
        var csvPath = "test.csv";
        var timestamp = new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc);

        var runId1 = ExplanationReportWriter.GenerateRunId(csvPath, timestamp);
        var runId2 = ExplanationReportWriter.GenerateRunId(csvPath, timestamp);

        runId1.Should().Be(runId2);
    }

    [Fact]
    public void GenerateRunId_ContainsTimestamp()
    {
        var csvPath = "test.csv";
        var timestamp = new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc);

        var runId = ExplanationReportWriter.GenerateRunId(csvPath, timestamp);

        runId.Should().StartWith("20250115_103000_");
    }

    [Fact]
    public void GenerateRunId_ContainsHash()
    {
        var csvPath = "test.csv";
        var timestamp = new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc);

        var runId = ExplanationReportWriter.GenerateRunId(csvPath, timestamp);

        // Should be format: yyyyMMdd_HHmmss_XXXXXX (6 char hash)
        runId.Should().MatchRegex(@"^\d{8}_\d{6}_[a-f0-9]+$");
    }

    [Fact]
    public void GenerateRunId_DifferentPaths_ProduceDifferentHashes()
    {
        var timestamp = new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc);

        var runId1 = ExplanationReportWriter.GenerateRunId("path1.csv", timestamp);
        var runId2 = ExplanationReportWriter.GenerateRunId("path2.csv", timestamp);

        // Same timestamp, different path = different hash suffix
        runId1.Substring(0, 16).Should().Be(runId2.Substring(0, 16));
        runId1.Should().NotBe(runId2);
    }

    #endregion

    #region WriteReportsAsync Tests

    [Fact]
    public async Task WriteReportsAsync_CreatesDirectoryStructure()
    {
        var writer = new ExplanationReportWriter(_testDir);
        var explanations = CreateTestExplanations(1);

        await writer.WriteReportsAsync("Mobile140", "test_run", explanations, ExplainLevel.All);

        Directory.Exists(Path.Combine(_testDir, "Mobile140", "test_run")).Should().BeTrue();
        Directory.Exists(Path.Combine(_testDir, "Mobile140", "test_run", "items")).Should().BeTrue();
    }

    [Fact]
    public async Task WriteReportsAsync_WritesSummaryFiles()
    {
        var writer = new ExplanationReportWriter(_testDir);
        var explanations = CreateTestExplanations(3);

        await writer.WriteReportsAsync("Mobile140", "test_run", explanations, ExplainLevel.All);

        var runDir = Path.Combine(_testDir, "Mobile140", "test_run");
        File.Exists(Path.Combine(runDir, "SUMMARY.md")).Should().BeTrue();
        File.Exists(Path.Combine(runDir, "summary.json")).Should().BeTrue();
        File.Exists(Path.Combine(runDir, "mismatches.csv")).Should().BeTrue();
    }

    [Fact]
    public async Task WriteReportsAsync_ExplainLevelAll_WritesAllItemReports()
    {
        var writer = new ExplanationReportWriter(_testDir);
        var explanations = CreateTestExplanations(5);

        await writer.WriteReportsAsync("Mobile140", "test_run", explanations, ExplainLevel.All);

        var itemsDir = Path.Combine(_testDir, "Mobile140", "test_run", "items");
        var mdFiles = Directory.GetFiles(itemsDir, "*.md");
        var jsonFiles = Directory.GetFiles(itemsDir, "*.json");

        mdFiles.Length.Should().Be(5);
        jsonFiles.Length.Should().Be(5);
    }

    [Fact]
    public async Task WriteReportsAsync_ExplainLevelMismatch_WritesOnlyNonMatchItems()
    {
        var writer = new ExplanationReportWriter(_testDir);
        var explanations = new List<MatchExplanation>
        {
            CreateExplanation("item1", MatchOutcome.Match),
            CreateExplanation("item2", MatchOutcome.Mismatch),
            CreateExplanation("item3", MatchOutcome.Match),
            CreateExplanation("item4", MatchOutcome.Missing),
            CreateExplanation("item5", MatchOutcome.Ambiguous)
        };

        await writer.WriteReportsAsync("Mobile140", "test_run", explanations, ExplainLevel.Mismatch);

        var itemsDir = Path.Combine(_testDir, "Mobile140", "test_run", "items");
        var mdFiles = Directory.GetFiles(itemsDir, "*.md");

        // Should only have 3 (Mismatch, Missing, Ambiguous) not 5
        mdFiles.Length.Should().Be(3);
    }

    [Fact]
    public async Task WriteReportsAsync_ExplainLevelNone_WritesNoItemReports()
    {
        var writer = new ExplanationReportWriter(_testDir);
        var explanations = CreateTestExplanations(5);

        await writer.WriteReportsAsync("Mobile140", "test_run", explanations, ExplainLevel.None);

        var itemsDir = Path.Combine(_testDir, "Mobile140", "test_run", "items");
        var mdFiles = Directory.GetFiles(itemsDir, "*.md");

        mdFiles.Should().BeEmpty();
    }

    [Fact]
    public async Task WriteReportsAsync_SummaryContainsCorrectCounts()
    {
        var writer = new ExplanationReportWriter(_testDir);
        var explanations = new List<MatchExplanation>
        {
            CreateExplanation("item1", MatchOutcome.Match),
            CreateExplanation("item2", MatchOutcome.Match),
            CreateExplanation("item3", MatchOutcome.Mismatch),
            CreateExplanation("item4", MatchOutcome.Missing)
        };

        await writer.WriteReportsAsync("Mobile140", "test_run", explanations, ExplainLevel.All);

        var summaryPath = Path.Combine(_testDir, "Mobile140", "test_run", "SUMMARY.md");
        var content = await File.ReadAllTextAsync(summaryPath);

        // Markdown table format: | Total Evaluated | 4 |
        content.Should().Contain("| Total Evaluated | 4 |");
        content.Should().Contain("| Matches | 2 |");
        content.Should().Contain("| Mismatches | 1 |");
        content.Should().Contain("| Missing | 1 |");
    }

    [Fact]
    public async Task WriteReportsAsync_OutputIsDeterministic()
    {
        var explanations = CreateTestExplanations(3);

        // Write reports twice to different locations
        var dir1 = Path.Combine(_testDir, "run1");
        var dir2 = Path.Combine(_testDir, "run2");

        var writer1 = new ExplanationReportWriter(dir1);
        var writer2 = new ExplanationReportWriter(dir2);

        await writer1.WriteReportsAsync("Mobile140", "test", explanations, ExplainLevel.All);
        await writer2.WriteReportsAsync("Mobile140", "test", explanations, ExplainLevel.All);

        // Compare item report files (these should be deterministic)
        var items1 = Path.Combine(dir1, "Mobile140", "test", "items");
        var items2 = Path.Combine(dir2, "Mobile140", "test", "items");

        var files1 = Directory.GetFiles(items1).OrderBy(f => f).ToList();
        var files2 = Directory.GetFiles(items2).OrderBy(f => f).ToList();

        files1.Select(Path.GetFileName).Should().BeEquivalentTo(files2.Select(Path.GetFileName));

        // Compare content of each file
        foreach (var (f1, f2) in files1.Zip(files2))
        {
            var content1 = await File.ReadAllTextAsync(f1);
            var content2 = await File.ReadAllTextAsync(f2);
            content1.Should().Be(content2, because: $"{Path.GetFileName(f1)} should be deterministic");
        }
    }

    [Fact]
    public async Task WriteReportsAsync_MismatchesCsvHasCorrectHeaders()
    {
        var writer = new ExplanationReportWriter(_testDir);
        var explanations = CreateTestExplanations(2);

        await writer.WriteReportsAsync("Mobile140", "test_run", explanations, ExplainLevel.All);

        var csvPath = Path.Combine(_testDir, "Mobile140", "test_run", "mismatches.csv");
        var lines = await File.ReadAllLinesAsync(csvPath);

        lines.Should().NotBeEmpty();
        lines[0].Should().Contain("ItemKey");
        lines[0].Should().Contain("ProductTitle");
        lines[0].Should().Contain("Outcome");
        lines[0].Should().Contain("PredictedUrl");
        // Uses FirstGroundTruthUrl as column name
        lines[0].Should().Contain("GroundTruthUrl");
    }

    [Fact]
    public async Task WriteReportsAsync_NoSensitiveDataInReports()
    {
        var writer = new ExplanationReportWriter(_testDir);
        var explanations = CreateTestExplanations(2);

        await writer.WriteReportsAsync("Mobile140", "test_run", explanations, ExplainLevel.All);

        var runDir = Path.Combine(_testDir, "Mobile140", "test_run");
        var allFiles = Directory.GetFiles(runDir, "*", SearchOption.AllDirectories);

        foreach (var file in allFiles)
        {
            var content = await File.ReadAllTextAsync(file);

            // Check that no sensitive patterns are present
            content.Should().NotContain("password", "Files should not contain password");
            content.Should().NotContain("secret", "Files should not contain secret");
            content.Should().NotContain("api_key", "Files should not contain api_key");
            content.Should().NotContain("apikey", "Files should not contain apikey");
            content.Should().NotContainEquivalentOf("authorization:", "Files should not contain authorization header");
        }
    }

    #endregion

    #region Helper Methods

    private static List<MatchExplanation> CreateTestExplanations(int count)
    {
        var explanations = new List<MatchExplanation>();
        for (var i = 0; i < count; i++)
        {
            explanations.Add(CreateExplanation($"item_{i:D3}", MatchOutcome.Match));
        }
        return explanations;
    }

    private static MatchExplanation CreateExplanation(string itemKey, MatchOutcome outcome)
    {
        // Extract row number from itemKey (e.g., "item_001" -> 1, "item1" -> 1)
        var rowNumber = 0;
        var numericPart = new string(itemKey.Where(char.IsDigit).ToArray());
        if (!string.IsNullOrEmpty(numericPart))
        {
            int.TryParse(numericPart, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out rowNumber);
        }

        return new MatchExplanation
        {
            Shop = "Mobile140",
            Supplier = "Mobile140",
            ItemKey = itemKey,
            ProductTitle = $"Test Product {itemKey}",
            GroundTruthUrls = new[] { $"https://mobile140.com/product/{itemKey}" },
            GroundTruthCanonical = new[] { $"https://mobile140.com/product/{itemKey}" },
            PredictedUrl = outcome == MatchOutcome.Match
                ? $"https://mobile140.com/product/{itemKey}"
                : $"https://mobile140.com/product/wrong_{itemKey}",
            PredictedCanonical = outcome == MatchOutcome.Match
                ? $"https://mobile140.com/product/{itemKey}"
                : $"https://mobile140.com/product/wrong_{itemKey}",
            Outcome = outcome,
            DecisionType = DecisionType.TokenScoringMatch,
            Score = outcome == MatchOutcome.Match ? 9.5 : 5.0,
            ScoreBreakdown = new Dictionary<string, double> { ["totalScore"] = outcome == MatchOutcome.Match ? 9.5 : 5.0 },
            Reasoning = new[] { "Test reasoning" },
            Recommendations = outcome == MatchOutcome.Match
                ? Array.Empty<string>()
                : new[] { "Test recommendation" },
            RowNumber = rowNumber
        };
    }

    #endregion
}
