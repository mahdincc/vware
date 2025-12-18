using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Configuration;

namespace VWare.Crawler.Service.Orchestration
{
    public sealed class CrawlRetryPolicy
    {
        private readonly RetryPolicyOptions _options;
        private readonly Random _random = new();
        private readonly ILogger _logger;

        public CrawlRetryPolicy(RetryPolicyOptions options, ILogger logger)
        {
            _options = options ?? new RetryPolicyOptions();
            _logger = logger;
        }

        public async Task<T> ExecuteAsync<T>(Func<int, Task<T>> action, CancellationToken cancellationToken)
        {
            var attempts = Math.Max(1, _options.MaxAttempts);
            Exception? lastException = null;

            for (var attempt = 1; attempt <= attempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    return await action(attempt);
                }
                catch (Exception ex) when (attempt < attempts && !cancellationToken.IsCancellationRequested)
                {
                    lastException = ex;
                    var delayMs = CalculateDelay(attempt);
                    _logger.LogWarning(ex, "Retry attempt {Attempt} failed; backing off {Delay}ms", attempt, delayMs);
                    await Task.Delay(delayMs, cancellationToken);
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    break;
                }
            }

            throw lastException ?? new InvalidOperationException("Retry policy exhausted without exception.");
        }

        private int CalculateDelay(int attempt)
        {
            var baseDelay = Math.Max(0, _options.BaseDelayMs);
            var maxDelay = Math.Max(baseDelay, _options.MaxDelayMs);
            var jitter = Math.Max(0, _options.JitterMs);

            var exponential = baseDelay * Math.Pow(2, attempt - 1);
            var delay = Math.Min(maxDelay, (int)exponential);
            if (jitter == 0)
            {
                return delay;
            }

            return delay + _random.Next(0, jitter + 1);
        }
    }
}
