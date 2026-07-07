using Domains.Enums;
using Domains.Models.Calculator;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Core.AI;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Sources;

namespace VWare.Crawler.Service.Execution;

/// <summary>
/// Automatically finds and fills missing supplier links using AI-powered product matching.
/// Marks bot-filled links with "byBot" in the color column for manual review.
/// </summary>
public sealed class LinkFillerRunner
{
    private readonly GoogleSheetRobotDataModelReader _robotDataReader;
    private readonly GoogleSheetsHelper _sheetsHelper;
    private readonly ILinkMatcher _linkMatcher;
    private readonly SettingsModel _settings;
    private readonly ILogger<LinkFillerRunner> _logger;
    private readonly IMatchValidator? _matchValidator;
    private readonly MatchValidationOptions _validationOptions;

    private const string BotMarker = "byBot";

    public LinkFillerRunner(
        GoogleSheetRobotDataModelReader robotDataReader,
        GoogleSheetsHelper sheetsHelper,
        ILinkMatcher linkMatcher,
        IOptions<SettingsModel> settings,
        ILogger<LinkFillerRunner> logger,
        IMatchValidator? matchValidator = null,
        IOptions<MatchValidationOptions>? validationOptions = null)
    {
        _robotDataReader = robotDataReader;
        _sheetsHelper = sheetsHelper;
        _linkMatcher = linkMatcher;
        _settings = settings.Value;
        _logger = logger;
        _matchValidator = matchValidator;
        _validationOptions = validationOptions?.Value ?? new MatchValidationOptions();
    }

