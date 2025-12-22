using System;
using System.Collections.Generic;

namespace Crawler.Providers.Lipak
{
    public sealed class LipakProductRecord
    {
        public string? LpId { get; init; }
        public string? Title { get; init; }
        public string? EnglishTitle { get; init; }
        public string? Brand { get; init; }
        public string? Category { get; init; }
        public string? Slug { get; init; }
        public string? PgSlug { get; init; }
        public string ProductUrl { get; set; } = string.Empty;
        public List<LipakVariantRecord> Variants { get; init; } = new();
    }

    public sealed class LipakVariantRecord
    {
        public string? VariantId { get; init; }
        public string? SaleId { get; init; }
        public string VariantKey { get; init; } = string.Empty;
        public string? ColorId { get; init; }
        public string? ColorName { get; init; }
        public string? WarrantyId { get; init; }
        public string? WarrantyName { get; init; }
        public bool InStock { get; init; }
        public long? FinalPrice { get; init; }
        public string? Currency { get; init; }
        public string? RawFieldUsed { get; init; }
        public DateTime ExtractedAtUtc { get; init; }
    }

    public sealed class LipakProductParseResult
    {
        public LipakProductRecord? Product { get; set; }
        public List<string> Warnings { get; } = new();
        public bool IsSuccess => Product != null;
    }

    public sealed class LipakCategorySeed
    {
        public string Url { get; init; } = string.Empty;
        public string? Slug { get; init; }
        public string? PgSlug { get; init; }
        public string? LpId { get; init; }
    }

    public sealed class LipakCategoryParseResult
    {
        public List<LipakCategorySeed> Seeds { get; } = new();
        public List<string> Warnings { get; } = new();
        public bool IsSuccess => Seeds.Count > 0;
    }
}
