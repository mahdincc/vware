using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace Crawler.Clients
{
    public sealed class LipakHttpClientOptions
    {
        public Uri BaseAddress { get; init; } = new Uri("https://lipak.com");
        public string UserAgent { get; init; } =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36";
        public string Accept { get; init; } =
            "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";
        public string AcceptLanguage { get; init; } = "en-US,en;q=0.9,fa;q=0.8";
        public int MaxAttempts { get; init; } = 3;
        public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(20);
        public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMilliseconds(300);
        public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(3);
        public bool DebugHttp { get; init; }
    }

    public sealed class LipakHttpClient
    {
        private static readonly HttpClient SharedClient = CreateClient();
        private readonly HttpClient _httpClient;
        private readonly LipakHttpClientOptions _options;

        public LipakHttpClient(HttpClient? httpClient = null, LipakHttpClientOptions? options = null)
        {
            _options = options ?? new LipakHttpClientOptions();
            _httpClient = httpClient ?? SharedClient;
            if (_httpClient.BaseAddress == null)
            {
                _httpClient.BaseAddress = _options.BaseAddress;
            }

            if (_httpClient.Timeout != _options.Timeout)
            {
                _httpClient.Timeout = _options.Timeout;
            }
        }

        public async Task<string?> GetHtmlAsync(string url, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return null;
            }

            const int maxRedirects = 5;
            var currentUrl = url;
            var redirectCount = 0;
            var attemptLimit = Math.Max(1, _options.MaxAttempts);

            for (var attempt = 1; attempt <= attemptLimit; attempt++)
            {
                try
                {
                    using var request = BuildRequest(currentUrl);
                    using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

                    if (response.IsSuccessStatusCode)
                    {
                        var body = await response.Content.ReadAsStringAsync(cancellationToken);
                        if (string.IsNullOrWhiteSpace(body))
                        {
                            Log.Warning(
                                "Lipak HTTP empty body on 200. Url={Url} ContentLength={ContentLength} Attempt={Attempt}/{MaxAttempts}",
                                currentUrl,
                                response.Content.Headers.ContentLength,
                                attempt,
                                attemptLimit);
                        }
                        return body;
                    }

                    if (IsRedirect(response.StatusCode))
                    {
                        var location = response.Headers.Location;
                        if (location != null && redirectCount < maxRedirects)
                        {
                            var redirectUrl = location.IsAbsoluteUri
                                ? location.AbsoluteUri
                                : new Uri(new Uri(currentUrl), location).AbsoluteUri;

                            Log.Debug(
                                "Lipak HTTP redirect {StatusCode}. From={FromUrl} To={ToUrl} Redirect={RedirectCount}/{MaxRedirects}",
                                (int)response.StatusCode, currentUrl, redirectUrl, redirectCount + 1, maxRedirects);

                            currentUrl = redirectUrl;
                            redirectCount++;
                            attempt--;
                            continue;
                        }

                        Log.Warning(
                            "Lipak HTTP redirect exhausted or missing Location. Url={Url} Status={Status} RedirectCount={RedirectCount}",
                            currentUrl, (int)response.StatusCode, redirectCount);
                        return null;
                    }

                    var isLastAttempt = attempt >= attemptLimit || !IsRetryable(response.StatusCode);
                    if (_options.DebugHttp || isLastAttempt)
                    {
                        Log.Warning(
                            "Lipak HTTP request failed. Url={Url} Status={Status} Attempt={Attempt}/{MaxAttempts} TraceId={TraceId}",
                            currentUrl,
                            (int)response.StatusCode,
                            attempt,
                            attemptLimit,
                            Activity.Current?.Id);
                    }

                    if (IsRetryable(response.StatusCode) && attempt < attemptLimit)
                    {
                        await Task.Delay(ComputeBackoff(attempt), cancellationToken);
                        continue;
                    }

                    return null;
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    Log.Warning(
                        "Lipak HTTP timeout. Url={Url} Attempt={Attempt}/{MaxAttempts} TraceId={TraceId}",
                        currentUrl,
                        attempt,
                        attemptLimit,
                        Activity.Current?.Id);
                    if (attempt < attemptLimit)
                    {
                        await Task.Delay(ComputeBackoff(attempt), cancellationToken);
                        continue;
                    }

                    return null;
                }
                catch (HttpRequestException ex) when (attempt < attemptLimit)
                {
                    Log.Warning(
                        ex,
                        "Lipak HTTP error. Url={Url} Attempt={Attempt}/{MaxAttempts} TraceId={TraceId}",
                        currentUrl,
                        attempt,
                        attemptLimit,
                        Activity.Current?.Id);
                    await Task.Delay(ComputeBackoff(attempt), cancellationToken);
                }
            }

            return null;
        }

        private HttpRequestMessage BuildRequest(string url)
        {
            Uri requestUri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out requestUri!))
            {
                requestUri = new Uri(_httpClient.BaseAddress!, url);
            }

            var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.Accept.Clear();
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xhtml+xml"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml", 0.9));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*", 0.8));
            request.Headers.AcceptLanguage.Clear();
            request.Headers.AcceptLanguage.ParseAdd(_options.AcceptLanguage);
            request.Headers.UserAgent.ParseAdd(_options.UserAgent);
            request.Headers.Referrer = _options.BaseAddress;
            request.Headers.TryAddWithoutValidation("Upgrade-Insecure-Requests", "1");
            return request;
        }

        private static bool IsRedirect(HttpStatusCode statusCode)
        {
            return statusCode == HttpStatusCode.MovedPermanently ||
                   statusCode == HttpStatusCode.Found ||
                   statusCode == HttpStatusCode.TemporaryRedirect ||
                   statusCode == (HttpStatusCode)308;
        }

        private static bool IsRetryable(HttpStatusCode statusCode)
        {
            if (statusCode == (HttpStatusCode)429 || statusCode == HttpStatusCode.RequestTimeout)
            {
                return true;
            }

            var numeric = (int)statusCode;
            return numeric >= 500 && numeric <= 599;
        }

        private TimeSpan ComputeBackoff(int attempt)
        {
            var multiplier = Math.Pow(2, Math.Max(0, attempt - 1));
            var baseDelay = TimeSpan.FromMilliseconds(_options.BaseDelay.TotalMilliseconds * multiplier);
            var clamped = baseDelay > _options.MaxDelay ? _options.MaxDelay : baseDelay;
            var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 150));
            return clamped + jitter;
        }

        private static HttpClient CreateClient()
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
                UseCookies = false,
                AllowAutoRedirect = false
            };

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(20)
            };

            client.DefaultRequestHeaders.AcceptEncoding.Clear();
            client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip");
            client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("deflate");
            client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("br");

            return client;
        }
    }
}
