using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.Core.AI.Training.Reports;

/// <summary>
/// Level of detail for explanation reports.
/// </summary>
public enum ExplainLevel
{
    /// <summary>No item-level reports, only summary.</summary>
    None,

    /// <summary>Only generate reports for mismatches/missing/ambiguous.</summary>
    Mismatch,

    /// <summary>Generate reports for all items.</summary>
    All
}

/// <summary>
/// Writes explanation reports for link matcher training/compliance runs.
/// </summary>
public sealed class ExplanationReportWriter
{
    private readonly ILogger<ExplanationReportWriter>? _logger;
    private readonly string _baseReportDir;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public ExplanationReportWriter(
        ILogger<ExplanationReportWriter> logger,
        string baseReportDir = "./reports/linkmatcher")
    {
        _logger = logger;
        _baseReportDir = baseReportDir;
    }

    /// <summary>
    /// Constructor without logger for simple usage.
    /// </summary>
    public ExplanationReportWriter(string baseReportDir)
    {
        _logger = null;
        _baseReportDir = baseReportDir;
    }

    /// <summary>
    /// Generates a deterministic run ID from timestamp and CSV file info.
    /// </summary>
    public static string GenerateRunId(string csvPath, DateTime utcTimestamp)
    {
        var timestamp = utcTimestamp.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);

        // Compute short hash from CSV path and file size
        var hashInput = csvPath;
        if (File.Exists(csvPath))
        {
            var fileInfo = new FileInfo(csvPath);
            hashInput = $"{csvPath}|{fileInfo.Length}";
        }

        var hashBytes = MD5.HashData(Encoding.UTF8.GetBytes(hashInput));
        var shortHash = Convert.ToHexString(hashBytes)[..6].ToLowerInvariant();