    /// <summary>
    /// Runs the link filler for a specific shop.
    /// </summary>
    /// <param name="targetShop">The shop to find links for.</param>
    /// <param name="maxProducts">Maximum products to process (0 = unlimited).</param>
    /// <param name="minConfidence">Minimum confidence score for matches (0-10).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<LinkFillerResult> RunAsync(
        Shop targetShop,
        int maxProducts = 0,
        double minConfidence = 7.0,
        CancellationToken cancellationToken = default)
    {
        var result = new LinkFillerResult { TargetShop = targetShop };

        _logger.LogInformation("Starting link filler for {Shop} (minConfidence: {MinConfidence})",
            targetShop, minConfidence);

        if (!_linkMatcher.IsAvailable)
        {
            _logger.LogError("Link matcher is not available. Please configure Claude API key.");
            result.Error = "Link matcher not available - configure Claude API key";
            return result;
        }

        // Read the robot data model
        var robotData = await _robotDataReader.ReadAsync(_settings, cancellationToken);
        if (robotData == null)
        {
            _logger.LogError("Failed to read robot data model");
            result.Error = "Failed to read robot data model";
            return result;
        }

        // Check if the target shop has column definitions
        if (!robotData.Schema.TryGetSupplier(targetShop, out var supplierDef) || supplierDef == null)
        {
            _logger.LogError("No column definition found for shop: {Shop}", targetShop);
            result.Error = $"No column definition found for shop: {targetShop}";
            return result;
        }

        _logger.LogInformation("Found column definition for {Shop}: Link={LinkCol}, Color={ColorCol}",
            targetShop,
            supplierDef.LinkColumn.Header,
            supplierDef.ColorColumn?.Header ?? "N/A");

        // Find rows with missing links for this shop
        var rowsToProcess = robotData.EligibleRows
            .Where(row => string.IsNullOrWhiteSpace(row.GetSupplierLink(supplierDef)))
            .ToList();

        if (maxProducts > 0)
        {
            rowsToProcess = rowsToProcess.Take(maxProducts).ToList();
        }

        result.TotalRows = rowsToProcess.Count;
        _logger.LogInformation("Found {Count} eligible rows with missing {Shop} links",
            rowsToProcess.Count, targetShop);

        if (rowsToProcess.Count == 0)
        {
            _logger.LogInformation("No rows to process");
            return result;
        }

        // Process each row
        foreach (var row in rowsToProcess)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            try
            {
                await ProcessRowAsync(row, supplierDef, targetShop, minConfidence, result, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing row {RowNumber}", row.RowNumber);
                result.Errors++;
            }

            // Small delay to avoid rate limiting
            await Task.Delay(500, cancellationToken);
        }

        _logger.LogInformation(
            "Link filler completed: {Filled} filled, {Skipped} skipped, {ValidationRejections} validation rejections, {Errors} errors out of {Total} rows",
            result.Filled, result.Skipped, result.ValidationRejections, result.Errors, result.TotalRows);

        return result;
    }

    private async Task ProcessRowAsync(
        RobotDataModelRow row,
        SupplierColumnDefinition supplierDef,
        Shop targetShop,
        double minConfidence,
        LinkFillerResult result,
        CancellationToken cancellationToken)
    {
        // Get source product info from SnappShop
        var sourceTitle = row.SnappShopName;
        var sourceLink = row.SnappShopLink;

        if (string.IsNullOrWhiteSpace(sourceTitle))
        {
            _logger.LogDebug("Row {RowNumber}: Skipping - no SnappShop name", row.RowNumber);
            result.Skipped++;
            return;
        }

        _logger.LogInformation("Row {RowNumber}: Processing '{Title}'", row.RowNumber, sourceTitle);

        // Find matching link
        var matchRequest = new LinkMatchRequest
        {
            SourceTitle = sourceTitle,
            SourceUrl = sourceLink,
            TargetShop = targetShop,
            MinConfidence = minConfidence,
            RowIndex = row.RowNumber
        };

        var matchResult = await _linkMatcher.FindMatchingLinksAsync(matchRequest, cancellationToken);

        if (!matchResult.Success || string.IsNullOrWhiteSpace(matchResult.BestMatchUrl))
        {
            _logger.LogInformation("Row {RowNumber}: No match found (status: {Status})",
                row.RowNumber, matchResult.Status);
            result.Skipped++;
            return;
        }

        _logger.LogInformation("Row {RowNumber}: Found match with score {Score:F1}: {Url}",
            row.RowNumber, matchResult.BestMatchScore, matchResult.BestMatchUrl);

        // GapGPT Validation Step
        if (_validationOptions.Enabled && _matchValidator?.IsAvailable == true)
        {
            if (matchResult.BestMatchScore >= _validationOptions.MinPrimaryScoreForValidation)
            {
                var candidateTitle = matchResult.Candidates
                    .FirstOrDefault(c => c.Url == matchResult.BestMatchUrl)?.Title
                    ?? ExtractTitleFromUrl(matchResult.BestMatchUrl);

                var validationRequest = new MatchValidationRequest
                {
                    SourceTitle = sourceTitle,
                    CandidateTitle = candidateTitle,
                    SourceUrl = sourceLink,
                    CandidateUrl = matchResult.BestMatchUrl,
                    SourceFeatures = matchResult.SourceFeatures,
                    CandidateFeatures = matchResult.Candidates
                        .FirstOrDefault(c => c.Url == matchResult.BestMatchUrl)?.Features,
                    Category = GapGptMatchValidator.DetectCategory(sourceTitle),
                    PrimaryMatcherScore = matchResult.BestMatchScore
                };

                var validation = await _matchValidator.ValidateMatchAsync(validationRequest, cancellationToken);

                if (!validation.IsApproved)
                {
                    _logger.LogWarning(
                        "Row {Row}: GapGPT REJECTED match '{Source}' -> '{Candidate}'. " +
                        "Reason: {Reason}. Mismatched: [{Fields}]. Primary score: {Score:F1}",
                        row.RowNumber,
                        sourceTitle,
                        matchResult.BestMatchUrl,
                        validation.Reason,
                        string.Join(", ", validation.MismatchedFields),
                        matchResult.BestMatchScore);

                    result.Skipped++;
                    result.ValidationRejections++;
                    return;
                }

                _logger.LogInformation(
                    "Row {Row}: GapGPT APPROVED match with {Confidence}% confidence. Reason: {Reason}",
                    row.RowNumber, validation.Confidence, validation.Reason);
            }
            else
            {
                _logger.LogDebug(
                    "Row {Row}: Skipping GapGPT validation - primary score {Score:F1} below threshold {Threshold}",
                    row.RowNumber, matchResult.BestMatchScore, _validationOptions.MinPrimaryScoreForValidation);
            }
        }

        // Update the sheet
        await UpdateSheetCellsAsync(
            row.RowNumber,
            supplierDef.LinkColumn.Index,
            matchResult.BestMatchUrl,
            supplierDef.ColorColumn?.Index,
            cancellationToken);

        result.Filled++;
        result.FilledLinks.Add(new FilledLinkInfo
        {
            RowNumber = row.RowNumber,
            SourceTitle = sourceTitle,
            MatchedUrl = matchResult.BestMatchUrl,
            ConfidenceScore = matchResult.BestMatchScore
        });
    }

    private async Task UpdateSheetCellsAsync(
        int rowNumber,
        int linkColumnIndex,
        string linkValue,
        int? colorColumnIndex,
        CancellationToken cancellationToken)
    {
        var spreadsheetId = _settings.GoogleSheet.SpreadId;
        var sheetName = _settings.GoogleSheet.Name;

        // Prepare batch update request
        var requests = new List<Request>();

        // Convert column index to A1 notation (0 = A, 1 = B, etc.)
        var linkCellRange = $"{sheetName}!{GetColumnLetter(linkColumnIndex)}{rowNumber}";

        // Update link cell
        var linkUpdateRequest = new Request
        {
            UpdateCells = new UpdateCellsRequest
            {
                Range = new GridRange
                {
                    SheetId = await GetSheetIdAsync(spreadsheetId, sheetName, cancellationToken),
                    StartRowIndex = rowNumber - 1, // 0-indexed
                    EndRowIndex = rowNumber,
                    StartColumnIndex = linkColumnIndex,
                    EndColumnIndex = linkColumnIndex + 1
                },
                Rows = new List<RowData>
                {
                    new RowData
                    {
                        Values = new List<CellData>
                        {
                            new CellData
                            {
                                UserEnteredValue = new ExtendedValue { StringValue = linkValue }
                            }
                        }
                    }
                },
                Fields = "userEnteredValue"
            }
        };
        requests.Add(linkUpdateRequest);

        // Update color cell with "byBot" marker if column exists
        if (colorColumnIndex.HasValue)
        {
            var colorUpdateRequest = new Request
            {
                UpdateCells = new UpdateCellsRequest
                {
                    Range = new GridRange
                    {
                        SheetId = await GetSheetIdAsync(spreadsheetId, sheetName, cancellationToken),
                        StartRowIndex = rowNumber - 1,
                        EndRowIndex = rowNumber,
                        StartColumnIndex = colorColumnIndex.Value,
                        EndColumnIndex = colorColumnIndex.Value + 1
                    },
                    Rows = new List<RowData>
                    {
                        new RowData
                        {
                            Values = new List<CellData>
                            {
                                new CellData
                                {
                                    UserEnteredValue = new ExtendedValue { StringValue = BotMarker }
                                }
                            }
                        }
                    },
                    Fields = "userEnteredValue"
                }
            };
            requests.Add(colorUpdateRequest);
        }

        // Execute batch update
        var batchUpdateRequest = new BatchUpdateSpreadsheetRequest { Requests = requests };
        await _sheetsHelper.Service.Spreadsheets
            .BatchUpdate(batchUpdateRequest, spreadsheetId)
            .ExecuteAsync(cancellationToken);

        _logger.LogDebug("Updated row {RowNumber}: link at column {LinkCol}, color at column {ColorCol}",
            rowNumber, linkColumnIndex, colorColumnIndex);
    }

    private int? _cachedSheetId;

    private async Task<int> GetSheetIdAsync(string spreadsheetId, string sheetName, CancellationToken cancellationToken)
    {
        if (_cachedSheetId.HasValue)
            return _cachedSheetId.Value;

        var spreadsheet = await _sheetsHelper.Service.Spreadsheets
            .Get(spreadsheetId)
            .ExecuteAsync(cancellationToken);

        var sheet = spreadsheet.Sheets.FirstOrDefault(s =>
            string.Equals(s.Properties.Title, sheetName, StringComparison.OrdinalIgnoreCase));

        if (sheet == null)
            throw new InvalidOperationException($"Sheet '{sheetName}' not found in spreadsheet");

        _cachedSheetId = sheet.Properties.SheetId;
        return _cachedSheetId.Value;
    }

    private static string ExtractTitleFromUrl(string url)
    {
        try
        {
            var uri = new Uri(url);
            var lastSegment = uri.Segments.LastOrDefault()?.Trim('/') ?? "";
            return Uri.UnescapeDataString(lastSegment).Replace("-", " ").Replace("_", " ");
        }
        catch
        {
            return url;
        }
    }

    private static string GetColumnLetter(int columnIndex)
    {
        var result = "";
        while (columnIndex >= 0)
        {
            result = (char)('A' + (columnIndex % 26)) + result;
            columnIndex = (columnIndex / 26) - 1;
        }
        return result;
    }
}

/// <summary>
/// Result of link filler operation.
/// </summary>
public sealed class LinkFillerResult
{
    public Shop TargetShop { get; set; }
    public int TotalRows { get; set; }
    public int Filled { get; set; }
    public int Skipped { get; set; }
    public int Errors { get; set; }

    /// <summary>
    /// Number of matches rejected by the GapGPT validation layer.
    /// </summary>
    public int ValidationRejections { get; set; }

    public string? Error { get; set; }
    public List<FilledLinkInfo> FilledLinks { get; } = new();
}

/// <summary>
/// Information about a filled link.
/// </summary>
public sealed class FilledLinkInfo
{
    public int RowNumber { get; set; }
    public string? SourceTitle { get; set; }
    public string? MatchedUrl { get; set; }
    public double ConfidenceScore { get; set; }
}
