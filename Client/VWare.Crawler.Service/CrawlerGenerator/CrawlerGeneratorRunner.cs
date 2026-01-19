using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace VWare.Crawler.Service.CrawlerGenerator;

/// <summary>
/// Orchestrates the crawler generation process:
/// 1. Record HAR from product page
/// 2. Parse and analyze HAR file
/// 3. Use AI to determine crawl method and extraction patterns
/// 4. Generate crawler code based on analysis
/// </summary>
public sealed class CrawlerGeneratorRunner
{
    private readonly HarRecorder _harRecorder;
    private readonly HarParser _harParser;
    private readonly IHarAnalyzer _harAnalyzer;
    private readonly CrawlerCodeGenerator _codeGenerator;
    private readonly CrawlerGeneratorOptions _options;
    private readonly ILogger<CrawlerGeneratorRunner> _logger;

    public CrawlerGeneratorRunner(
        HarRecorder harRecorder,
        HarParser harParser,
        IHarAnalyzer harAnalyzer,
        CrawlerCodeGenerator codeGenerator,
        IOptions<CrawlerGeneratorOptions> options,
        ILogger<CrawlerGeneratorRunner> logger)
    {
        _harRecorder = harRecorder;
        _harParser = harParser;
        _harAnalyzer = harAnalyzer;
        _codeGenerator = codeGenerator;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Records HTTP traffic from a URL and analyzes it with AI.
    /// </summary>
    public async Task<CrawlerGeneratorResult> RecordAndAnalyzeAsync(
        string shopName,
        string productUrl,
        CancellationToken cancellationToken = default)
    {
        var result = new CrawlerGeneratorResult
        {
            ShopName = shopName,
            ProductUrl = productUrl,
            StartedAt = DateTime.UtcNow
        };

        try
        {
            _logger.LogInformation("=== Crawler Generator: Recording Phase ===");
            _logger.LogInformation("Shop: {Shop}", shopName);
            _logger.LogInformation("URL: {Url}", productUrl);

            // Step 1: Record HAR
            var recordingResult = await _harRecorder.RecordAsync(productUrl, shopName, cancellationToken);
            result.RecordingResult = recordingResult;

            if (!recordingResult.Success)
            {
                result.Error = $"HAR recording failed: {recordingResult.Error}";
                _logger.LogError("Recording failed: {Error}", recordingResult.Error);
                return result;
            }

            _logger.LogInformation("Recording completed: {Path}", recordingResult.HarPath);

            // Step 2: Parse HAR file
            string? htmlContent = null;
            if (!string.IsNullOrEmpty(recordingResult.HarPath))
            {
                result.AnalysisData = _harParser.ParseHarFile(recordingResult.HarPath);
                LogAnalysisSummary(result.AnalysisData);

                // Load HTML content for AI analysis
                if (!string.IsNullOrEmpty(recordingResult.HtmlPath) && File.Exists(recordingResult.HtmlPath))
                {
                    htmlContent = await File.ReadAllTextAsync(recordingResult.HtmlPath, cancellationToken);
                }
            }

            // Step 3: AI Analysis
            if (_harAnalyzer.IsAvailable && result.AnalysisData != null)
            {
                _logger.LogInformation("=== Crawler Generator: AI Analysis Phase ===");
                result.AiAnalysis = await _harAnalyzer.AnalyzeAsync(
                    result.AnalysisData,
                    htmlContent,
                    shopName,
                    cancellationToken);

                LogAiAnalysisSummary(result.AiAnalysis);
            }
            else if (!_harAnalyzer.IsAvailable)
            {
                _logger.LogWarning("AI analysis skipped - Claude API not configured");
            }

            // Save analysis summary
            await SaveAnalysisSummaryAsync(result, cancellationToken);

            result.Success = true;
            result.CompletedAt = DateTime.UtcNow;

            _logger.LogInformation("=== Crawler Generator Complete ===");
            _logger.LogInformation("HAR: {HarPath}", recordingResult.HarPath);
            _logger.LogInformation("Screenshot: {ScreenshotPath}", recordingResult.ScreenshotPath);
            _logger.LogInformation("HTML: {HtmlPath}", recordingResult.HtmlPath);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Crawler generation failed for {Shop}", shopName);
            result.Error = ex.Message;
            result.CompletedAt = DateTime.UtcNow;
            return result;
        }
    }

    /// <summary>
    /// Analyzes an existing HAR file with AI.
    /// </summary>
    public async Task<CrawlerGeneratorResult> AnalyzeHarFileAsync(
        string shopName,
        string harPath,
        CancellationToken cancellationToken = default)
    {
        var result = new CrawlerGeneratorResult
        {
            ShopName = shopName,
            StartedAt = DateTime.UtcNow
        };

        try
        {
            _logger.LogInformation("=== Crawler Generator: Analysis Phase ===");
            _logger.LogInformation("Shop: {Shop}", shopName);
            _logger.LogInformation("HAR: {Path}", harPath);

            // Parse HAR file
            result.AnalysisData = _harParser.ParseHarFile(harPath);
            LogAnalysisSummary(result.AnalysisData);

            // Try to load HTML file if it exists
            string? htmlContent = null;
            var htmlPath = Path.ChangeExtension(harPath, ".html");
            if (File.Exists(htmlPath))
            {
                htmlContent = await File.ReadAllTextAsync(htmlPath, cancellationToken);
            }

            // AI Analysis
            if (_harAnalyzer.IsAvailable)
            {
                _logger.LogInformation("=== Crawler Generator: AI Analysis Phase ===");
                result.AiAnalysis = await _harAnalyzer.AnalyzeAsync(
                    result.AnalysisData,
                    htmlContent,
                    shopName,
                    cancellationToken);

                LogAiAnalysisSummary(result.AiAnalysis);
            }
            else
            {
                _logger.LogWarning("AI analysis skipped - Claude API not configured");
            }

            result.Success = true;
            result.CompletedAt = DateTime.UtcNow;

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "HAR analysis failed for {Path}", harPath);
            result.Error = ex.Message;
            result.CompletedAt = DateTime.UtcNow;
            return result;
        }
    }

