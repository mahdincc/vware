using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Domains.ViewModels.TapsiShop;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Services
{
    public sealed class TapsiWebhookListener
    {
        private readonly TapsiWebhookOptions _options;
        private readonly SettingsViewModel _settings;
        private readonly ILogger _logger = Log.ForContext<TapsiWebhookListener>();
        private readonly ConcurrentDictionary<string, DateTimeOffset> _processed = new(StringComparer.OrdinalIgnoreCase);
        private readonly TimeSpan _ttl;
        private DateTimeOffset _lastCleanup = DateTimeOffset.MinValue;

        public TapsiWebhookListener(IOptions<TapsiWebhookOptions> options, IOptions<SettingsViewModel> settings)
        {
            _options = options?.Value ?? new TapsiWebhookOptions();
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _ttl = TimeSpan.FromMinutes(Math.Max(1, _options.RequestIdTtlMinutes));
        }

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            if (!_options.Enabled)
            {
                _logger.Information("Tapsi webhook listener is disabled via configuration.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_options.ListenPrefix))
            {
                _logger.Error("Tapsi webhook listener prefix is empty. Configure TapsiWebhook:ListenPrefix.");
                return;
            }

            using var listener = new HttpListener();
            listener.Prefixes.Add(_options.ListenPrefix);
            listener.Start();

            _logger.Information("Tapsi webhook listener started at {Prefix}.", _options.ListenPrefix);

            using var registration = cancellationToken.Register(() =>
            {
                try
                {
                    listener.Stop();
                }
                catch (Exception ex)
                {
                    _logger.Warning(ex, "Tapsi webhook listener stop failed.");
                }
            });

            while (!cancellationToken.IsCancellationRequested)
            {
                HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync();
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }

                _ = Task.Run(() => HandleRequestAsync(context), cancellationToken);
            }
        }

        private async Task HandleRequestAsync(HttpListenerContext context)
        {
            try
            {
                if (!string.Equals(context.Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.StatusCode = (int)HttpStatusCode.MethodNotAllowed;
                    await WriteResponseAsync(context.Response, false, "Only POST supported.");
                    return;
                }

                if (!IsAuthorized(context.Request))
                {
                    context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                    await WriteResponseAsync(context.Response, false, "Unauthorized.");
                    return;
                }

                var payload = await ReadBodyAsync(context.Request);
                if (string.IsNullOrWhiteSpace(payload))
                {
                    context.Response.StatusCode = (int)HttpStatusCode.OK;
                    await WriteResponseAsync(context.Response, false, "Empty payload.");
                    return;
                }

                var data = JsonSerializer.Deserialize<TapsiWebhookPayload>(payload, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (data?.Items == null || data.Items.Count == 0)
                {
                    context.Response.StatusCode = (int)HttpStatusCode.OK;
                    await WriteResponseAsync(context.Response, false, "No items in payload.");
                    return;
                }

                var processed = 0;
                var duplicates = 0;

                foreach (var item in data.Items)
                {
                    if (string.IsNullOrWhiteSpace(item.RequestId))
                    {
                        continue;
                    }

                    if (!TryRegister(item.RequestId))
                    {
                        duplicates++;
                        continue;
                    }

                    processed++;
                    _logger.Information(
                        "Tapsi webhook: processed requestId={RequestId}, Sku={Sku}, ChangeType={ChangeType}",
                        item.RequestId,
                        item.Sku ?? string.Empty,
                        item.ChangeType);
                }

                _logger.Information(
                    "Tapsi webhook: handled payload. Processed={Processed}, Duplicates={Duplicates}, Items={Items}",
                    processed,
                    duplicates,
                    data.Items.Count);

                context.Response.StatusCode = (int)HttpStatusCode.OK;
                await WriteResponseAsync(context.Response, true, null);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi webhook: handler failed.");
                try
                {
                    context.Response.StatusCode = (int)HttpStatusCode.OK;
                    await WriteResponseAsync(context.Response, false, "Handler error.");
                }
                catch
                {
                }
            }
        }

        private bool IsAuthorized(HttpListenerRequest request)
        {
            var token = _options.AuthorizationToken;
            if (string.IsNullOrWhiteSpace(token))
            {
                token = _settings.TapsiShopAuthorization;
            }

            var header = request.Headers["TapsiShop.Hub.Webhook-Authorization"];
            if (string.IsNullOrWhiteSpace(header))
            {
                _logger.Warning("Tapsi webhook: missing authorization header.");
                return false;
            }

            if (!string.Equals(header.Trim(), token, StringComparison.Ordinal))
            {
                _logger.Warning("Tapsi webhook: authorization token mismatch.");
                return false;
            }

            return true;
        }

        private async Task<string> ReadBodyAsync(HttpListenerRequest request)
        {
            if (!request.HasEntityBody)
            {
                return string.Empty;
            }

            if (request.ContentLength64 > _options.MaxBodyBytes)
            {
                _logger.Warning("Tapsi webhook: payload size {Length} exceeds limit {Limit}.", request.ContentLength64, _options.MaxBodyBytes);
                return string.Empty;
            }

            using var reader = new StreamReader(request.InputStream, request.ContentEncoding ?? Encoding.UTF8);
            var body = await reader.ReadToEndAsync();
            return body;
        }

        private bool TryRegister(string requestId)
        {
            var now = DateTimeOffset.UtcNow;
            CleanupExpired(now);
            return _processed.TryAdd(requestId.Trim(), now);
        }

        private void CleanupExpired(DateTimeOffset now)
        {
            if (now - _lastCleanup < TimeSpan.FromMinutes(5))
            {
                return;
            }

            foreach (var item in _processed)
            {
                if (now - item.Value > _ttl)
                {
                    _processed.TryRemove(item.Key, out _);
                }
            }

            _lastCleanup = now;
        }

        private static async Task WriteResponseAsync(HttpListenerResponse response, bool succeed, string? message)
        {
            response.ContentType = "application/json";
            var payload = succeed
                ? "{\"succeed\":true}"
                : string.IsNullOrWhiteSpace(message)
                    ? "{\"succeed\":false}"
                    : $"{{\"succeed\":false,\"message\":\"{EscapeJson(message)}\"}}";

            var buffer = Encoding.UTF8.GetBytes(payload);
            response.ContentLength64 = buffer.Length;
            await response.OutputStream.WriteAsync(buffer);
            response.OutputStream.Close();
        }

        private static string EscapeJson(string value)
        {
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private sealed class TapsiWebhookPayload
        {
            public WebhookOrderDetail? OrderDetail { get; set; }
            public List<WebhookItem> Items { get; set; } = new();
        }

        private sealed class WebhookOrderDetail
        {
            public string? Id { get; set; }
        }

        private sealed class WebhookItem
        {
            public string? RequestId { get; set; }
            public string? Sku { get; set; }
            public int? ChangeType { get; set; }
        }
    }
}
