namespace VWare.Crawler.Service.Configuration;

/// <summary>
/// Configuration options for the GapGPT match validation layer.
/// Maps to "MatchValidation" section in appsettings.json.
/// </summary>
public sealed class MatchValidationOptions
{
    public const string SectionName = "MatchValidation";

    /// <summary>
    /// Enable or disable the GapGPT validation layer.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Only validate if primary matcher score is &gt;= this value (0-10 scale).
    /// Lower scores are rejected without validation.
    /// </summary>
    public double MinPrimaryScoreForValidation { get; set; } = 6.0;

    /// <summary>
    /// GapGPT must return confidence &gt;= this value (0-100 scale) to approve.
    /// </summary>
    public double ApprovalConfidenceThreshold { get; set; } = 70.0;

    /// <summary>
    /// Path to training files directory containing category matching rule markdown files.
    /// </summary>
    public string TrainingFilesPath { get; set; } = @"D:\Games\V_Ware\codex\VWare\Presentation\ai-knowledge\matching-rules";

    /// <summary>
    /// Behavior when GapGPT fails or times out.
    /// false = approve with low confidence (don't block pipeline).
    /// true = reject the match (safer but may miss valid matches).
    /// </summary>
    public bool RejectOnValidatorFailure { get; set; } = false;

    /// <summary>
    /// Timeout for GapGPT validation calls in seconds.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Include few-shot examples from training files in the validation prompt.
    /// </summary>
    public bool IncludeFewShotExamples { get; set; } = true;

    /// <summary>
    /// Number of test case examples to include in prompt (if IncludeFewShotExamples is true).
    /// </summary>
    public int FewShotExampleCount { get; set; } = 3;

    /// <summary>
    /// Model to use for validation. Overrides the default GapGpt model if set.
    /// Use a cheaper/faster model (e.g., claude-3-5-haiku) for cost efficiency.
    /// </summary>
    public string? Model { get; set; }

    /// <summary>
    /// Temperature for validation calls. Lower = more deterministic.
    /// </summary>
    public double Temperature { get; set; } = 0.1;

    /// <summary>
    /// Maximum tokens for validation response.
    /// </summary>
    public int MaxTokens { get; set; } = 256;
}
