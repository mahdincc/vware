using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Clients;
using Serilog;

namespace Crawler.Providers.Lipak
{
    public sealed class LipakCategoryCrawlerOptions
    {
        public int MaxPages { get; init; } = 50;
    }

    public sealed class LipakCategoryCrawlResult
    {
        public List<LipakCategorySeed> Seeds { get; } = new();
        public List<string> Warnings { get; } = new();
        public int PagesVisited { get; internal set; }
    }

    public sealed class LipakCategoryCrawler
    {
        private readonly LipakHttpClient _httpClient;
        private readonly LipakCategoryParser _parser = new();
        private readonly LipakCategoryCrawlerOptions _options;

        public LipakCategoryCrawler(LipakHttpClient httpClient, LipakCategoryCrawlerOptions? options = null)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _options = options ?? new LipakCategoryCrawlerOptions();
        }

        public async Task<LipakCategoryCrawlResult> CrawlAsync(string categoryUrl, CancellationToken cancellationToken = default)
        {
            var result = new LipakCategoryCrawlResult();
            var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hashCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var noGrowthStreak = 0;

            for (var page = 1; page <= _options.MaxPages; page++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var pageUrl = BuildPageUrl(categoryUrl, page);
                var html = await _httpClient.GetHtmlAsync(pageUrl, cancellationToken);
                if (string.IsNullOrWhiteSpace(html))
                {
                    result.Warnings.Add($"Empty response for {pageUrl}.");
                    break;
                }

                var parse = _parser.Parse(categoryUrl, html);
                if (!parse.IsSuccess)
                {
                    result.Warnings.AddRange(parse.Warnings);
                }

                var pageSeeds = parse.Seeds;
                result.PagesVisited = page;
                if (pageSeeds.Count == 0)
                {
                    break;
                }

                var pageHash = string.Join("|", pageSeeds.Select(seed => seed.Url).OrderBy(url => url, StringComparer.OrdinalIgnoreCase));
                hashCounts.TryGetValue(pageHash, out var hashCount);
                hashCount++;
                hashCounts[pageHash] = hashCount;
                if (hashCount >= 2)
                {
                    break;
                }

                var beforeCount = seenUrls.Count;
                foreach (var seed in pageSeeds)
                {
                    seenUrls.Add(seed.Url);
                }

                noGrowthStreak = seenUrls.Count == beforeCount ? noGrowthStreak + 1 : 0;
                if (noGrowthStreak >= 2)
                {
                    break;
                }
            }

            result.Seeds.AddRange(seenUrls.Select(url => new LipakCategorySeed { Url = url }));
            Log.Information("Lipak category crawl completed. Url={Url} Pages={Pages} Seeds={Seeds}", categoryUrl, result.PagesVisited, result.Seeds.Count);
            return result;
        }

        private static string BuildPageUrl(string categoryUrl, int page)
        {
            if (string.IsNullOrWhiteSpace(categoryUrl))
            {
                return string.Empty;
            }

            var normalized = categoryUrl.TrimEnd('/');
            if (page <= 1)
            {
                return normalized;
            }

            var separator = normalized.Contains('?') ? '&' : '?';
            return $"{normalized}{separator}page={page}";
        }
    }
}
