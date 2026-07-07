using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using Newtonsoft.Json;
using SnappShopAdmin.Models;

namespace VWare.SnappShop.Client;

/// <summary>
/// Interactive OTP-based authentication leveraging SnappShopAdmin.LoginService.
/// Designed for console usage; prompts for mobile/otp if not supplied.
/// </summary>
public sealed class SnappShopOtpAuthProvider : ISnappShopAuthProvider
{
    private readonly SnappShopClientOptions _options;
    private string? _cachedToken;

    public SnappShopOtpAuthProvider(SnappShopClientOptions options)
    {
        _options = options;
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
        var pre = await SendPreLoginAsync(mobile);
        if (!pre)
            return null;

        Console.Write("Enter OTP code: ");
        var code = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(code))
        {
            Console.WriteLine("[SnappShopOtpAuthProvider] OTP code is required.");
            return null;
        }

        var token = await SendOtpLoginAsync(mobile, code);
        if (string.IsNullOrWhiteSpace(token))
            return null;

        _cachedToken = token;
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

    private string GetBaseUrl() => string.IsNullOrWhiteSpace(_options.BaseUrl) ? "https://apix.snappshop.ir" : _options.BaseUrl.TrimEnd('/');

    private async Task<bool> SendPreLoginAsync(string mobile)
    {
        var apiUrl = $"{GetBaseUrl()}/auth/v1/pre-login";
        using var client = new HttpClient();
        try
        {
            var model = new PreLoginModel { Mobile = mobile };
            var json = JsonConvert.SerializeObject(model);
            var req = new HttpRequestMessage(HttpMethod.Post, apiUrl)
            {
                Content = new StringContent(json, null, "application/json")
            };
            req.Headers.Add("User-Agent", string.IsNullOrWhiteSpace(_options.UserAgent)
                ? "REPLACE_WITH_UNIQUE_CODE"
                : _options.UserAgent);
            req.Headers.Add("referer", "https://seller.snappshop.ir/");
            req.Headers.Add("origin", "https://seller.snappshop.ir");
            var resp = await client.SendAsync(req);
            var body = await resp.Content.ReadAsStringAsync();
            if (resp.IsSuccessStatusCode)
            {
                return true;
            }

            Console.WriteLine("[SnappShopOtpAuthProvider] Pre-login failed: " + body);
            return false;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[SnappShopOtpAuthProvider] Pre-login exception: " + ex.Message);
            return false;
        }
    }

    private async Task<string?> SendOtpLoginAsync(string mobile, string code)
    {
        var apiUrl = $"{GetBaseUrl()}/auth/v1/otp-login";
        using var client = new HttpClient();
        try
        {
            var model = new OtpLoginModel { Mobile = mobile, Code = code };
            var json = JsonConvert.SerializeObject(model);
            var req = new HttpRequestMessage(HttpMethod.Post, apiUrl);
            req.Headers.Add("x-client-type", "seller");
            req.Headers.Add("User-Agent", string.IsNullOrWhiteSpace(_options.UserAgent)
                ? "REPLACE_WITH_UNIQUE_CODE"
                : _options.UserAgent);
            req.Headers.Add("referer", "https://seller.snappshop.ir/");
            req.Headers.Add("origin", "https://seller.snappshop.ir");
            req.Content = new StringContent(json, null, "application/json");

            var resp = await client.SendAsync(req);
            var body = await resp.Content.ReadAsStringAsync();
            if (resp.IsSuccessStatusCode)
            {
                var success = JsonConvert.DeserializeObject<ApiSuccessResponse<OtpLoginDataModel>>(body);
                return success?.Data?.Token;
            }

            var error = JsonConvert.DeserializeObject<ApiErrorResponse>(body);
            if (error != null)
            {
                var errs = string.Join(";", error.Errors.SelectMany(e => e.ErrorMessages));
                Console.WriteLine($"[SnappShopOtpAuthProvider] OTP login failed: {error.Message}; {errs}");
            }
            else
            {
                Console.WriteLine("[SnappShopOtpAuthProvider] OTP login failed: " + body);
            }

            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[SnappShopOtpAuthProvider] OTP login exception: " + ex.Message);
            return null;
        }
    }
}
