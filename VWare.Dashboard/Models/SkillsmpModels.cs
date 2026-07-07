using System.Text.Json.Serialization;

namespace VWare.Dashboard.Models;

// --- Shared skill DTO ---
public sealed class SkillsmpSkill
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("author")]
    public string Author { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("githubUrl")]
    public string GithubUrl { get; set; } = string.Empty;

    [JsonPropertyName("skillUrl")]
    public string SkillUrl { get; set; } = string.Empty;

    [JsonPropertyName("stars")]
    public int Stars { get; set; }

    [JsonPropertyName("updatedAt")]
    public long UpdatedAt { get; set; }
}

// --- Keyword Search ---
public sealed class KeywordSearchResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("data")]
    public KeywordSearchData? Data { get; set; }

    [JsonPropertyName("meta")]
    public ResponseMeta? Meta { get; set; }
}

public sealed class KeywordSearchData
{
    [JsonPropertyName("skills")]
    public List<SkillsmpSkill> Skills { get; set; } = new();

    [JsonPropertyName("pagination")]
    public PaginationInfo? Pagination { get; set; }
}

public sealed class PaginationInfo
{
    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("limit")]
    public int Limit { get; set; }

    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("totalPages")]
    public int TotalPages { get; set; }

    [JsonPropertyName("hasNext")]
    public bool HasNext { get; set; }

    [JsonPropertyName("hasPrev")]
    public bool HasPrev { get; set; }
}

// --- AI Semantic Search ---
public sealed class AiSearchResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("data")]
    public AiSearchData? Data { get; set; }

    [JsonPropertyName("meta")]
    public ResponseMeta? Meta { get; set; }
}

public sealed class AiSearchData
{
    [JsonPropertyName("search_query")]
    public string SearchQuery { get; set; } = string.Empty;

    [JsonPropertyName("data")]
    public List<AiSearchResult> Results { get; set; } = new();

    [JsonPropertyName("has_more")]
    public bool HasMore { get; set; }
}

public sealed class AiSearchResult
{
    [JsonPropertyName("file_id")]
    public string FileId { get; set; } = string.Empty;

    [JsonPropertyName("filename")]
    public string Filename { get; set; } = string.Empty;

    [JsonPropertyName("score")]
    public double Score { get; set; }

    [JsonPropertyName("skill")]
    public SkillsmpSkill? Skill { get; set; }
}

// --- Shared ---
public sealed class ResponseMeta
{
    [JsonPropertyName("requestId")]
    public string RequestId { get; set; } = string.Empty;

    [JsonPropertyName("responseTimeMs")]
    public int ResponseTimeMs { get; set; }
}
