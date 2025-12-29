using Serilog;
using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Crawler.Clients
{
    public sealed class Mobile140ApiClientOptions
    {
        public static Mobile140ApiClientOptions Default { get; set; } = new Mobile140ApiClientOptions();

        public Uri BaseAddress { get; init; } = new Uri("https://services.mobile140.com/client/");

        public string DomainHeaderValue { get; init; } = "mobile140.com";

        public string Origin { get; init; } = "https://mobile140.com";

        public string UserAgent { get; init; } =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36";

        public bool IncludeAuthorizationHeader { get; init; }

        public string AuthorizationHeaderValue { get; init; } = "Bearer undefined";

        public bool DebugHttp { get; init; }

        public int MaxAttempts { get; init; } = 3;

        public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

        public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMilliseconds(250);

        public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(2);
    }

    public sealed class Mobile140ApiClient
    {
        private const string AcceptHeaderValue = "application/json, text/plain, */*";
        private readonly HttpClient _httpClient;
        private readonly Mobile140ApiClientOptions _options;
        private readonly JsonSerializerOptions _jsonOptions;

        public Mobile140ApiClient(
            HttpClient? httpClient = null,
            Mobile140ApiClientOptions? options = null,
            JsonSerializerOptions? jsonOptions = null)
        {
            _options = options ?? Mobile140ApiClientOptions.Default;
            _httpClient = httpClient ?? new HttpClient();
            if (_httpClient.BaseAddress == null)
            {
                _httpClient.BaseAddress = _options.BaseAddress;
            }

            _jsonOptions = jsonOptions ?? new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
        }

        public async Task<Mobile140ProductPreviewResponse?> GetProductPreviewAsync(string slug, CancellationToken cancellationToken = default)
        {
            var payload = new Mobile140PreviewRequest
            {
                Slug = slug,
                Types = new object?[] { null, "zarinplus" }
            };
            var requestBody = JsonSerializer.Serialize(payload, _jsonOptions);

            var attemptLimit = Math.Max(1, _options.MaxAttempts);
            for (var attempt = 1; attempt <= attemptLimit; attempt++)
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(_options.Timeout);
                using var request = BuildRequest(requestBody);
                var domainHeader = _options.DomainHeaderValue;
                var origin = _options.Origin;
                var referer = request.Headers.Referrer?.ToString() ?? string.Empty;
                var userAgent = _options.UserAgent;
                var contentType = request.Content?.Headers.ContentType?.ToString() ?? string.Empty;

                try
                {
                    using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
                    if (response.IsSuccessStatusCode)
                    {
                        return await response.Content.ReadFromJsonAsync<Mobile140ProductPreviewResponse>(_jsonOptions, timeoutCts.Token);
                    }

                    if (_options.DebugHttp && (int)response.StatusCode >= 400)
                    {
                        await LogHttpFailureAsync(
                            slug,
                            attempt,
                            attemptLimit,
                            response,
                            requestBody,
                            domainHeader,
                            origin,
                            referer,
                            userAgent,
                            contentType,
                            timeoutCts.Token);
                    }

                    if (IsRetryable(response.StatusCode) && attempt < attemptLimit)
                    {
                        Log.Warning(
                            "Mobile140 preview HTTP retry. Slug={Slug} Status={StatusCode} Attempt={Attempt}/{MaxAttempts} TraceId={TraceId}",
                            slug,
                            (int)response.StatusCode,
                            attempt,
                            attemptLimit,
                            Activity.Current?.Id);
                        await Task.Delay(ComputeBackoff(attempt), cancellationToken);
                        continue;
                    }

                    Log.Warning(
                        "Mobile140 preview request failed. Slug={Slug} Status={StatusCode} Attempt={Attempt}/{MaxAttempts} TraceId={TraceId}",
                        slug,
                        (int)response.StatusCode,
                        attempt,
                        attemptLimit,
                        Activity.Current?.Id);
                    return null;
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    if (attempt < attemptLimit)
                    {
                        Log.Warning(
                            "Mobile140 preview timeout. Slug={Slug} Attempt={Attempt}/{MaxAttempts} TraceId={TraceId}",
                            slug,
                            attempt,
                            attemptLimit,
                            Activity.Current?.Id);
                        await Task.Delay(ComputeBackoff(attempt), cancellationToken);
                        continue;
                    }

                    Log.Warning(
                        "Mobile140 preview timeout exhausted. Slug={Slug} Attempt={Attempt}/{MaxAttempts} TraceId={TraceId}",
                        slug,
                        attempt,
                        attemptLimit,
                        Activity.Current?.Id);
                    return null;
                }
                catch (HttpRequestException ex) when (attempt < attemptLimit)
                {
                    Log.Warning(
                        ex,
                        "Mobile140 preview network failure. Slug={Slug} Attempt={Attempt}/{MaxAttempts} TraceId={TraceId}",
                        slug,
                        attempt,
                        attemptLimit,
                        Activity.Current?.Id);
                    await Task.Delay(ComputeBackoff(attempt), cancellationToken);
                }
                catch (Exception ex)
                {
                    Log.Error(
                        ex,
                        "Mobile140 preview request failed. Slug={Slug} Attempt={Attempt}/{MaxAttempts} TraceId={TraceId}",
                        slug,
                        attempt,
                        attemptLimit,
                        Activity.Current?.Id);
                    return null;
                }
            }

            return null;
        }

        private HttpRequestMessage BuildRequest(string requestBody)
        {
            var uri = new Uri(_httpClient.BaseAddress!, "Product/Preview");
            var request = new HttpRequestMessage(HttpMethod.Post, uri);
            request.Headers.Accept.ParseAdd(AcceptHeaderValue);
            request.Headers.TryAddWithoutValidation("Domain", _options.DomainHeaderValue);
            request.Headers.TryAddWithoutValidation("Origin", _options.Origin);
            request.Headers.UserAgent.ParseAdd(_options.UserAgent);

            var referer = $"{_options.Origin.TrimEnd('/')}/";
            request.Headers.Referrer = new Uri(referer, UriKind.Absolute);

            if (_options.IncludeAuthorizationHeader)
            {
                request.Headers.TryAddWithoutValidation("Authorization", _options.AuthorizationHeaderValue);
            }

            request.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");
            return request;
        }

        private static string Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }

        private static async Task<string> ReadResponseBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (response.Content == null)
            {
                return string.Empty;
            }

            try
            {
                return await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                return $"<read-failed:{ex.GetType().Name}:{ex.Message}>";
            }
        }

        private async Task LogHttpFailureAsync(
            string slug,
            int attempt,
            int attemptLimit,
            HttpResponseMessage response,
            string requestBody,
            string domainHeader,
            string origin,
            string referer,
            string userAgent,
            string contentType,
            CancellationToken cancellationToken)
        {
            var responseBody = await ReadResponseBodyAsync(response, cancellationToken);
            responseBody = Truncate(responseBody, 2000);

            Log.Warning(
                "Mobile140 preview HTTP failure detail. Slug={Slug} Status={StatusCode} Attempt={Attempt}/{MaxAttempts} Domain={Domain} Origin={Origin} Referer={Referer} UserAgent={UserAgent} ContentType={ContentType} RequestBody={RequestBody} ResponseBody={ResponseBody} TraceId={TraceId}",
                slug,
                (int)response.StatusCode,
                attempt,
                attemptLimit,
                domainHeader,
                origin,
                referer,
                userAgent,
                contentType,
                requestBody,
                responseBody,
                Activity.Current?.Id);
        }

        private static bool IsRetryable(HttpStatusCode statusCode)
        {
            if (statusCode == (HttpStatusCode)429)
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
            var jitterMs = Random.Shared.Next(0, 125);
            return clamped + TimeSpan.FromMilliseconds(jitterMs);
        }
    }

    public sealed class Mobile140PreviewRequest
    {
        [JsonPropertyName("slug")]
        public string Slug { get; set; } = null!;

        [JsonPropertyName("types")]
        public object?[]? Types { get; set; }
    }

    public sealed class Mobile140ProductPreviewResponse
    {
        [JsonPropertyName("data")]
        public Mobile140Product? Data { get; set; }
    }

    public sealed class Mobile140Product
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("slug")]
        public string? Slug { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("enTitle")]
        public string? EnTitle { get; set; }

        [JsonPropertyName("category")]
        public Mobile140Category? Category { get; set; }

        [JsonPropertyName("brand")]
        public Mobile140Brand? Brand { get; set; }

        [JsonPropertyName("images")]
        public List<Mobile140Image>? Images { get; set; }

        [JsonPropertyName("properties")]
        public List<Mobile140Property>? Properties { get; set; }

        [JsonPropertyName("variants")]
        public List<Mobile140Variant>? Variants { get; set; }
    }

    public sealed class Mobile140Category
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("display")]
        public string? Display { get; set; }
    }

    public sealed class Mobile140Brand
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("display")]
        public string? Display { get; set; }
    }

    public sealed class Mobile140Variant
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("options")]
        public List<Mobile140Option>? Options { get; set; }

        [JsonPropertyName("attributes")]
        public List<Mobile140Attribute>? Attributes { get; set; }

        [JsonPropertyName("fields")]
        public object? Fields { get; set; }
    }

    public sealed class Mobile140Option
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("typeId")]
        public long? TypeId { get; set; }

        [JsonPropertyName("type")]
        public Mobile140OptionType? Type { get; set; }

        [JsonPropertyName("amount")]
        public long? Amount { get; set; }

        [JsonPropertyName("exist")]
        public bool? Exist { get; set; }

        [JsonPropertyName("notAvailable")]
        public string? NotAvailable { get; set; }

        [JsonPropertyName("stock")]
        public string? Stock { get; set; }

        [JsonPropertyName("isShowPrice")]
        public bool IsShowPrice { get; set; }

        [JsonPropertyName("rebate")]
        public Mobile140OptionRebate? Rebate { get; set; }
    }

    public sealed class Mobile140OptionType
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("display")]
        public string? Display { get; set; }

        [JsonPropertyName("isPrivate")]
        public bool? IsPrivate { get; set; }
    }

    public sealed class Mobile140OptionRebate
    {
        [JsonPropertyName("amount")]
        public long Amount { get; set; }

        [JsonPropertyName("rebate")]
        public object? Rebate { get; set; }
    }

    public sealed class Mobile140Attribute
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("display")]
        public string? Display { get; set; }

        [JsonPropertyName("color")]
        public string? Color { get; set; }
    }

    public sealed class Mobile140Image
    {
        [JsonPropertyName("imageUrl")]
        public string? ImageUrl { get; set; }

        [JsonPropertyName("variantId")]
        public long? VariantId { get; set; }
    }

    public sealed class Mobile140Property
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("values")]
        public List<string?>? Values { get; set; }

        [JsonPropertyName("group")]
        public string? Group { get; set; }
    }
}
