using Domains.Enums;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Core.AI;
using VWare.Crawler.Service.Core.AI.Training;
using VWare.Crawler.Service.Core.AI.Training.Reports;

namespace VWare.Crawler.Service.Execution;

/// <summary>
/// Runs link matcher training and compliance validation.
/// </summary>
public sealed class LinkMatcherTrainingRunner
{
    private readonly TrainingDataLoader _dataLoader;
    private readonly LinkMatcherTrainer _trainer;
    private readonly ComplianceValidator _validator;
    private readonly ILinkMatcher? _aiMatcher;
    private readonly ILogger<LinkMatcherTrainingRunner> _logger;

    public LinkMatcherTrainingRunner(
        TrainingDataLoader dataLoader,
        LinkMatcherTrainer trainer,
        ComplianceValidator validator,
        ILinkMatcher? aiMatcher,
        ILogger<LinkMatcherTrainingRunner> logger)
    {
        _dataLoader = dataLoader;
        _trainer = trainer;
        _validator = validator;
        _aiMatcher = aiMatcher;
        _logger = logger;
    }

    /// <summary>
    /// Trains the link matcher from CSV data and returns a trained matcher.
    /// </summary>
    public async Task<TrainedLinkMatcher> TrainFromCsvAsync(
        string csvPath,
        Shop targetShop,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Loading training data from {Path}", csvPath);

        var trainingData = await _dataLoader.LoadFromCsvAsync(csvPath, cancellationToken);
        var stats = trainingData.GetStats();

        _logger.LogInformation("Training data loaded: {Total} total mappings", stats.TotalMappings);
        foreach (var (shop, count) in stats.MappingsPerShop)
        {
            _logger.LogInformation("  {Shop}: {Count} mappings, {Slugs} unique slugs",
                shop, count, stats.UniqueSlugsPerShop.GetValueOrDefault(shop));
        }

        var model = _trainer.Train(trainingData, targetShop);
        var trainedMatcher = new TrainedLinkMatcher(
            LoggerFactory.Create(b => b.AddConsole()).CreateLogger<TrainedLinkMatcher>(),
            _aiMatcher);

        trainedMatcher.LoadModel(model);

        return trainedMatcher;
    }

    /// <summary>
    /// Runs full training and compliance validation workflow.
    /// </summary>
    public async Task<TrainingResult> RunTrainingWorkflowAsync(
        string csvPath,
        Shop targetShop,
        int? validationSamples = null,
        bool compareWithAi = false,
        CancellationToken cancellationToken = default)
    {
        return await RunTrainingWorkflowAsync(
            csvPath,
            targetShop,
            validationSamples,
            compareWithAi,
            explainLevel: ExplainLevel.None,
            reportDir: null,
            runId: null,
            cancellationToken);
    }

    /// <summary>
    /// Runs full training and compliance validation workflow with explanation reports.
    /// </summary>
    public async Task<TrainingResult> RunTrainingWorkflowAsync(
        string csvPath,
        Shop targetShop,
        int? validationSamples,
        bool compareWithAi,
        ExplainLevel explainLevel,
        string? reportDir,
        string? runId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("=== Link Matcher Training Workflow ===");
        _logger.LogInformation("Target shop: {Shop}", targetShop);
        _logger.LogInformation("Training data: {Path}", csvPath);

        // Step 1: Load training data
        var trainingData = await _dataLoader.LoadFromCsvAsync(csvPath, cancellationToken);
        var stats = trainingData.GetStats();

        _logger.LogInformation("\n--- Training Data Statistics ---");
        _logger.LogInformation("Total mappings: {Total}", stats.TotalMappings);
        _logger.LogInformation("{Shop} mappings: {Count}", targetShop, stats.MappingsPerShop.GetValueOrDefault(targetShop));
        _logger.LogInformation("{Shop} unique slugs: {Count}", targetShop, stats.UniqueSlugsPerShop.GetValueOrDefault(targetShop));

        // Step 2: Train the model
        _logger.LogInformation("\n--- Training Model ---");
        var model = _trainer.Train(trainingData, targetShop);

        // Step 3: Create trained matcher
        var trainedMatcher = new TrainedLinkMatcher(
            LoggerFactory.Create(b => b.AddConsole()).CreateLogger<TrainedLinkMatcher>());
        trainedMatcher.LoadModel(model);

        // Step 4: Prepare for explanations
        var utcNow = DateTime.UtcNow;
        var actualRunId = runId ?? ExplanationReportWriter.GenerateRunId(csvPath, utcNow);
        var csvHash = ExplanationReportWriter.ComputeCsvHash(csvPath);

        var datasetInfo = new DatasetInfo
        {
            CsvPathRelative = Path.GetFileName(csvPath),
            CsvHash = csvHash,
            RowsUsed = validationSamples ?? stats.MappingsPerShop.GetValueOrDefault(targetShop),
            GeneratedAtUtc = utcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture),
            RunId = actualRunId
        };

        // Step 5: Run compliance validation on trained matcher with explanations
        _logger.LogInformation("\n--- Compliance Validation (Trained Matcher) ---");
        var (trainedReport, explanations) = await _validator.ValidateWithExplanationsAsync(
            trainedMatcher,
            trainingData,
            targetShop,
            validationSamples,
            datasetInfo,
            cancellationToken);

        PrintComplianceReport("Trained Matcher", trainedReport);

        // Step 6: Optionally compare with AI matcher
        ComplianceReport? aiReport = null;
        if (compareWithAi && _aiMatcher?.IsAvailable == true)
        {
            _logger.LogInformation("\n--- Compliance Validation (AI Matcher) ---");
            aiReport = await _validator.ValidateAsync(
                _aiMatcher,
                trainingData,
                targetShop,
                Math.Min(validationSamples ?? 50, 50), // Limit AI calls
                cancellationToken);

            PrintComplianceReport("AI Matcher", aiReport);
        }

