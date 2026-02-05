using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Domains.Enums;
using OpenQA.Selenium;

namespace VWare.Crawler.Service.Diagnostics
{
    public static class CrawlErrorClassifier
    {
        public static CrawlErrorType Classify(Exception ex)
        {
            switch (ex)
            {
                case TaskCanceledException:
                case OperationCanceledException:
                    return CrawlErrorType.Timeout;

                case HttpRequestException httpEx:
                    return ClassifyHttpRequestException(httpEx);

                case FormatException:
                case JsonException:
                case NullReferenceException:
                case InvalidOperationException:
                    return CrawlErrorType.Parse;

                case WebDriverException:
                    return CrawlErrorType.Network;

                default:
                    return CrawlErrorType.Unknown;
            }
        }

        private static CrawlErrorType ClassifyHttpRequestException(HttpRequestException ex)
        {
            if (ex.StatusCode.HasValue)
            {
                var code = (int)ex.StatusCode.Value;
                if (code == 429 || code == 503)
                    return CrawlErrorType.Blocked;

                if (code >= 400 && code < 600)
                    return CrawlErrorType.Http;
            }

            // No status code means DNS failure, connection refused, etc.
            return CrawlErrorType.Network;
        }
    }
}
