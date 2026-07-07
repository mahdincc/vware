using System;
using System.Collections.Generic;

namespace Crawler.Models.Shops
{
    public enum KalamikVariantMode
    {
        DefaultOnly,
        All
    }

    public sealed class KalamikProviderBehavior
    {
        public static KalamikProviderBehavior Default { get; } = new();

        public IReadOnlyList<string> WarmupUrls { get; init; } = Array.Empty<string>();

        public IReadOnlyList<string> ListUrls { get; init; } = Array.Empty<string>();

        public TimeSpan WarmupReuseWindow { get; init; } = TimeSpan.FromMinutes(15);

        public TimeSpan VariantDelayMin { get; init; } = TimeSpan.FromSeconds(2);

        public TimeSpan VariantDelayMax { get; init; } = TimeSpan.FromSeconds(4);

        public KalamikVariantMode VariantMode { get; init; } = KalamikVariantMode.DefaultOnly;

        public bool SkipRemainingVariantsOnBlock { get; init; } = true;

        public bool EnableSitemapDiscovery { get; init; } = true;

        public bool EnableListTraversal { get; init; } = true;

        public bool EnableWarmup { get; init; } = true;
    }
}
