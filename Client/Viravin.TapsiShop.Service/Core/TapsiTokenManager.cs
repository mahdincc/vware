using Domains.ViewModels.TapsiShop;
using Microsoft.Extensions.Options;
using Serilog;
using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiTokenManager
    {
        private const string RefreshEndpoint = "https://vendorgw.tapsi.shop/Web/Hub/vendors/v1/refresh-token";

        private readonly IOptions<SettingsViewModel> _settings;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ITapsiTokenStore _tokenStore;
        private readonly ILogger _logger = Log.ForContext<TapsiTokenManager>();
        private readonly SemaphoreSlim _refreshLock = new SemaphoreSlim(1, 1);

        private string? _currentToken;
        private DateTimeOffset? _currentExpiry;

        public TapsiTokenManager(
            IOptions<SettingsViewModel> settings,
            IOptions<TapsiPricingOptions> pricingOptions,
            IHttpClientFactory httpClientFactory,
            ITapsiTokenStore tokenStore)
        {
            _settings = settings;
            _pricingOptions = pricingOptions;
            _httpClientFactory = httpClientFactory;
            _tokenStore = tokenStore ?? new NullTapsiTokenStore();

            if (_tokenStore.TryLoad(out var snapshot))
            {
                _currentToken = snapshot.Token;
                _currentExpiry = snapshot.ExpiresAt;
                _logger.Information(
                    "Tapsi token manager initialized from store. TokenPresent={HasToken}, ExpiresAt={ExpiresAt}",
                    !string.IsNullOrWhiteSpace(_currentToken),
                    _currentExpiry);
            }
            else
            {
                _currentToken = _settings.Value.TapsiShopAuthorization;
                _logger.Information("Tapsi token manager initialized. InitialTokenPresent={HasToken}", !string.IsNullOrWhiteSpace(_currentToken));
            }
        }

        public async Task<string> GetValidTokenAsync(CancellationToken cancellationToken = default)
        {
            if (NeedsRefresh())
            {
                await RefreshTokenAsync(cancellationToken);
            }
            else
            {
                _logger.Information("Tapsi token cache hit. ExpiresAt={ExpireDate}", _currentExpiry);
            }

            if (string.IsNullOrWhiteSpace(_currentToken))
            {
                throw new InvalidOperationException("Tapsi token is not available after refresh attempt.");
            }

            _logger.Information("Tapsi token ready for use. ExpiresAt={ExpireDate}", _currentExpiry);
            return _currentToken;
        }

        public Task HandleUnauthorizedAsync()
        {
            _currentExpiry = DateTimeOffset.MinValue;
            _logger.Information("Tapsi token marked as unauthorized. Will refresh on next request.");
            return Task.CompletedTask;
        }

        private bool NeedsRefresh()
        {
            if (string.IsNullOrWhiteSpace(_currentToken))
            {
                return true;
            }

            if (!_currentExpiry.HasValue)
            {
                return true;
            }

            return _currentExpiry.Value <= DateTimeOffset.UtcNow.AddDays(1);
        }

        private async Task RefreshTokenAsync(CancellationToken cancellationToken)
        {
            await _refreshLock.WaitAsync(cancellationToken);
            try
            {
                if (!NeedsRefresh())
                {
                    return;
                }

                _logger.Information("Tapsi token refresh requested. Endpoint={Endpoint}, Name={Name}, RevokeCurrentToken={RevokeCurrentToken}, ExpiredAt={ExpiredAt}",
                    RefreshEndpoint,
                    _pricingOptions.Value.TokenName,
                    false,
                    DateTimeOffset.UtcNow.AddMonths(1).UtcDateTime);

                var requestBody = new RefreshTokenRequest
                {
                    Token = _currentToken ?? _settings.Value.TapsiShopAuthorization,
                    Name = _pricingOptions.Value.TokenName,
                    RevokeCurrentToken = false,
                    ExpiredAt = DateTimeOffset.UtcNow.AddMonths(1).UtcDateTime
                };

                var client = _httpClientFactory.CreateClient(nameof(TapsiTokenManager));
                var request = new HttpRequestMessage(HttpMethod.Post, RefreshEndpoint)
                {
                    Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json")
                };

                request.Headers.Add("accept", "text/plain");
                request.Headers.Add("client-name", "Swagger on HIT.Hastim.Hub.Endpoints.WebApi");
                request.Headers.Add("client-version", "1.0.0.0");
                request.Headers.Add("TapsiShop.Hub.Authorization", requestBody.Token ?? _settings.Value.TapsiShopAuthorization);

                var response = await client.SendAsync(request, cancellationToken);
                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

                _logger.Information("Tapsi token refresh HTTP response. StatusCode={StatusCode}, Body={Body}", response.StatusCode, responseBody);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    _logger.Error("Refresh token request unauthorized (401). Using fallback token from settings.");
                    return;
                }

                if (response.StatusCode == HttpStatusCode.BadRequest)
                {
                    _logger.Error("Tapsi refresh-token failed with 400 Bad Request. ResponseBody={Body}", responseBody);
                    return;
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.Error("Tapsi refresh-token failed. StatusCode={StatusCode}. ResponseBody={Body}", response.StatusCode, responseBody);
                    return;
                }

                var result = JsonSerializer.Deserialize<RefreshTokenResponse>(responseBody, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (result?.Success != true || result.Data?.Token == null)
                {
                    _logger.Error("Failed to refresh Tapsi token: missing token in response. RawBody={Body}", responseBody);
                    return;
                }

                _currentToken = result.Data.Token;

                // Robustly handle expiry date: if missing or invalid, use conservative short expiry
                if (result.Data.ExpireDate.HasValue)
                {
                    // Ensure we store as UTC for consistent comparisons with DateTimeOffset.UtcNow
                    _currentExpiry = result.Data.ExpireDate.Value.ToUniversalTime();
                    _logger.Information("Tapsi token refreshed. Expires at {ExpireDate} (UTC).", _currentExpiry);
                }
                else
                {
                    // Conservative fallback: short expiry to avoid auth failures from stale tokens
                    _currentExpiry = DateTimeOffset.UtcNow.AddHours(1);
                    _logger.Warning(
                        "Tapsi token refresh response missing ExpireDate. Using conservative fallback: {ExpireDate} (UTC). " +
                        "This may indicate an API change.",
                        _currentExpiry);
                }

                if (!string.IsNullOrWhiteSpace(_currentToken))
                {
                    _tokenStore.Save(new TapsiTokenSnapshot
                    {
                        Token = _currentToken,
                        ExpiresAt = _currentExpiry
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi token refresh failed.");
            }
            finally
            {
                _refreshLock.Release();
            }
        }

        private sealed class RefreshTokenRequest
        {
            [System.Text.Json.Serialization.JsonPropertyName("token")]
            public string? Token { get; set; }

            [System.Text.Json.Serialization.JsonPropertyName("name")]
            public string Name { get; set; } = "5";

            [System.Text.Json.Serialization.JsonPropertyName("revokeCurrentToken")]
            public bool RevokeCurrentToken { get; set; }

            [System.Text.Json.Serialization.JsonPropertyName("expiredAt")]
            public DateTime ExpiredAt { get; set; }
        }

        private sealed class RefreshTokenResponse
        {
            [System.Text.Json.Serialization.JsonPropertyName("success")]
            public bool Success { get; set; }

            [System.Text.Json.Serialization.JsonPropertyName("data")]
            public RefreshTokenResponseData? Data { get; set; }
        }

        private sealed class RefreshTokenResponseData
        {
            [System.Text.Json.Serialization.JsonPropertyName("token")]
            public string? Token { get; set; }

            [System.Text.Json.Serialization.JsonPropertyName("expireDate")]
            public DateTimeOffset? ExpireDate { get; set; }
        }
    }
}
