using System.Threading;
using System.Threading.Tasks;

namespace VWare.SnappShop.Client;

public sealed class SnappShopTokenAuthProvider : ISnappShopAuthProvider
{
    private readonly SnappShopClientOptions _options;

    public SnappShopTokenAuthProvider(SnappShopClientOptions options)
    {
        _options = options;
    }

    public Task EnsureAuthenticatedAsync(CancellationToken cancellationToken = default)
    {
        // Token is assumed to be pre-configured; nothing to do.
        return Task.CompletedTask;
    }

    public Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        var token = string.IsNullOrWhiteSpace(_options.Token) ? null : _options.Token;
        return Task.FromResult(token);
    }

    public Task HandleUnauthorizedAsync(string errorMessage, CancellationToken cancellationToken = default)
    {
        // Token-only provider cannot self-recover; just no-op.
        return Task.CompletedTask;
    }

    public bool SupportsOtp => false;
    public string? VendorId => _options.VendorId;
    public string? ShopCode => _options.ShopCode;
    public string BaseUrl => string.IsNullOrWhiteSpace(_options.BaseUrl) ? "https://apix.snappshop.ir" : _options.BaseUrl.TrimEnd('/');
    public string? UserAgent => _options.UserAgent;
}