        // Step 7: Analyze results
        _logger.LogInformation("\n--- Analysis ---");
        var analysis = _validator.AnalyzeResults(trainedReport);

        _logger.LogInformation("High-confidence errors: {Count}", analysis.HighConfidenceErrors);

        if (analysis.UnderrepresentedPatterns.Count > 0)
        {
            _logger.LogInformation("\nPatterns with most errors:");
            foreach (var pattern in analysis.UnderrepresentedPatterns.Take(5))
            {
                _logger.LogInformation("  {Pattern}: {Count} errors", pattern.Pattern, pattern.ErrorCount);
            }
        }

        if (analysis.RecommendedActions.Count > 0)
        {
            _logger.LogInformation("\nRecommendations:");
            foreach (var action in analysis.RecommendedActions)
            {
                _logger.LogInformation("  - {Action}", action);
            }
        }

        // Step 8: Write explanation reports
        if (explainLevel != ExplainLevel.None && explanations.Count > 0)
        {
            var baseDir = reportDir ?? "./reports/linkmatcher";
            var reportWriter = new ExplanationReportWriter(baseDir);

            _logger.LogInformation("\n--- Writing Explanation Reports ---");
            await reportWriter.WriteReportsAsync(
                targetShop.ToString(),
                actualRunId,
                explanations,
                explainLevel,
                cancellationToken);

            _logger.LogInformation("Reports written to: {Dir}",
                Path.Combine(baseDir, targetShop.ToString(), actualRunId));
        }

        return new TrainingResult
        {
            Model = model,
            TrainedMatcher = trainedMatcher,
            TrainingDataStats = stats,
            TrainedMatcherReport = trainedReport,
            AiMatcherReport = aiReport,
            Analysis = analysis,
            Explanations = explanations,
            RunId = actualRunId
        };
    }

    /// <summary>
    /// Runs compliance validation only (without training).
    /// </summary>
    public async Task<ComplianceReport> RunComplianceValidationAsync(
        ILinkMatcher matcher,
        string csvPath,
        Shop targetShop,
        int? maxSamples = null,
        CancellationToken cancellationToken = default)
    {
        var trainingData = await _dataLoader.LoadFromCsvAsync(csvPath, cancellationToken);

        return await _validator.ValidateAsync(
            matcher,
            trainingData,
            targetShop,
            maxSamples,
            cancellationToken);
    }

    /// <summary>
    /// Prints sample incorrect predictions for review.
    /// </summary>
    public void PrintIncorrectPredictions(ComplianceReport report, int maxSamples = 10)
    {
        var incorrect = report.GetIncorrectResults().Take(maxSamples).ToList();

        if (incorrect.Count == 0)
        {
            _logger.LogInformation("No incorrect predictions to review.");
            return;
        }

        _logger.LogInformation("\n--- Sample Incorrect Predictions ---");
        foreach (var result in incorrect)
        {
            _logger.LogInformation("\nProduct: {Name}", result.Mapping.SourceProductName);
            _logger.LogInformation("  Expected: {Expected}", result.ExpectedUrl);
            _logger.LogInformation("  Predicted: {Predicted}", result.PredictedUrl);
            _logger.LogInformation("  Confidence: {Score:F1}", result.ConfidenceScore);
            _logger.LogInformation("  Method: {Method}", result.MatchMethod);
        }
    }

    /// <summary>
    /// Prints sample no-match cases for review.
    /// </summary>
    public void PrintNoMatchCases(ComplianceReport report, int maxSamples = 10)
    {
        var noMatch = report.GetNoMatchResults().Take(maxSamples).ToList();

        if (noMatch.Count == 0)
        {
            _logger.LogInformation("No unmatched cases to review.");
            return;
        }

        _logger.LogInformation("\n--- Sample No-Match Cases ---");
        foreach (var result in noMatch)
        {
            _logger.LogInformation("\nProduct: {Name}", result.Mapping.SourceProductName);
            _logger.LogInformation("  Brand: {Brand}", result.Mapping.Brand);
            _logger.LogInformation("  Expected: {Expected}", result.ExpectedUrl);
        }
    }

    private void PrintComplianceReport(string matcherName, ComplianceReport report)
    {
        _logger.LogInformation("\n{Matcher} Results:", matcherName);
        _logger.LogInformation("  Total samples: {Total}", report.TotalSamples);
        _logger.LogInformation("  Correct: {Correct} ({Pct:P1})", report.CorrectMatches, report.Accuracy);
        _logger.LogInformation("  Incorrect: {Incorrect}", report.IncorrectMatches);
        _logger.LogInformation("  No match: {NoMatch}", report.NoMatches);
        _logger.LogInformation("  Errors: {Errors}", report.Errors);
        _logger.LogInformation("  Precision: {Precision:P1}", report.Precision);
        _logger.LogInformation("  Recall: {Recall:P1}", report.Recall);
    }
}

/// <summary>
/// Result of the training workflow.
/// </summary>
public sealed record TrainingResult
{
    public required TrainedLinkModel Model { get; init; }
    public required TrainedLinkMatcher TrainedMatcher { get; init; }
    public required TrainingDataStats TrainingDataStats { get; init; }
    public required ComplianceReport TrainedMatcherReport { get; init; }
    public ComplianceReport? AiMatcherReport { get; init; }
    public required ComplianceAnalysis Analysis { get; init; }

    /// <summary>
    /// Match explanations for all validated items.
    /// </summary>
    public IReadOnlyList<MatchExplanation> Explanations { get; init; } = [];

    /// <summary>
    /// Run ID used for this training run.
    /// </summary>
    public string? RunId { get; init; }
}
