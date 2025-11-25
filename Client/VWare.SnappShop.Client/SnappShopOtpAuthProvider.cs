using System;
using System.Threading;
using System.Threading.Tasks;
using SnappShopAdmin.Options;
using SnappShopAdmin.Services;

namespace VWare.SnappShop.Client;

/// <summary>
/// Interactive OTP-based authentication leveraging SnappShopAdmin.LoginService.
/// Designed for console usage; prompts for mobile/otp if not supplied.
/// </summary>
public sealed class SnappShopOtpAuthProvider : ISnappShopAuthProvider
{
    private readonly SnappShopClientOptions _options;
    private readonly LoginService _loginService;
    private string? _cachedToken;

    public SnappShopOtpAuthProvider(SnappShopClientOptions options)
    {
        _options = options;
        _loginService = new LoginService(new SnappShopOptions
        {
            BaseUrl = options.BaseUrl,
            Token = string.Empty,
            VendorId = options.VendorId ?? options.ShopCode ?? string.Empty
        });
    }

    public async Task EnsureAuthenticatedAsync(CancellationToken cancellationToken = default)
    {
        // Reuse GetAccessTokenAsync for acquiring token if missing.
        var token = await GetAccessTokenAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            Console.WriteLine("[SnappShopOtpAuthProvider] EnsureAuthenticatedAsync: token still null after OTP flow.");
        }
    }

    public async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(_cachedToken))
            return _cachedToken;

        Console.WriteLine("[SnappShopOtpAuthProvider] Starting OTP login flow...");
        var mobile = _options.OtpPhoneNumber;
        if (string.IsNullOrWhiteSpace(mobile))
        {
            Console.Write("Enter SnappShop mobile number for OTP login: ");
            mobile = Console.ReadLine();
        }

        if (string.IsNullOrWhiteSpace(mobile))
        {
            Console.WriteLine("[SnappShopOtpAuthProvider] Mobile number is required for OTP login.");
            return null;
        }

        Console.WriteLine("[SnappShopOtpAuthProvider] Sending pre-login request...");
        var pre = await _loginService.PreLoginAsync(mobile);
        if (pre == null || pre.IsFailed)
        {
            Console.WriteLine("[SnappShopOtpAuthProvider] Pre-login failed: " + string.Join(";", pre?.Errors ?? Array.Empty<string>()));
            return null;
        }

        Console.Write("Enter OTP code: ");
        var code = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(code))
        {
            Console.WriteLine("[SnappShopOtpAuthProvider] OTP code is required.");
            return null;
        }

        var otp = await _loginService.OtpLoginAsync(mobile, code);
        if (otp == null || otp.IsFailed || otp.Value == null)
        {
            Console.WriteLine("[SnappShopOtpAuthProvider] OTP login failed: " + string.Join(";", otp?.Errors ?? Array.Empty<string>()));
            return null;
        }

        _cachedToken = otp.Value.Token;
        Console.WriteLine("[SnappShopOtpAuthProvider] OTP login successful; token cached for this session.");
        return _cachedToken;
    }

    public Task HandleUnauthorizedAsync(string errorMessage, CancellationToken cancellationToken = default)
    {
        // For OTP provider, simply re-run EnsureAuthenticatedAsync to prompt again.
        return EnsureAuthenticatedAsync(cancellationToken);
    }

    public bool SupportsOtp => true;
    public string? VendorId => _options.VendorId;
    public string? ShopCode => _options.ShopCode;
    public string BaseUrl => string.IsNullOrWhiteSpace(_options.BaseUrl) ? "https://apix.snappshop.ir" : _options.BaseUrl.TrimEnd('/');
    public string? UserAgent => _options.UserAgent;
}
