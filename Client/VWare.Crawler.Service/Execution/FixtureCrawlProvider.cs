using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Diagnostics;
using VWare.Crawler.Service.Sources;

namespace VWare.Crawler.Service.Execution
{
    public sealed class FixtureCrawlProvider : ICrawlProvider
    {
        public Task<CrawlFetchResult> FetchAsync(CrawlTarget target, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(target.FixturePath) || !File.Exists(target.FixturePath))
            {
                return Task.FromResult(new CrawlFetchResult
                {
                    Target = target,
                    CapturedAtUtc = DateTime.UtcNow,
                    ErrorType = CrawlErrorType.Parse,
                    ErrorMessage = "Fixture file not found."
                });
            }

            var raw = File.ReadAllText(target.FixturePath);
            var html = FixtureContentReader.ExtractHtml(raw);
            var hash = string.IsNullOrWhiteSpace(html) ? null : Hashing.ComputeSha256(html);

            return Task.FromResult(new CrawlFetchResult
            {
                Target = target,
                CapturedAtUtc = DateTime.UtcNow,
                ContentType = "text/html",
                RawContent = html,
                RawHash = hash,
                ErrorType = CrawlErrorType.None
            });
        }
    }
}