    /// <summary>
    /// Generates crawler code from analysis results.
    /// </summary>
    public async Task<CrawlerCodeGenerationResult> GenerateCodeAsync(
        CrawlerGeneratorResult analysisResult,
        string? outputDirectory = null,
        CancellationToken cancellationToken = default)
    {
        if (analysisResult.AiAnalysis == null || !analysisResult.AiAnalysis.Success)
        {
            // Create a default analysis for code generation without AI
            var defaultAnalysis = new CrawlerAnalysisResult
            {
                Success = true,
                RecommendedMethod = analysisResult.AnalysisData?.ProductApiCandidates.Count > 0
                    ? RecommendedCrawlMethod.Api
                    : RecommendedCrawlMethod.HtmlAgilityPack,
                Confidence = 5.0,
                Reasoning = "Generated without AI analysis - using default patterns",
                ProductStructure = new ProductDataStructure
                {
                    Currency = "IRT",
                    UsesPersianDigits = true,
                    NeedsPriceDivision = true,
                    PriceDivisor = 10
                }
            };

            _logger.LogWarning("AI analysis not available - using default code generation patterns");
            analysisResult.AiAnalysis = defaultAnalysis;
        }

        _logger.LogInformation("=== Crawler Generator: Code Generation Phase ===");
        _logger.LogInformation("Generating code for {Shop} using {Method} method",
            analysisResult.ShopName, analysisResult.AiAnalysis.RecommendedMethod);

        var codeResult = _codeGenerator.Generate(analysisResult.AiAnalysis, analysisResult.ShopName);

        if (codeResult.Success)
        {
            // Determine output directory
            var codeOutputDir = outputDirectory
                ?? Path.Combine(_options.HarOutputDirectory, analysisResult.ShopName, "generated");

            // Save generated files
            var saved = await _codeGenerator.SaveToFilesAsync(codeResult, codeOutputDir, cancellationToken);

            if (saved)
            {
                _logger.LogInformation("=== Code Generation Complete ===");
                _logger.LogInformation("Parser: {Path}", Path.Combine(codeOutputDir, codeResult.ParserFileName));
                _logger.LogInformation("Tests: {Path}", Path.Combine(codeOutputDir, codeResult.TestFileName));
            }
        }
        else
        {
            _logger.LogError("Code generation failed: {Error}", codeResult.Error);
        }

        analysisResult.CodeGeneration = codeResult;
        return codeResult;
    }