        return $"{timestamp}_{shortHash}";
    }

    /// <summary>
    /// Computes a hash of the CSV file for reproducibility tracking.
    /// </summary>
    public static string ComputeCsvHash(string csvPath)
    {
        if (!File.Exists(csvPath))
            return "file_not_found";

        try
        {
            using var stream = File.OpenRead(csvPath);
            var hashBytes = MD5.HashData(stream);
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }
        catch
        {
            return "hash_error";
        }
    }

    /// <summary>
    /// Gets a relative path from the current working directory.
    /// </summary>
    public static string GetRelativePath(string fullPath)
    {
        try
        {
            var basePath = Directory.GetCurrentDirectory();
            return Path.GetRelativePath(basePath, fullPath);
        }
        catch
        {
            return Path.GetFileName(fullPath);
        }
    }

    /// <summary>
    /// Writes all reports for a compliance validation run.
    /// </summary>
    public async Task WriteReportsAsync(
        string shop,
        string runId,
        IReadOnlyList<MatchExplanation> explanations,
        ExplainLevel level,
        CancellationToken cancellationToken = default)
    {
        var runDir = Path.Combine(_baseReportDir, shop, runId);
        var itemsDir = Path.Combine(runDir, "items");

        // Create directories
        Directory.CreateDirectory(runDir);
        Directory.CreateDirectory(itemsDir);

        _logger?.LogInformation("Writing reports to {Dir}", runDir);

        // Sort explanations by ItemKey for deterministic output
        var sorted = explanations
            .OrderBy(e => e.ItemKey, StringComparer.Ordinal)
            .ToList();

        // Write item reports based on level
        IReadOnlyList<MatchExplanation> itemsToWrite = level switch
        {
            ExplainLevel.None => Array.Empty<MatchExplanation>(),
            ExplainLevel.Mismatch => sorted.Where(e => e.Outcome != MatchOutcome.Match).ToList(),
            ExplainLevel.All => sorted,
            _ => sorted.Where(e => e.Outcome != MatchOutcome.Match).ToList()
        };

        foreach (var explanation in itemsToWrite)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            await WriteItemReportAsync(itemsDir, explanation, cancellationToken);
        }

        // Generate and write summary
        var summary = GenerateSummary(shop, runId, sorted);
        await WriteSummaryAsync(runDir, summary, cancellationToken);

        // Write mismatches CSV
        await WriteMismatchesCsvAsync(runDir, sorted, cancellationToken);

        _logger?.LogInformation(
            "Reports written: {Items} item reports, summary, mismatches.csv",
            itemsToWrite.Count);
    }

    /// <summary>
    /// Writes a single item report (MD + JSON).
    /// </summary>
    public async Task WriteItemReportAsync(
        string itemsDir,
        MatchExplanation explanation,
        CancellationToken cancellationToken = default)
    {
        var safeKey = SanitizeFileName(explanation.ItemKey);
        var mdPath = Path.Combine(itemsDir, $"{safeKey}.md");
        var jsonPath = Path.Combine(itemsDir, $"{safeKey}.json");

        // Write JSON
        var json = JsonSerializer.Serialize(explanation, JsonOptions);
        await File.WriteAllTextAsync(jsonPath, json, Encoding.UTF8, cancellationToken);

        // Write Markdown
        var md = GenerateItemMarkdown(explanation);
        await File.WriteAllTextAsync(mdPath, md, Encoding.UTF8, cancellationToken);
    }

    /// <summary>
    /// Generates the markdown content for a single item report.
    /// </summary>
    private static string GenerateItemMarkdown(MatchExplanation exp)
    {
        var sb = new StringBuilder();

        // Header
        sb.AppendLine($"# Item Report: {exp.ItemKey}");
        sb.AppendLine();
        sb.AppendLine("| Field | Value |");
        sb.AppendLine("|-------|-------|");
        sb.AppendLine($"| Shop | {exp.Shop} |");
        sb.AppendLine($"| Supplier | {exp.Supplier} |");
        sb.AppendLine($"| ItemKey | {exp.ItemKey} |");
        sb.AppendLine($"| Outcome | **{exp.Outcome}** |");
        sb.AppendLine($"| DecisionType | {exp.DecisionType} |");
        sb.AppendLine($"| Score | {FormatScore(exp.Score)} |");
        sb.AppendLine($"| Row | {exp.RowNumber} |");
        sb.AppendLine();

        // Input
        sb.AppendLine("## Input");
        sb.AppendLine();
        sb.AppendLine($"**Product Title:** {exp.ProductTitle}");
        sb.AppendLine();

        // Ground Truth
        sb.AppendLine("## Ground Truth");
        sb.AppendLine();
        if (exp.GroundTruthUrls.Count > 0)
        {
            sb.AppendLine("**URLs (raw):**");
            foreach (var url in exp.GroundTruthUrls)
            {
                sb.AppendLine($"- {url}");
            }
            sb.AppendLine();
            sb.AppendLine("**URLs (canonical):**");
            foreach (var url in exp.GroundTruthCanonical)
            {
                sb.AppendLine($"- {url}");
            }
        }
        else
        {
            sb.AppendLine("*No ground truth URLs provided.*");
        }
        sb.AppendLine();

        // Prediction
        sb.AppendLine("## Prediction");
        sb.AppendLine();
        if (!string.IsNullOrEmpty(exp.PredictedUrl))
        {
            sb.AppendLine($"**URL (raw):** {exp.PredictedUrl}");
            sb.AppendLine();
            sb.AppendLine($"**URL (canonical):** {exp.PredictedCanonical}");
        }
        else
        {
            sb.AppendLine("*No prediction made.*");
        }
        sb.AppendLine();

        // Result
        sb.AppendLine("## Result");
        sb.AppendLine();
        sb.AppendLine($"**Outcome:** {exp.Outcome}");
        sb.AppendLine();
        sb.AppendLine($"**Decision Type:** {exp.DecisionType}");
        sb.AppendLine();

        // Reasoning
        sb.AppendLine("## Why (Reasons)");
        sb.AppendLine();
        if (exp.Reasoning.Count > 0)
        {
            foreach (var reason in exp.Reasoning)
            {
                sb.AppendLine($"- {reason}");
            }
        }
        else
        {
            sb.AppendLine("*No specific reasons recorded.*");
        }
        sb.AppendLine();

        // Score Breakdown
        if (exp.ScoreBreakdown.Count > 0)
        {
            sb.AppendLine("## Score Breakdown");
            sb.AppendLine();
            sb.AppendLine("| Component | Score |");
            sb.AppendLine("|-----------|-------|");
            foreach (var (key, value) in exp.ScoreBreakdown.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                sb.AppendLine($"| {key} | {value.ToString("F2", CultureInfo.InvariantCulture)} |");
            }
            sb.AppendLine();
        }

        // Extracted Attributes
        if (exp.ExtractedAttributes != null)
        {
            sb.AppendLine("## Extracted Attributes");
            sb.AppendLine();
            sb.AppendLine("| Attribute | Value |");
            sb.AppendLine("|-----------|-------|");
            sb.AppendLine($"| Brand | {exp.ExtractedAttributes.Brand ?? "-"} |");
            sb.AppendLine($"| Model | {exp.ExtractedAttributes.Model ?? "-"} |");
            sb.AppendLine($"| Network | {exp.ExtractedAttributes.Network ?? "-"} |");
            sb.AppendLine($"| RAM | {FormatInt(exp.ExtractedAttributes.RamGb)} |");
            sb.AppendLine($"| Storage | {FormatInt(exp.ExtractedAttributes.StorageGb)} |");
            sb.AppendLine($"| Variants | {FormatList(exp.ExtractedAttributes.Variants)} |");
            sb.AppendLine($"| Category | {exp.ExtractedAttributes.Category ?? "-"} |");
            sb.AppendLine();
        }

        // Hard Reject Audit
        if (exp.HardRejectChecks != null)
        {
            sb.AppendLine("## Hard Reject Audit");
            sb.AppendLine();
            if (exp.HardRejectChecks.Triggered)
            {
                sb.AppendLine($"**Triggered by:** {exp.HardRejectChecks.TriggeredBy}");
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine("*No hard reject triggered.*");
                sb.AppendLine();
            }

            sb.AppendLine("| Attribute | Source | Candidate | Equal | Both Known |");
            sb.AppendLine("|-----------|--------|-----------|-------|------------|");
            WriteCheckRow(sb, "Brand", exp.HardRejectChecks.Brand);
            WriteCheckRow(sb, "Model", exp.HardRejectChecks.Model);
            WriteCheckRow(sb, "Network", exp.HardRejectChecks.Network);
            WriteCheckRow(sb, "RAM", exp.HardRejectChecks.Ram);
            WriteCheckRow(sb, "Storage", exp.HardRejectChecks.Storage);
            WriteCheckRow(sb, "Variant", exp.HardRejectChecks.Variant);
            sb.AppendLine();
        }

        // Top Candidates
        sb.AppendLine("## Top Candidates");
        sb.AppendLine();
        if (exp.TopCandidates.Count > 0)
        {
            sb.AppendLine("| # | URL | Score | Notes |");
            sb.AppendLine("|---|-----|-------|-------|");
            var rank = 1;
            foreach (var candidate in exp.TopCandidates.Take(5))
            {
                var notes = candidate.Notes ?? "-";
                sb.AppendLine($"| {rank} | {candidate.Canonical} | {candidate.Score.ToString("F2", CultureInfo.InvariantCulture)} | {notes} |");
                rank++;
            }
        }
        else
        {
            sb.AppendLine("*No candidates evaluated.*");
        }
        sb.AppendLine();

        // Recommendations
        sb.AppendLine("## Recommendations");
        sb.AppendLine();
        if (exp.Recommendations.Count > 0)
        {
            foreach (var rec in exp.Recommendations)
            {
                sb.AppendLine($"- {rec}");
            }
        }
        else
        {
            sb.AppendLine("*No specific recommendations.*");
        }
        sb.AppendLine();

        // Dataset Info
        if (exp.DatasetInfo != null)
        {
            sb.AppendLine("## Dataset Info");
            sb.AppendLine();
            sb.AppendLine($"- **CSV Path:** {exp.DatasetInfo.CsvPathRelative}");
            sb.AppendLine($"- **CSV Hash:** {exp.DatasetInfo.CsvHash}");
            sb.AppendLine($"- **Rows Used:** {exp.DatasetInfo.RowsUsed}");
            sb.AppendLine($"- **Run ID:** {exp.DatasetInfo.RunId}");
            sb.AppendLine($"- **Generated At:** {exp.DatasetInfo.GeneratedAtUtc}");
        }

        return sb.ToString();
    }

    private static void WriteCheckRow(StringBuilder sb, string name, AttributeCheck check)
    {
        var source = check.SourceValue ?? "-";
        var candidate = check.CandidateValue ?? "-";
        var equal = check.Equal ? "Yes" : "No";
        var bothKnown = check.BothKnown ? "Yes" : "No";
        sb.AppendLine($"| {name} | {source} | {candidate} | {equal} | {bothKnown} |");
    }

    /// <summary>
    /// Generates summary statistics from explanations.
    /// </summary>
    private static ComplianceSummary GenerateSummary(
        string shop,
        string runId,
        IReadOnlyList<MatchExplanation> explanations)
    {
        var total = explanations.Count;
        var matches = explanations.Count(e => e.Outcome == MatchOutcome.Match);
        var mismatches = explanations.Count(e => e.Outcome == MatchOutcome.Mismatch);
        var missing = explanations.Count(e => e.Outcome == MatchOutcome.Missing);
        var ambiguous = explanations.Count(e => e.Outcome == MatchOutcome.Ambiguous);

        var top1Accuracy = total > 0 ? (double)matches / total : 0;
        var precision = (matches + mismatches) > 0 ? (double)matches / (matches + mismatches) : 0;
        var recall = total > 0 ? (double)matches / total : 0;

        // Breakdown by decision type
        var byDecisionType = explanations
            .GroupBy(e => e.DecisionType.ToString())
            .ToDictionary(g => g.Key, g => g.Count());

        // Breakdown by supplier host
        var byHost = explanations
            .Where(e => e.GroundTruthUrls.Count > 0)
            .Select(e => UrlCanonicalizer.ExtractHost(e.GroundTruthUrls[0]))
            .Where(h => !string.IsNullOrEmpty(h))
            .GroupBy(h => h!)
            .ToDictionary(g => g.Key, g => g.Count());

        // Top failure causes
        var failures = explanations
            .Where(e => e.Outcome != MatchOutcome.Match)
            .ToList();

        var failureCauses = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var failure in failures)
        {
            var cause = GenerateFailureCauseKey(failure);
            failureCauses.TryGetValue(cause, out var count);
            failureCauses[cause] = count + 1;
        }

        var topCauses = failureCauses
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Take(10)
            .Select(kv => new FailureCause
            {
                Cause = kv.Key,
                Count = kv.Value,
                Percentage = failures.Count > 0 ? (double)kv.Value / failures.Count * 100 : 0
            })
            .ToList();

        // Get dataset info from first explanation
        var datasetInfo = explanations.FirstOrDefault()?.DatasetInfo;

        return new ComplianceSummary
        {
            Shop = shop,
            RunId = runId,
            GeneratedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            TotalEvaluated = total,
            Matches = matches,
            Mismatches = mismatches,
            Missing = missing,
            Ambiguous = ambiguous,
            Top1Accuracy = top1Accuracy,
            Precision = precision,
            Recall = recall,
            ByDecisionType = byDecisionType,
            BySupplierHost = byHost,
            TopFailureCauses = topCauses,
            DatasetInfo = datasetInfo
        };
    }

    private static string GenerateFailureCauseKey(MatchExplanation failure)
    {
        var parts = new List<string> { failure.DecisionType.ToString() };

        if (failure.HardRejectChecks?.Triggered == true)
        {
            parts.Add($"HardReject:{failure.HardRejectChecks.TriggeredBy}");
        }

        if (failure.Outcome == MatchOutcome.Missing)
        {
            parts.Add("NoPrediction");
        }

        return string.Join("|", parts);
    }

    /// <summary>
    /// Writes the summary files (MD + JSON).
    /// </summary>
    private async Task WriteSummaryAsync(
        string runDir,
        ComplianceSummary summary,
        CancellationToken cancellationToken)
    {
        // Write JSON
        var jsonPath = Path.Combine(runDir, "summary.json");
        var json = JsonSerializer.Serialize(summary, JsonOptions);
        await File.WriteAllTextAsync(jsonPath, json, Encoding.UTF8, cancellationToken);

        // Write Markdown
        var mdPath = Path.Combine(runDir, "SUMMARY.md");
        var md = GenerateSummaryMarkdown(summary);
        await File.WriteAllTextAsync(mdPath, md, Encoding.UTF8, cancellationToken);
    }

    private static string GenerateSummaryMarkdown(ComplianceSummary s)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"# Compliance Summary: {s.Shop}");
        sb.AppendLine();
        sb.AppendLine($"**Run ID:** {s.RunId}");
        sb.AppendLine();
        sb.AppendLine($"**Generated:** {s.GeneratedAtUtc}");
        sb.AppendLine();

        // Totals
        sb.AppendLine("## Totals");
        sb.AppendLine();
        sb.AppendLine("| Metric | Count |");
        sb.AppendLine("|--------|-------|");
        sb.AppendLine($"| Total Evaluated | {s.TotalEvaluated} |");
        sb.AppendLine($"| Matches | {s.Matches} |");
        sb.AppendLine($"| Mismatches | {s.Mismatches} |");
        sb.AppendLine($"| Missing | {s.Missing} |");
        sb.AppendLine($"| Ambiguous | {s.Ambiguous} |");
        sb.AppendLine();

        // Metrics
        sb.AppendLine("## Metrics");
        sb.AppendLine();
        sb.AppendLine("| Metric | Value |");
        sb.AppendLine("|--------|-------|");
        sb.AppendLine($"| Top-1 Accuracy | {FormatPercent(s.Top1Accuracy)} |");
        sb.AppendLine($"| Precision | {FormatPercent(s.Precision)} |");
        sb.AppendLine($"| Recall | {FormatPercent(s.Recall)} |");
        sb.AppendLine();

        // By Decision Type
        if (s.ByDecisionType.Count > 0)
        {
            sb.AppendLine("## Breakdown by Decision Type");
            sb.AppendLine();
            sb.AppendLine("| Decision Type | Count |");
            sb.AppendLine("|---------------|-------|");
            foreach (var (type, count) in s.ByDecisionType.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                sb.AppendLine($"| {type} | {count} |");
            }
            sb.AppendLine();
        }

        // By Supplier Host
        if (s.BySupplierHost.Count > 0)
        {
            sb.AppendLine("## Breakdown by Supplier Host");
            sb.AppendLine();
            sb.AppendLine("| Host | Count |");
            sb.AppendLine("|------|-------|");
            foreach (var (host, count) in s.BySupplierHost.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                sb.AppendLine($"| {host} | {count} |");
            }
            sb.AppendLine();
        }

        // Top Failure Causes
        if (s.TopFailureCauses.Count > 0)
        {
            sb.AppendLine("## Top 10 Failure Causes");
            sb.AppendLine();
            sb.AppendLine("| # | Cause | Count | % of Failures |");
            sb.AppendLine("|---|-------|-------|---------------|");
            var rank = 1;
            foreach (var cause in s.TopFailureCauses)
            {
                sb.AppendLine($"| {rank} | {cause.Cause} | {cause.Count} | {cause.Percentage.ToString("F1", CultureInfo.InvariantCulture)}% |");
                rank++;
            }
            sb.AppendLine();
        }

        // Dataset Info
        if (s.DatasetInfo != null)
        {
            sb.AppendLine("## Dataset Info");
            sb.AppendLine();
            sb.AppendLine($"- **CSV Path:** {s.DatasetInfo.CsvPathRelative}");
            sb.AppendLine($"- **CSV Hash:** {s.DatasetInfo.CsvHash}");
            sb.AppendLine($"- **Rows Used:** {s.DatasetInfo.RowsUsed}");
            sb.AppendLine($"- **Run ID:** {s.DatasetInfo.RunId}");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Writes mismatches CSV file.
    /// </summary>
    private async Task WriteMismatchesCsvAsync(
        string runDir,
        IReadOnlyList<MatchExplanation> explanations,
        CancellationToken cancellationToken)
    {
        var path = Path.Combine(runDir, "mismatches.csv");
        var sb = new StringBuilder();

        // Header
        sb.AppendLine("ItemKey,ProductTitle,Outcome,DecisionType,PredictedUrl,FirstGroundTruthUrl,Notes");

        // Data rows (non-matches only)
        var nonMatches = explanations
            .Where(e => e.Outcome != MatchOutcome.Match)
            .OrderBy(e => e.ItemKey, StringComparer.Ordinal);

        foreach (var exp in nonMatches)
        {
            var itemKey = EscapeCsv(exp.ItemKey);
            var title = EscapeCsv(exp.ProductTitle);
            var outcome = exp.Outcome.ToString();
            var decision = exp.DecisionType.ToString();
            var predicted = EscapeCsv(exp.PredictedUrl ?? "");
            var groundTruth = EscapeCsv(exp.GroundTruthUrls.FirstOrDefault() ?? "");
            var notes = EscapeCsv(string.Join("; ", exp.Reasoning.Take(2)));

            sb.AppendLine($"{itemKey},{title},{outcome},{decision},{predicted},{groundTruth},{notes}");
        }

        await File.WriteAllTextAsync(path, sb.ToString(), Encoding.UTF8, cancellationToken);
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";

        // If contains comma, quote, or newline, wrap in quotes and escape quotes
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }

    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "unknown";

        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);

        foreach (var c in name)
        {
            sb.Append(invalid.Contains(c) ? '_' : c);
        }

        var result = sb.ToString();

        // Limit length
        if (result.Length > 100)
            result = result[..100];

        return result;
    }

    private static string FormatScore(double? score)
    {
        return score.HasValue
            ? score.Value.ToString("F2", CultureInfo.InvariantCulture)
            : "-";
    }

    private static string FormatInt(int? value)
    {
        return value.HasValue
            ? value.Value.ToString(CultureInfo.InvariantCulture)
            : "-";
    }

    private static string FormatList(IReadOnlyList<string> list)
    {
        return list.Count > 0 ? string.Join(", ", list) : "-";
    }

    private static string FormatPercent(double value)
    {
        return (value * 100).ToString("F1", CultureInfo.InvariantCulture) + "%";
    }
}
