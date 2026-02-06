using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services;

public sealed class SkillsmpClient : ISkillsmpClient
{
    private readonly HttpClient _http;
    private readonly SkillsmpOptions _options;
    private readonly ILogger<SkillsmpClient> _logger;

    public SkillsmpClient(HttpClient http, IOptions<SkillsmpOptions> options, ILogger<SkillsmpClient> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;

        _http.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        _http.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);
    }

    public bool IsAvailable => !string.IsNullOrWhiteSpace(_options.ApiKey);

    public async Task<KeywordSearchResponse?> KeywordSearchAsync(string query, int page = 1, CancellationToken ct = default)
    {
        try
        {
            var url = $"skills/search?q={Uri.EscapeDataString(query)}&page={page}";
            _logger.LogInformation("SkillsMP keyword search: {Query} (page {Page})", query, page);
            return await _http.GetFromJsonAsync<KeywordSearchResponse>(url, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SkillsMP keyword search failed for: {Query}", query);
            return null;
        }
    }

    public async Task<AiSearchResponse?> AiSearchAsync(string query, CancellationToken ct = default)
    {
        try
        {
            var url = $"skills/ai-search?q={Uri.EscapeDataString(query)}";
            _logger.LogInformation("SkillsMP AI search: {Query}", query);
            return await _http.GetFromJsonAsync<AiSearchResponse>(url, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SkillsMP AI search failed for: {Query}", query);
            return null;
        }
    }
}
