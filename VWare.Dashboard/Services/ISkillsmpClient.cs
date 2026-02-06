using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services;

public interface ISkillsmpClient
{
    bool IsAvailable { get; }
    Task<KeywordSearchResponse?> KeywordSearchAsync(string query, int page = 1, CancellationToken ct = default);
    Task<AiSearchResponse?> AiSearchAsync(string query, CancellationToken ct = default);
}
