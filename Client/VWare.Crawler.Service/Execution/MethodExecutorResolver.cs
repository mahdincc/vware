using System.Collections.Generic;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Execution
{
    public sealed class MethodExecutorResolver
    {
        private readonly IReadOnlyDictionary<CrawlSource, IMethodExecutor> _executors;

        public MethodExecutorResolver(IEnumerable<IMethodExecutor> executors)
        {
            var map = new Dictionary<CrawlSource, IMethodExecutor>();
            foreach (var executor in executors)
            {
                map[executor.Source] = executor;
            }

            _executors = map;
        }

        public IMethodExecutor Resolve(CrawlSource source)
        {
            if (_executors.TryGetValue(source, out var executor))
            {
                return executor;
            }

            if (source == CrawlSource.Seeds && _executors.TryGetValue(CrawlSource.Live, out var live))
            {
                return live;
            }

            throw new KeyNotFoundException($"No method executor registered for {source}.");
        }
    }
}
