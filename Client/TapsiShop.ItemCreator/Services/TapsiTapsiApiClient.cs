using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public class TapsiTapsiApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<TapsiTapsiApiClient> _logger;
        private string? _vendorToken;
        private readonly string _guestToken;
        private readonly string _clientName;
        private readonly string _clientVersion;
        private readonly string? _username;
        private readonly string? _password;
        private bool _hasTriedLoginOnce;
        private readonly object _authLock = new();

        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        private static readonly JsonSerializerOptions ResponseSerializerOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public TapsiTapsiApiClient(
            HttpClient httpClient,
            ILogger<TapsiTapsiApiClient> logger,
            IOptions<TapsiShopOptions> options)
        {
            _httpClient = httpClient;
            _logger = logger;

            var opts = options.Value;

            var vendorToken = Environment.GetEnvironmentVariable("TAPSI_SHOP_TOKEN");
            if (string.IsNullOrWhiteSpace(vendorToken))
            {
                vendorToken = opts.VendorToken;
                if (string.IsNullOrWhiteSpace(vendorToken) && !string.IsNullOrWhiteSpace(opts.Token))
                {
                    vendorToken = opts.Token;
                }
            }

            if (string.IsNullOrWhiteSpace(vendorToken))
            {
                _logger.LogInformation("Tapsi Shop vendor token is not configured; will attempt login when needed.");
            }
            else
            {
                _vendorToken = vendorToken;
            }

            var guestToken = Environment.GetEnvironmentVariable("TAPSI_SHOP_GUEST_TOKEN");
            if (string.IsNullOrWhiteSpace(guestToken))
            {
                guestToken = opts.GuestToken;
            }

            _guestToken = guestToken ?? string.Empty;

            _username = Environment.GetEnvironmentVariable("TAPSI_USERNAME");
            if (string.IsNullOrWhiteSpace(_username))
            {
                _username = opts.Username;
            }

            _password = Environment.GetEnvironmentVariable("TAPSI_PASSWORD");
            if (string.IsNullOrWhiteSpace(_password))
            {
                _password = opts.Password;
            }

            _clientName = string.IsNullOrWhiteSpace(opts.ClientName) ? "vendor.dartil.com" : opts.ClientName;
            _clientVersion = string.IsNullOrWhiteSpace(opts.ClientVersion) ? "0.1.142" : opts.ClientVersion;

            if (_httpClient.BaseAddress == null)
            {
                if (string.IsNullOrWhiteSpace(opts.BaseUrl))
                {
                    throw new InvalidOperationException("Tapsi Shop BaseUrl is not configured.");
                }

                _httpClient.BaseAddress = new Uri(opts.BaseUrl);
            }
        }

        public async Task<TapsiCreateItemsResult> CreateItemsAsync(TapsiCreateItemRequest request, CancellationToken cancellationToken = default)
        {
            if (request.Items.Count == 0)
            {
                _logger.LogWarning("CreateItemsAsync called with no items.");
                return new TapsiCreateItemsResult
                {
                    Success = false,
                    StatusCode = 0
                };
            }

            _hasTriedLoginOnce = false;

            _logger.LogInformation("Sending create items request with {Count} item(s): {Items}", request.Items.Count, string.Join(", ", request.Items.Select(i => $"{i.SourceSimpleProductId}:{i.FinalPrice}")));

            if (!await EnsureVendorTokenAsync(_logger, cancellationToken))
            {
                _logger.LogError("Unable to obtain a vendor token; aborting create items call.");
                return new TapsiCreateItemsResult
                {
                    Success = false,
                    StatusCode = (int)HttpStatusCode.Unauthorized,
                    Messages = new[] { "vendor token unavailable" }
                };
            }

            HttpResponseMessage? response = null;
            try
            {
                response = await SendCreateItemsRequestAsync(request, cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    var unauthorizedBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    _logger.LogWarning("Tapsi create items returned 401 Unauthorized. Body: {Body}", unauthorizedBody);

                    if (_hasTriedLoginOnce)
                    {
                        _logger.LogError("Tapsi API returned 401 Unauthorized even after login attempt; aborting.");
                        return new TapsiCreateItemsResult
                        {
                            Success = false,
                            StatusCode = (int)response.StatusCode,
                            RawBody = unauthorizedBody,
                            Messages = new[] { "unauthorized" }
                        };
                    }

                    _hasTriedLoginOnce = true;
                    response.Dispose();
                    response = null;

                    var refreshed = await RefreshVendorTokenFromLoginAsync(_logger, cancellationToken);
                    if (!refreshed || string.IsNullOrWhiteSpace(_vendorToken))
                    {
                        _logger.LogError("Failed to refresh vendor token after 401; aborting create items.");
                        return new TapsiCreateItemsResult
                        {
                            Success = false,
                            StatusCode = (int)HttpStatusCode.Unauthorized,
                            RawBody = unauthorizedBody,
                            Messages = new[] { "unauthorized" }
                        };
                    }

                    _logger.LogInformation("Retrying create items after refreshing vendor token.");
                    response = await SendCreateItemsRequestAsync(request, cancellationToken);
                }

                if (response.StatusCode == HttpStatusCode.Unauthorized && _hasTriedLoginOnce)
                {
                    var retryUnauthorizedBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    _logger.LogError("Tapsi API returned 401 Unauthorized even after login retry; aborting.");
                    return new TapsiCreateItemsResult
                    {
                        Success = false,
                        StatusCode = (int)HttpStatusCode.Unauthorized,
                        RawBody = retryUnauthorizedBody,
                        Messages = new[] { "unauthorized" }
                    };
                }

                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogInformation("Tapsi create items response. StatusCode: {StatusCode}, Body: {Body}", response.StatusCode, body);

                TapsiCreateItemsResponse? parsed = null;
                try
                {
                    parsed = JsonSerializer.Deserialize<TapsiCreateItemsResponse>(body, ResponseSerializerOptions);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to parse Tapsi create items response body.");
                }

                var result = new TapsiCreateItemsResult
                {
                    StatusCode = (int)response.StatusCode,
                    Success = parsed?.Success ?? response.IsSuccessStatusCode,
                    FailedToCloneProductsIdList = parsed?.Data?.FailedToCloneProductsIdList?.ToArray() ?? Array.Empty<string>(),
                    SuccessfullyCloneProductsIdList = parsed?.Data?.SuccessfullyCloneProductsIdList?.ToArray() ?? Array.Empty<string>(),
                    ExceptionsMessages = parsed?.Data?.ExceptionsMessages,
                    Messages = parsed?.Messages?.Select(m => m.Message ?? string.Empty).Where(m => !string.IsNullOrWhiteSpace(m)).ToArray() ?? Array.Empty<string>(),
                    RawBody = body
                };

                if (parsed != null && parsed.Success == false)
                {
                    _logger.LogError("Tapsi create items logical failure. StatusCode: {StatusCode}, Success: {Success}, Messages: {Messages}", response.StatusCode, parsed.Success, string.Join(" | ", parsed.Messages?.Select(m => m.Message) ?? Enumerable.Empty<string>()));
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Create items failed with status {StatusCode}. Body: {Body}", response.StatusCode, body);
                }
                else
                {
                    _logger.LogInformation("Create items succeeded with status code {StatusCode}.", response.StatusCode);
                }

                return result;
            }
            finally
            {
                response?.Dispose();
            }
        }

        private async Task<HttpResponseMessage> SendCreateItemsRequestAsync(TapsiCreateItemRequest request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_vendorToken))
            {
                throw new InvalidOperationException("Vendor token is not available for create items request.");
            }

            var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/Web/Catalog/vendors/wants-sell-too");
            ApplyDefaultHeaders(httpRequest, _vendorToken!);

            var payload = JsonSerializer.Serialize(request, SerializerOptions);
            httpRequest.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            return await _httpClient.SendAsync(httpRequest, cancellationToken);
        }

        private async Task<bool> EnsureVendorTokenAsync(ILogger logger, CancellationToken cancellationToken = default)
        {
            if (!string.IsNullOrWhiteSpace(_vendorToken))
            {
                return true;
            }

            return await RefreshVendorTokenFromLoginAsync(logger, cancellationToken);
        }

        private async Task<bool> RefreshVendorTokenFromLoginAsync(ILogger logger, CancellationToken cancellationToken = default)
        {
            lock (_authLock)
            {
                if (!string.IsNullOrWhiteSpace(_vendorToken))
                {
                    return true;
                }
            }

            logger.LogInformation("No valid vendor token; attempting Tapsi vendor login via tapsi_shop_login.py...");

            var pythonExe = Environment.GetEnvironmentVariable("TAPSI_PYTHON_PATH");
            if (string.IsNullOrWhiteSpace(pythonExe))
            {
                pythonExe = "python";
            }

            var workingDirectory = ResolveScriptWorkingDirectory("tapsi_shop_login.py", out var scriptFullPath);
            if (scriptFullPath == null)
            {
                logger.LogError("Login helper script tapsi_shop_login.py not found in expected locations.");
                return false;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = pythonExe,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = workingDirectory
            };

            startInfo.ArgumentList.Add("tapsi_shop_login.py");

            if (!string.IsNullOrWhiteSpace(_username))
            {
                startInfo.Environment["TAPSI_USERNAME"] = _username;
            }

            if (!string.IsNullOrWhiteSpace(_password))
            {
                startInfo.Environment["TAPSI_PASSWORD"] = _password;
            }

            using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };

            var stdoutBuilder = new StringBuilder();
            var stderrBuilder = new StringBuilder();

            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data != null)
                {
                    stdoutBuilder.AppendLine(e.Data);
                }
            };

            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data != null)
                {
                    stderrBuilder.AppendLine(e.Data);
                }
            };

            if (!process.Start())
            {
                logger.LogError("Failed to start tapsi_shop_login.py process.");
                return false;
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            const int timeoutMs = 60_000;
            var waitForExitTask = process.WaitForExitAsync(cancellationToken);
            var completedTask = await Task.WhenAny(waitForExitTask, Task.Delay(timeoutMs, cancellationToken));
            var timedOut = completedTask != waitForExitTask;

            if (timedOut)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (Exception killEx)
                {
                    logger.LogWarning(killEx, "Failed to kill tapsi_shop_login.py process after timeout.");
                }

                logger.LogError("tapsi_shop_login.py timed out after {TimeoutMs} ms.", timeoutMs);
                return false;
            }

            await waitForExitTask;
            process.WaitForExit();

            var exitCode = process.ExitCode;
            var stderr = stderrBuilder.ToString().Trim();

            logger.LogInformation("tapsi_shop_login.py exited with code {ExitCode}.", exitCode);
            if (!string.IsNullOrWhiteSpace(stderr))
            {
                logger.LogInformation("tapsi_shop_login.py stderr:\n{Stderr}", stderr);
            }

            if (exitCode != 0)
            {
                logger.LogError("Failed to run tapsi_shop_login.py (exit code {ExitCode}).", exitCode);
                return false;
            }

            logger.LogInformation("Reloading auth-token from vendor_session_cookies.json after login helper.");
            var newToken = TryReadVendorTokenFromCookies(logger, workingDirectory);
            if (string.IsNullOrWhiteSpace(newToken))
            {
                logger.LogError("No auth-token found in vendor_session_cookies.json after login helper; cannot call vendorgw API.");
                return false;
            }

            lock (_authLock)
            {
                _vendorToken = newToken;
            }

            logger.LogInformation("Successfully refreshed vendor token from vendor_session_cookies.json.");
            return true;
        }

        private string? TryReadVendorTokenFromCookies(ILogger logger, string workingDirectory)
        {
            try
            {
                var cookiePath = Path.Combine(workingDirectory, "vendor_session_cookies.json");
                if (!File.Exists(cookiePath))
                {
                    logger.LogWarning("vendor_session_cookies.json not found after login; cannot refresh token.");
                    return null;
                }

                var content = File.ReadAllText(cookiePath, Encoding.UTF8);
                var cookies = JsonSerializer.Deserialize<List<VendorCookie>>(content, ResponseSerializerOptions);
                if (cookies == null)
                {
                    logger.LogWarning("Failed to parse vendor_session_cookies.json.");
                    return null;
                }

                var authCookie = cookies.FirstOrDefault(
                    c =>
                        c != null &&
                        string.Equals(c.Name, "auth-token", StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrWhiteSpace(c.Domain) ||
                         string.Equals(c.Domain, "vendorgw.tapsi.shop", StringComparison.OrdinalIgnoreCase)));

                if (authCookie == null || string.IsNullOrWhiteSpace(authCookie.Value))
                {
                    logger.LogWarning("Cookie 'auth-token' not found in vendor_session_cookies.json.");
                    return null;
                }

                var token = SanitizeBearerToken(authCookie.Value);
                if (string.IsNullOrWhiteSpace(token))
                {
                    logger.LogWarning("Cookie 'auth-token' contained an empty token value.");
                    return null;
                }

                logger.LogInformation("Loaded auth-token from vendor_session_cookies.json.");
                return token;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to read vendor token from vendor_session_cookies.json.");
                return null;
            }
        }

        private string ResolveScriptWorkingDirectory(string scriptName, out string? scriptFullPath)
        {
            var workingDirectory = Directory.GetCurrentDirectory();
            var candidate = Path.Combine(workingDirectory, scriptName);
            if (File.Exists(candidate))
            {
                scriptFullPath = candidate;
                return workingDirectory;
            }

            var fallbackDirectory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
            var fallbackCandidate = Path.Combine(fallbackDirectory, scriptName);
            if (File.Exists(fallbackCandidate))
            {
                _logger.LogInformation(
                    "{Script} not found in current directory {CurrentDir}. Using fallback directory {FallbackDir}.",
                    scriptName,
                    workingDirectory,
                    fallbackDirectory);
                scriptFullPath = fallbackCandidate;
                return fallbackDirectory;
            }

            scriptFullPath = null;
            return workingDirectory;
        }

        public async Task<TapsiProductDetailResult> GetProductDetailAsync(string hsin, string storeId, CancellationToken cancellationToken = default)
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Get, $"/Web/Catalog/product/{hsin}?storeId={Uri.EscapeDataString(storeId)}");
            if (string.IsNullOrWhiteSpace(_guestToken))
            {
                var errorMessage = $"Guest token is not configured. Cannot call product detail endpoint for HSIN={hsin}, StoreId={storeId}.";
                _logger.LogError(errorMessage);
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = errorMessage,
                    IsGuestTokenMissing = true
                };
            }

            ApplyDefaultHeaders(httpRequest, _guestToken);

            _logger.LogInformation("Requesting product detail for HSIN={Hsin}, StoreId={StoreId}.", hsin, storeId);

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Failed to fetch product detail for HSIN={Hsin}, StoreId={StoreId}.", hsin, storeId);
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    IsNetworkFailure = true,
                    Error = $"network-error: {ex.Message}"
                };
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to load product detail for HSIN={Hsin}, StoreId={StoreId}. Status={StatusCode}, Body={Body}", hsin, storeId, response.StatusCode, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = $"status: {(int)response.StatusCode} {response.ReasonPhrase}. Body: {Truncate(body)}"
                };
            }

            TapsiProductDetailResponse? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<TapsiProductDetailResponse>(body, ResponseSerializerOptions);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse product detail for HSIN={Hsin}, StoreId={StoreId}. Body={Body}", hsin, storeId, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = $"parse-error: {ex.Message}"
                };
            }

            if (parsed?.Success != true)
            {
                _logger.LogWarning("Product detail indicated failure for HSIN={Hsin}, StoreId={StoreId}. Body={Body}", hsin, storeId, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = "api indicated failure"
                };
            }

            var product = parsed.Data?.UniqueProducts?.FirstOrDefault();
            if (product == null)
            {
                _logger.LogWarning("Product detail missing uniqueProducts for HSIN={Hsin}, StoreId={StoreId}. Body={Body}", hsin, storeId, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = "missing product information"
                };
            }

            if (string.IsNullOrWhiteSpace(product.Id) || product.FinalPrice == null)
            {
                _logger.LogWarning("Product detail missing id or finalPrice for HSIN={Hsin}, StoreId={StoreId}. Body={Body}", hsin, storeId, Truncate(body));
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = "product detail missing id or final price"
                };
            }

            return new TapsiProductDetailResult
            {
                IsSuccess = true,
                SourceSimpleProductId = product.Id,
                BaseFinalPrice = product.FinalPrice.Value
            };
        }

        private void ApplyDefaultHeaders(HttpRequestMessage httpRequest, string token)
        {
            var sanitizedToken = SanitizeBearerToken(token);
            if (string.IsNullOrWhiteSpace(sanitizedToken))
            {
                throw new InvalidOperationException("Bearer token is empty; cannot build authorization header.");
            }

            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanitizedToken);
            httpRequest.Headers.TryAddWithoutValidation("client-name", _clientName);
            httpRequest.Headers.TryAddWithoutValidation("client-version", _clientVersion);
            if (!httpRequest.Headers.Accept.Any())
            {
                httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            }
        }

        private static string Truncate(string value, int maxLength = 500)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            return value.Length <= maxLength ? value : value.Substring(0, maxLength) + "...";
        }

        private sealed class VendorCookie
        {
            public string? Name { get; set; }

            public string? Value { get; set; }

            public string? Domain { get; set; }
        }

        private static string SanitizeBearerToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return string.Empty;
            }

            var trimmed = token.Trim();
            const string bearerPrefix = "Bearer ";
            if (trimmed.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return trimmed.Substring(bearerPrefix.Length).Trim();
            }

            return trimmed;
        }
    }
}