    /// <summary>
    /// Full pipeline: Record, Analyze, and Generate code.
    /// </summary>
    public async Task<CrawlerGeneratorResult> RecordAnalyzeAndGenerateAsync(
        string shopName,
        string productUrl,
        bool generateCode = true,
        CancellationToken cancellationToken = default)
    {
        // Run recording and analysis
        var result = await RecordAndAnalyzeAsync(shopName, productUrl, cancellationToken);

        if (!result.Success)
        {
            return result;
        }

        // Generate code if requested
        if (generateCode)
        {
            await GenerateCodeAsync(result, cancellationToken: cancellationToken);
        }

        return result;
    }

    /// <summary>
    /// Analyzes an existing fixture file (HTML/TXT) from VWare.Crawler.Lab/Fixtures.
    /// </summary>
    public async Task<CrawlerGeneratorResult> AnalyzeFixtureFileAsync(
        string shopName,
        string fixturePath,
        CancellationToken cancellationToken = default)
    {
        var result = new CrawlerGeneratorResult
        {
            ShopName = shopName,
            StartedAt = DateTime.UtcNow
        };

        try
        {
            _logger.LogInformation("=== Crawler Generator: Fixture Analysis ===");
            _logger.LogInformation("Shop: {Shop}", shopName);
            _logger.LogInformation("Fixture: {Path}", fixturePath);

            if (!File.Exists(fixturePath))
            {
                result.Error = $"Fixture file not found: {fixturePath}";
                _logger.LogError("Fixture file not found: {Path}", fixturePath);
                return result;
            }

            // Read and extract HTML content from fixture
            var rawContent = await File.ReadAllTextAsync(fixturePath, cancellationToken);
            var htmlContent = VWare.Crawler.Service.Sources.FixtureContentReader.ExtractHtml(rawContent);
            var url = VWare.Crawler.Service.Sources.FixtureContentReader.TryExtractUrl(rawContent)
                ?? $"https://{shopName.ToLowerInvariant()}.ir/product/fixture";

            result.ProductUrl = url;

            _logger.LogInformation("Extracted HTML: {Length} characters", htmlContent.Length);
            _logger.LogInformation("Detected URL: {Url}", url);

            // Create synthetic HAR analysis data from fixture
            result.AnalysisData = CreateSyntheticHarData(htmlContent, url);
            LogAnalysisSummary(result.AnalysisData);

            // AI Analysis
            if (_harAnalyzer.IsAvailable)
            {
                _logger.LogInformation("=== Crawler Generator: AI Analysis Phase ===");
                result.AiAnalysis = await _harAnalyzer.AnalyzeAsync(
                    result.AnalysisData,
                    htmlContent,
                    shopName,
                    cancellationToken);

                LogAiAnalysisSummary(result.AiAnalysis);
            }
            else
            {
                _logger.LogWarning("AI analysis skipped - Claude API not configured");
                // Create a heuristic-based analysis
                result.AiAnalysis = CreateHeuristicAnalysis(htmlContent, shopName);
                LogAiAnalysisSummary(result.AiAnalysis);
            }

            result.Success = true;
            result.CompletedAt = DateTime.UtcNow;

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fixture analysis failed for {Path}", fixturePath);
            result.Error = ex.Message;
            result.CompletedAt = DateTime.UtcNow;
            return result;
        }
    }

