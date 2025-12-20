using System;
using System.Net.Http;
using System.Threading.Tasks;
using Domains.Enums;

namespace VWare.Crawler.Service.Diagnostics
{
    public static class CrawlErrorClassifier
    {
        public static CrawlErrorType Classify(Exception ex)
        {
            if (ex is TaskCanceledException)
            {
                return CrawlErrorType.Timeout;
            }

            if (ex is HttpRequestException)
            {
                return CrawlErrorType.Network;
            }

            return CrawlErrorType.Unknown;
        }
    }
}
