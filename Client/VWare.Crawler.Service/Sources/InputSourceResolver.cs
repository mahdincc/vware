using System.Collections.Generic;
using System.Linq;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Sources
{
    public sealed class InputSourceResolver
    {
        private readonly Dictionary<CrawlSource, IInputSource> _sources;

        public InputSourceResolver(IEnumerable<IInputSource> sources)
        {
            _sources = sources.ToDictionary(s => s.Source, s => s);
        }

        public IInputSource? Resolve(CrawlSource source)
        {
            return _sources.TryGetValue(source, out var input) ? input : null;
        }
    }
}
