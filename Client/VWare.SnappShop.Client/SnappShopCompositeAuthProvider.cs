using System.Threading;
using System.Threading.Tasks;

namespace VWare.SnappShop.Client;

/// <summary>
/// Tries primary provider; if it returns null and secondary is present, falls back.
/// </summary>
public sealed class SnappShopCompositeAuthProvider : ISnappShopAuthProvider
{
    private readonly ISnappShopAuthProvider _primary;
    private readonly ISnappShopAuthProvider _secondary;
    private bool _forceSecondary;

    public SnappShopCompositeAuthProvider(ISnappShopAuthProvider primary, ISnappShopAuthProvider secondary)
    {
        _primary = primary;
        _secondary = secondary;
    }

    public async Task EnsureAuthenticatedAsync(CancellationToken cancellationToken = default)
    {
        if (!_forceSecondary)
        {
            await _primary.EnsureAuthenticatedAsync(cancellationToken);
            var token = await _primary.GetAccessTokenAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(token))
                return;
        }

        // Fall back to secondary (OTP) if primary missing/disabled
        await _secondary.EnsureAuthenticatedAsync(cancellationToken);
    }

    public async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        if (!_forceSecondary)
        {
            var token = await _primary.GetAccessTokenAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(token))
                return token;
        }

        return await _secondary.GetAccessTokenAsync(cancellationToken);
    }

    public async Task HandleUnauthorizedAsync(string errorMessage, CancellationToken cancellationToken = default)
    {
        // Disable primary for subsequent calls and attempt OTP explicitly.
        _forceSecondary = true;
        await _secondary.HandleUnauthorizedAsync(errorMessage, cancellationToken);
    }

    public bool SupportsOtp => _primary.SupportsOtp || _secondary.SupportsOtp;
    public string? VendorId => _primary.VendorId ?? _secondary.VendorId;
    public string? ShopCode => _primary.ShopCode ?? _secondary.ShopCode;
    public string BaseUrl => string.IsNullOrWhiteSpace(_primary.BaseUrl) ? _secondary.BaseUrl : _primary.BaseUrl;
    public string? UserAgent => _primary.UserAgent ?? _secondary.UserAgent;
}
