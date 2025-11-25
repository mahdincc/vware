using System.Threading;
using System.Threading.Tasks;

namespace VWare.SnappShop.Client;

public interface ISnappShopAuthProvider
{
    /// <summary>
    /// Ensures authentication state is ready (token/session acquired) before calling APIs.
    /// </summary>
    Task EnsureAuthenticatedAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns an access token if available (may trigger auth in EnsureAuthenticatedAsync).
    /// </summary>
    Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Invoked when an API call returns an unauthorized/login-required error.
    /// </summary>
    Task HandleUnauthorizedAsync(string errorMessage, CancellationToken cancellationToken = default);

    /// <summary>
    /// True when this provider can perform OTP/interactive login.
    /// </summary>
    bool SupportsOtp { get; }

    string? VendorId { get; }
    string? ShopCode { get; }
    string BaseUrl { get; }
    string? UserAgent { get; }
}
