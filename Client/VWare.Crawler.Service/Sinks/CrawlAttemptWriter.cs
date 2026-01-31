using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;

using CrawlAttemptEntity = Domains.CrawlAttempt;

namespace VWare.Crawler.Service.Sinks
{
    /// <summary>
    /// Writes crawl attempt records to the new CrawlAttempts table.
    /// Stores extracted JSON instead of raw HTML.
    /// </summary>
    public sealed class CrawlAttemptWriter
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<CrawlAttemptWriter> _logger;

        public CrawlAttemptWriter(
            ApplicationDbContext dbContext,
            ILogger<CrawlAttemptWriter> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task WriteAsync(
            Guid? resolvedVariantId,
            NewSchemaInput input,
            CancellationToken cancellationToken)
        {
            var attempt = new CrawlAttemptEntity
            {
                RunId = input.CrawlerRunId,
                SupplierKey = input.Shop.ToString(),
                TargetUrl = TruncateUrl(input.SupplierUrl),
                VariantId = resolvedVariantId,
                Status = input.StatusCode,
                ErrorMessage = Truncate(input.StatusDetail, 512),
                AttemptedAtUtc = input.CapturedAtUtc.UtcDateTime
            };

            _dbContext.CrawlAttempts.Add(attempt);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        private static string TruncateUrl(string url)
        {
            return url.Length > 2048 ? url[..2048] : url;
        }

        private static string? Truncate(string? value, int maxLength)
        {
            if (value == null) return null;
            return value.Length > maxLength ? value[..maxLength] : value;
        }
    }
}