    /// <summary>
    /// Optimizes an existing crawler by analyzing multiple fixtures from the Fixtures folder.
    /// </summary>
    public async Task<CrawlerOptimizationResult> OptimizeExistingCrawlerAsync(
        string shopName,
        string fixturesBasePath,
        CancellationToken cancellationToken = default)
    {
        var result = new CrawlerOptimizationResult
        {
            ShopName = shopName,
            StartedAt = DateTime.UtcNow
        };

        try
        {
            _logger.LogInformation("=== Crawler Optimization: {Shop} ===", shopName);

            // Find the shop's fixtures folder
            var shopFixturesPath = FindShopFixturesFolder(fixturesBasePath, shopName);
            if (shopFixturesPath == null)
            {
                result.Error = $"No fixtures folder found for shop: {shopName}";
                _logger.LogError("No fixtures folder found for {Shop} in {Path}", shopName, fixturesBasePath);
                return result;
            }

            _logger.LogInformation("Fixtures folder: {Path}", shopFixturesPath);

            // Find all fixture files
            var fixtureFiles = Directory.GetFiles(shopFixturesPath, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".htm", StringComparison.OrdinalIgnoreCase))
                .Take(10) // Limit to 10 files for performance
                .ToList();

            _logger.LogInformation("Found {Count} fixture files", fixtureFiles.Count);

            if (fixtureFiles.Count == 0)
            {
                result.Error = "No fixture files found in shop folder";
                return result;
            }

            // Analyze each fixture
            var analyses = new List<CrawlerGeneratorResult>();
            foreach (var file in fixtureFiles)
            {
                _logger.LogInformation("Analyzing: {File}", Path.GetFileName(file));
                var analysis = await AnalyzeFixtureFileAsync(shopName, file, cancellationToken);
                if (analysis.Success)
                {
                    analyses.Add(analysis);
                }
            }

            result.AnalyzedFixtures = analyses;
            result.TotalFixtures = fixtureFiles.Count;
            result.SuccessfulAnalyses = analyses.Count;

            // Generate optimization suggestions
            result.Suggestions = GenerateOptimizationSuggestions(analyses, shopName);

            // Try to find existing parser
            result.ExistingParserPath = FindExistingParser(shopName);

            result.Success = true;
            result.CompletedAt = DateTime.UtcNow;

            _logger.LogInformation("=== Optimization Analysis Complete ===");
            _logger.LogInformation("Analyzed: {Count}/{Total} fixtures", result.SuccessfulAnalyses, result.TotalFixtures);
            _logger.LogInformation("Suggestions: {Count}", result.Suggestions.Count);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Optimization failed for {Shop}", shopName);
            result.Error = ex.Message;
            result.CompletedAt = DateTime.UtcNow;
            return result;
        }
    }

    private string? FindShopFixturesFolder(string basePath, string shopName)
    {
        if (!Directory.Exists(basePath))
            return null;

        // Try exact match first
        var exactPath = Path.Combine(basePath, shopName);
        if (Directory.Exists(exactPath))
            return exactPath;

        // Try case-insensitive match
        var directories = Directory.GetDirectories(basePath);
        foreach (var dir in directories)
        {
            var dirName = Path.GetFileName(dir);
            if (dirName.Equals(shopName, StringComparison.OrdinalIgnoreCase) ||
                dirName.Replace(" ", "").Replace("-", "").Equals(shopName, StringComparison.OrdinalIgnoreCase))
            {
                return dir;
            }
        }

        // Try partial match
        foreach (var dir in directories)
        {
            var dirName = Path.GetFileName(dir);
            if (dirName.Contains(shopName, StringComparison.OrdinalIgnoreCase))
            {
                return dir;
            }
        }

        return null;
    }

    private string? FindExistingParser(string shopName)
    {
        var parsersPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "Shops", "Parsers"));

        if (!Directory.Exists(parsersPath))
            return null;

        var parserFiles = Directory.GetFiles(parsersPath, $"*{shopName}*Parser.cs", SearchOption.TopDirectoryOnly);
        return parserFiles.FirstOrDefault();
    }

    private HarAnalysisData CreateSyntheticHarData(string htmlContent, string url)
    {
        var entry = new ParsedHarEntry
        {
            Url = url,
            Method = "GET",
            StatusCode = 200,
            ContentType = "text/html",
            ContentSize = htmlContent.Length,
            ResponseBody = htmlContent,
            Category = EntryCategory.Html
        };

        var data = new HarAnalysisData();
        data.Entries.Add(entry);
        data.MainDocument = entry;
        data.HtmlRequests.Add(entry);
        data.ProductApiCandidates = DetectEmbeddedApis(htmlContent);

        return data;
    }

    private List<ParsedHarEntry> DetectEmbeddedApis(string htmlContent)
    {
        var apis = new List<ParsedHarEntry>();

        // Check for __NEXT_DATA__ (NextJS)
        if (htmlContent.Contains("__NEXT_DATA__", StringComparison.OrdinalIgnoreCase))
        {
            apis.Add(new ParsedHarEntry
            {
                Url = "embedded://nextdata",
                Method = "EMBEDDED",
                ContentType = "application/json",
                Category = EntryCategory.Api
            });
        }

        // Check for window.__INITIAL_STATE__
        if (htmlContent.Contains("__INITIAL_STATE__", StringComparison.OrdinalIgnoreCase) ||
            htmlContent.Contains("__PRELOADED_STATE__", StringComparison.OrdinalIgnoreCase))
        {
            apis.Add(new ParsedHarEntry
            {
                Url = "embedded://initialstate",
                Method = "EMBEDDED",
                ContentType = "application/json",
                Category = EntryCategory.Api
            });
        }

        return apis;
    }

    private CrawlerAnalysisResult CreateHeuristicAnalysis(string htmlContent, string shopName)
    {
        var result = new CrawlerAnalysisResult
        {
            Success = true,
            Confidence = 6.0,
            Reasoning = "Heuristic analysis (Claude AI not available)"
        };

        // Detect embedded JSON (NextJS, etc.)
        var hasNextData = htmlContent.Contains("__NEXT_DATA__", StringComparison.OrdinalIgnoreCase);
        var hasInitialState = htmlContent.Contains("__INITIAL_STATE__", StringComparison.OrdinalIgnoreCase) ||
                             htmlContent.Contains("__PRELOADED_STATE__", StringComparison.OrdinalIgnoreCase);

        if (hasNextData || hasInitialState)
        {
            result.RecommendedMethod = RecommendedCrawlMethod.JsonInHtml;
            result.Reasoning = hasNextData
                ? "Detected __NEXT_DATA__ - NextJS app with embedded JSON"
                : "Detected __INITIAL_STATE__ - SPA with embedded state";
            result.Confidence = 8.0;
        }
        else
        {
            result.RecommendedMethod = RecommendedCrawlMethod.HtmlAgilityPack;
            result.Reasoning = "Standard HTML page - use DOM parsing";
        }

        // Detect Persian content
        var hasPersianDigits = htmlContent.Any(c => c >= '\u06F0' && c <= '\u06F9');
        var hasPersianText = htmlContent.Contains("تومان") || htmlContent.Contains("ریال");

        result.ProductStructure = new ProductDataStructure
        {
            Currency = hasPersianText ? "IRT" : "USD",
            UsesPersianDigits = hasPersianDigits,
            NeedsPriceDivision = hasPersianText, // Iranian sites often need /10 for Rial to Toman
            PriceDivisor = 10
        };

        // Detect common selectors
        result.HtmlExtraction = new HtmlExtractionInfo
        {
            PriceSelectors = DetectPriceSelectors(htmlContent),
            StockSelectors = DetectStockSelectors(htmlContent),
            TitleSelectors = new List<string> { "h1", ".product-title", "[itemprop='name']" }
        };

        return result;
    }

    private List<string> DetectPriceSelectors(string html)
    {
        var selectors = new List<string>();

        if (html.Contains("data-price", StringComparison.OrdinalIgnoreCase))
            selectors.Add("[data-price]");
        if (html.Contains("class=\"price", StringComparison.OrdinalIgnoreCase) ||
            html.Contains("class='price", StringComparison.OrdinalIgnoreCase))
            selectors.Add(".price");
        if (html.Contains("itemprop=\"price", StringComparison.OrdinalIgnoreCase))
            selectors.Add("[itemprop='price']");
        if (html.Contains("تومان", StringComparison.OrdinalIgnoreCase))
            selectors.Add(".product-price");

        if (selectors.Count == 0)
            selectors.AddRange(new[] { ".price", "[data-price]", ".product-price" });

        return selectors;
    }

    private List<string> DetectStockSelectors(string html)
    {
        var selectors = new List<string>();

        if (html.Contains("data-stock", StringComparison.OrdinalIgnoreCase))
            selectors.Add("[data-stock]");
        if (html.Contains("class=\"stock", StringComparison.OrdinalIgnoreCase))
            selectors.Add(".stock");
        if (html.Contains("ناموجود", StringComparison.OrdinalIgnoreCase) ||
            html.Contains("موجود", StringComparison.OrdinalIgnoreCase))
            selectors.Add(".availability");
        if (html.Contains("add-to-cart", StringComparison.OrdinalIgnoreCase))
            selectors.Add(".add-to-cart");

        if (selectors.Count == 0)
            selectors.AddRange(new[] { ".stock", ".availability", "[data-stock]" });

        return selectors;
    }

    private List<OptimizationSuggestion> GenerateOptimizationSuggestions(
        List<CrawlerGeneratorResult> analyses,
        string shopName)
    {
        var suggestions = new List<OptimizationSuggestion>();

        if (analyses.Count == 0)
            return suggestions;

        // Aggregate method recommendations
        var methodCounts = analyses
            .Where(a => a.AiAnalysis != null)
            .GroupBy(a => a.AiAnalysis!.RecommendedMethod)
            .ToDictionary(g => g.Key, g => g.Count());

        if (methodCounts.Count > 0)
        {
            var bestMethod = methodCounts.OrderByDescending(kv => kv.Value).First();
            suggestions.Add(new OptimizationSuggestion
            {
                Type = SuggestionType.CrawlMethod,
                Priority = SuggestionPriority.High,
                Title = $"Use {bestMethod.Key} for crawling",
                Description = $"Based on {bestMethod.Value}/{analyses.Count} fixtures, {bestMethod.Key} is recommended.",
                CodeSnippet = bestMethod.Key switch
                {
                    RecommendedCrawlMethod.JsonInHtml => "// Extract __NEXT_DATA__ or __INITIAL_STATE__ JSON",
                    RecommendedCrawlMethod.Api => "// Use HTTP client to call product API directly",
                    _ => "// Use HtmlAgilityPack for DOM parsing"
                }
            });
        }

        // Check for Persian digits handling
        var usesPersian = analyses.Any(a => a.AiAnalysis?.ProductStructure?.UsesPersianDigits == true);
        if (usesPersian)
        {
            suggestions.Add(new OptimizationSuggestion
            {
                Type = SuggestionType.DataProcessing,
                Priority = SuggestionPriority.Medium,
                Title = "Handle Persian/Arabic digits",
                Description = "Fixtures contain Persian numerals (۰-۹). Ensure price parsing converts them.",
                CodeSnippet = @"// Convert Persian digits to ASCII
private static string ConvertPersianDigits(string input)
{
    var result = new char[input.Length];
    for (int i = 0; i < input.Length; i++)
    {
        var c = input[i];
        result[i] = c switch
        {
            >= '\u06F0' and <= '\u06F9' => (char)(c - '\u06F0' + '0'),
            >= '\u0660' and <= '\u0669' => (char)(c - '\u0660' + '0'),
            _ => c
        };
    }
    return new string(result);
}"
            });
        }

        // Aggregate selectors from all analyses
        var allPriceSelectors = analyses
            .Where(a => a.AiAnalysis?.HtmlExtraction?.PriceSelectors != null)
            .SelectMany(a => a.AiAnalysis!.HtmlExtraction!.PriceSelectors)
            .GroupBy(s => s)
            .OrderByDescending(g => g.Count())
            .Take(3)
            .Select(g => g.Key)
            .ToList();

        if (allPriceSelectors.Count > 0)
        {
            suggestions.Add(new OptimizationSuggestion
            {
                Type = SuggestionType.Selector,
                Priority = SuggestionPriority.Medium,
                Title = "Recommended price selectors",
                Description = $"Most common price selectors across fixtures: {string.Join(", ", allPriceSelectors)}",
                CodeSnippet = $@"private static readonly string[] PriceSelectors = new[]
{{
    {string.Join(",\n    ", allPriceSelectors.Select(s => $"\"{s}\""))}
}};"
            });
        }

        return suggestions;
    }

    private void LogAnalysisSummary(HarAnalysisData analysis)
    {
        _logger.LogInformation("=== HAR Analysis Summary ===");
        _logger.LogInformation("Total entries: {Count}", analysis.Entries.Count);
        _logger.LogInformation("API requests: {Count}", analysis.ApiRequests.Count);
        _logger.LogInformation("HTML requests: {Count}", analysis.HtmlRequests.Count);
        _logger.LogInformation("Static resources: {Count}", analysis.StaticResources.Count);

        if (analysis.MainDocument != null)
        {
            _logger.LogInformation("Main document: {Url} ({Status})",
                analysis.MainDocument.Url,
                analysis.MainDocument.StatusCode);
        }

        if (analysis.ProductApiCandidates.Count > 0)
        {
            _logger.LogInformation("=== Potential Product API Endpoints ===");
            foreach (var api in analysis.ProductApiCandidates.Take(5))
            {
                _logger.LogInformation("  {Method} {Url}", api.Method, api.Url);
                _logger.LogInformation("    Content-Type: {ContentType}, Size: {Size} bytes",
                    api.ContentType, api.ContentSize);
            }
        }
        else
        {
            _logger.LogInformation("No product API endpoints detected - likely HTML-based crawling needed");
        }

        // Log unique hosts
        var hosts = analysis.Entries
            .Select(e => e.Host)
            .Where(h => !string.IsNullOrEmpty(h))
            .Distinct()
            .ToList();

        _logger.LogInformation("=== Unique Hosts ({Count}) ===", hosts.Count);
        foreach (var host in hosts.Take(10))
        {
            var count = analysis.Entries.Count(e => e.Host == host);
            _logger.LogInformation("  {Host}: {Count} requests", host, count);
        }
    }

    private void LogAiAnalysisSummary(CrawlerAnalysisResult analysis)
    {
        if (!analysis.Success)
        {
            _logger.LogWarning("AI analysis failed: {Error}", analysis.Error);
            return;
        }

        _logger.LogInformation("=== AI Analysis Results ===");
        _logger.LogInformation("Recommended Method: {Method}", analysis.RecommendedMethod);
        _logger.LogInformation("Confidence: {Confidence:F1}/10", analysis.Confidence);
        _logger.LogInformation("Requires JavaScript: {RequiresJs}", analysis.RequiresJavaScript);

        if (!string.IsNullOrEmpty(analysis.Reasoning))
        {
            _logger.LogInformation("Reasoning: {Reasoning}", analysis.Reasoning);
        }

        if (!string.IsNullOrEmpty(analysis.AntiBotNotes))
        {
            _logger.LogWarning("Anti-Bot Notes: {Notes}", analysis.AntiBotNotes);
        }

        if (analysis.ApiEndpoint != null)
        {
            _logger.LogInformation("=== API Endpoint ===");
            _logger.LogInformation("  Pattern: {Pattern}", analysis.ApiEndpoint.EndpointPattern);
            _logger.LogInformation("  Method: {Method}", analysis.ApiEndpoint.Method);
            if (analysis.ApiEndpoint.RequiresAuth)
            {
                _logger.LogInformation("  Auth: {AuthType}", analysis.ApiEndpoint.AuthType);
            }
        }

        if (analysis.HtmlExtraction != null)
        {
            _logger.LogInformation("=== HTML Extraction ===");
            if (analysis.HtmlExtraction.PriceSelectors.Count > 0)
            {
                _logger.LogInformation("  Price Selectors: {Selectors}",
                    string.Join(", ", analysis.HtmlExtraction.PriceSelectors));
            }
            if (analysis.HtmlExtraction.StockSelectors.Count > 0)
            {
                _logger.LogInformation("  Stock Selectors: {Selectors}",
                    string.Join(", ", analysis.HtmlExtraction.StockSelectors));
            }
            _logger.LogInformation("  Variant Structure: {Structure}",
                analysis.HtmlExtraction.VariantStructure);
        }

        if (analysis.ProductStructure != null)
        {
            _logger.LogInformation("=== Product Structure ===");
            _logger.LogInformation("  Has Variants: {HasVariants}", analysis.ProductStructure.HasVariants);
            if (analysis.ProductStructure.VariantTypes.Count > 0)
            {
                _logger.LogInformation("  Variant Types: {Types}",
                    string.Join(", ", analysis.ProductStructure.VariantTypes));
            }
            _logger.LogInformation("  Currency: {Currency}", analysis.ProductStructure.Currency);
            _logger.LogInformation("  Persian Digits: {UsesPersian}", analysis.ProductStructure.UsesPersianDigits);
            if (analysis.ProductStructure.NeedsPriceDivision)
            {
                _logger.LogInformation("  Price Divisor: {Divisor}", analysis.ProductStructure.PriceDivisor);
            }
        }
    }

    private async Task SaveAnalysisSummaryAsync(CrawlerGeneratorResult result, CancellationToken cancellationToken)
    {
        var harPath = result.RecordingResult?.HarPath;
        if (string.IsNullOrEmpty(harPath))
            return;

        var summaryPath = Path.ChangeExtension(harPath, ".analysis.json");

        var summary = new
        {
            result.ShopName,
            result.ProductUrl,
            RecordedAt = result.RecordingResult?.StartedAt,
            Duration = result.RecordingResult?.Duration.TotalSeconds,
            HttpStatus = result.RecordingResult?.HttpStatus,
            PageTitle = result.RecordingResult?.PageTitle,
            RequestCount = result.RecordingResult?.RequestCount,
            ResponseCount = result.RecordingResult?.ResponseCount,
            TotalEntries = result.AnalysisData?.Entries.Count,
            ApiRequests = result.AnalysisData?.ApiRequests.Count,
            HtmlRequests = result.AnalysisData?.HtmlRequests.Count,
            StaticResources = result.AnalysisData?.StaticResources.Count,
            ProductApiCandidates = result.AnalysisData?.ProductApiCandidates
                .Select(e => new
                {
                    e.Method,
                    e.Url,
                    e.ContentType,
                    e.ContentSize,
                    e.StatusCode
                })
                .ToList(),
            MainDocument = result.AnalysisData?.MainDocument != null
                ? new
                {
                    result.AnalysisData.MainDocument.Url,
                    result.AnalysisData.MainDocument.StatusCode,
                    result.AnalysisData.MainDocument.ContentSize
                }
                : null,
            AiAnalysis = result.AiAnalysis != null
                ? new
                {
                    result.AiAnalysis.Success,
                    RecommendedMethod = result.AiAnalysis.RecommendedMethod.ToString(),
                    result.AiAnalysis.Confidence,
                    result.AiAnalysis.Reasoning,
                    result.AiAnalysis.RequiresJavaScript,
                    result.AiAnalysis.AntiBotNotes,
                    result.AiAnalysis.RequiredHeaders,
                    ApiEndpoint = result.AiAnalysis.ApiEndpoint != null
                        ? new
                        {
                            result.AiAnalysis.ApiEndpoint.EndpointPattern,
                            result.AiAnalysis.ApiEndpoint.Method,
                            result.AiAnalysis.ApiEndpoint.ExampleUrl,
                            result.AiAnalysis.ApiEndpoint.RequiresAuth
                        }
                        : null,
                    HtmlExtraction = result.AiAnalysis.HtmlExtraction != null
                        ? new
                        {
                            result.AiAnalysis.HtmlExtraction.PriceSelectors,
                            result.AiAnalysis.HtmlExtraction.StockSelectors,
                            result.AiAnalysis.HtmlExtraction.TitleSelectors,
                            VariantStructure = result.AiAnalysis.HtmlExtraction.VariantStructure.ToString()
                        }
                        : null,
                    ProductStructure = result.AiAnalysis.ProductStructure
                }
                : null
        };

        var json = JsonSerializer.Serialize(summary, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        await File.WriteAllTextAsync(summaryPath, json, cancellationToken);
        _logger.LogInformation("Analysis summary saved to: {Path}", summaryPath);
    }
}

