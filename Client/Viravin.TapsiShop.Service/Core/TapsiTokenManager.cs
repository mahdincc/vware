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
        private readonly ILogger _logger = Log.ForContext<TapsiTokenManager>();
        private readonly SemaphoreSlim _refreshLock = new SemaphoreSlim(1, 1);

        private string? _currentToken;
        private DateTimeOffset? _currentExpiry;

        public TapsiTokenManager(
            IOptions<SettingsViewModel> settings,
            IOptions<TapsiPricingOptions> pricingOptions,
            IHttpClientFactory httpClientFactory)
        {
            _settings = settings;
            _pricingOptions = pricingOptions;
            _httpClientFactory = httpClientFactory;
            _currentToken = _settings.Value.TapsiShopAuthorization;
            _logger.Information("Tapsi token manager initialized. InitialTokenPresent={HasToken}", !string.IsNullOrWhiteSpace(_currentToken));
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

                _logger.Information("Tapsi token refresh requested.");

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

                var response = await client.SendAsync(request, cancellationToken);
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    _logger.Error("Refresh token request unauthorized. Using fallback token from settings.");
                }
                response.EnsureSuccessStatusCode();

                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                var result = JsonSerializer.Deserialize<RefreshTokenResponse>(responseBody, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (result?.Success != true || result.Data?.Token == null)
                {
                    throw new InvalidOperationException("Failed to refresh Tapsi token: missing token in response.");
                }

                _currentToken = result.Data.Token;
                _currentExpiry = result.Data.ExpireDate ?? DateTimeOffset.UtcNow.AddHours(1);

                _logger.Information("Tapsi token refreshed. Expires at {ExpireDate}.", _currentExpiry);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi token refresh failed.");
                throw;
            }
            finally
            {
                _refreshLock.Release();
            }
        }

        private sealed class RefreshTokenRequest
        {
            public string? Token { get; set; }
            public string Name { get; set; } = "5";
            public bool RevokeCurrentToken { get; set; }
            public DateTime ExpiredAt { get; set; }
        }

        private sealed class RefreshTokenResponse
        {
            public bool Success { get; set; }
            public RefreshTokenResponseData? Data { get; set; }
        }

        private sealed class RefreshTokenResponseData
        {
            public string? Token { get; set; }
            public DateTimeOffset? ExpireDate { get; set; }
        }
    }
}