/// <summary>
/// Result of crawler generation process.
/// </summary>
public sealed class CrawlerGeneratorResult
{
    public string ShopName { get; set; } = string.Empty;
    public string? ProductUrl { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }
    public HarRecordingResult? RecordingResult { get; set; }
    public HarAnalysisData? AnalysisData { get; set; }
    public CrawlerAnalysisResult? AiAnalysis { get; set; }
    public CrawlerCodeGenerationResult? CodeGeneration { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime CompletedAt { get; set; }
    public TimeSpan Duration => CompletedAt - StartedAt;
}

/// <summary>
/// Result of crawler optimization analysis.
/// </summary>
public sealed class CrawlerOptimizationResult
{
    public string ShopName { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? Error { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime CompletedAt { get; set; }
    public TimeSpan Duration => CompletedAt - StartedAt;

    public int TotalFixtures { get; set; }
    public int SuccessfulAnalyses { get; set; }
    public List<CrawlerGeneratorResult> AnalyzedFixtures { get; set; } = new();
    public List<OptimizationSuggestion> Suggestions { get; set; } = new();
    public string? ExistingParserPath { get; set; }
}

/// <summary>
/// A suggestion for optimizing a crawler.
/// </summary>
public sealed class OptimizationSuggestion
{
    public SuggestionType Type { get; set; }
    public SuggestionPriority Priority { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? CodeSnippet { get; set; }
}

public enum SuggestionType
{
    CrawlMethod,
    Selector,
    DataProcessing,
    ErrorHandling,
    Performance
}

public enum SuggestionPriority
{
    Low,
    Medium,
    High,
    Critical
}
