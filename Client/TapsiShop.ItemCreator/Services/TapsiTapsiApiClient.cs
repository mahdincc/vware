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
        private const string LoginScriptName = "tapsi_shop_login.py";
        private const string CookieFileName = "vendor_session_cookies.json";

        private readonly ILogger<TapsiTapsiApiClient> _logger;
        private readonly string _guestToken;
        private readonly string _clientName;
        private readonly string _clientVersion;
        private readonly string? _username;
        private readonly string? _password;
        private readonly Uri _vendorBaseUri;
        private readonly string _loginScriptWorkingDirectory;
        private readonly string? _loginScriptFullPath;
        private readonly string _cookieFilePath;
        private bool _hasTriedLoginOnce;
        private readonly object _authLock = new();

        private HttpClient _httpClient;
        private CookieContainer _cookieContainer;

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
            ILogger<TapsiTapsiApiClient> logger,
            IOptions<TapsiShopOptions> options)
        {
            _logger = logger;

            var opts = options.Value;
            if (string.IsNullOrWhiteSpace(opts.BaseUrl))
            {
                throw new InvalidOperationException("Tapsi Shop BaseUrl is not configured.");
            }

            _vendorBaseUri = new Uri(opts.BaseUrl);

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

            _loginScriptWorkingDirectory = ResolveScriptWorkingDirectory(LoginScriptName, out _loginScriptFullPath);
            _cookieFilePath = Path.Combine(_loginScriptWorkingDirectory, CookieFileName);

            _cookieContainer = new CookieContainer();
            _httpClient = CreateHttpClientWithCookies(_cookieContainer);

            // Try to preload cookies if the file already exists.
            ReloadCookiesFromFile(_logger);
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

            if (!await EnsureVendorCookiesAsync(_logger, cancellationToken))
            {
                _logger.LogError("Unable to load vendor cookies; aborting create items call.");
                return new TapsiCreateItemsResult
                {
                    Success = false,
                    StatusCode = (int)HttpStatusCode.Unauthorized,
                    Messages = new[] { "vendor cookies unavailable" }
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
                        _logger.LogError("Still unauthorized after cookie refresh; giving up.");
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

                    var refreshed = await RefreshCookiesFromLoginAsync(_logger, cancellationToken);
                    if (!refreshed)
                    {
                        _logger.LogError("Failed to refresh cookies after 401; aborting create items.");
                        return new TapsiCreateItemsResult
                        {
                            Success = false,
                            StatusCode = (int)HttpStatusCode.Unauthorized,
                            RawBody = unauthorizedBody,
                            Messages = new[] { "unauthorized" }
                        };
                    }

                    _logger.LogInformation("Retrying create items after refreshing cookies.");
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
            var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/Web/Catalog/vendors/wants-sell-too");
            ApplyDefaultHeaders(httpRequest, bearerToken: null);

            var payload = JsonSerializer.Serialize(request, SerializerOptions);
            httpRequest.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            return await _httpClient.SendAsync(httpRequest, cancellationToken);
        }

        private async Task<bool> EnsureVendorCookiesAsync(ILogger logger, CancellationToken cancellationToken = default)
        {
            lock (_authLock)
            {
                if (HasVendorCookies(_cookieContainer))
                {
                    return true;
                }
            }

            if (ReloadCookiesFromFile(logger))
            {
                return true;
            }

            logger.LogInformation("No valid Tapsi cookies found; invoking login helper.");
            var loginSuccess = await RunLoginHelperAsync(logger, cancellationToken);
            if (!loginSuccess)
            {
                return false;
            }

            return ReloadCookiesFromFile(logger);
        }

        private async Task<bool> RefreshCookiesFromLoginAsync(ILogger logger, CancellationToken cancellationToken = default)
        {
            logger.LogInformation("Received 401 from vendorgw; invoking login helper and reloading cookies.");
            var loginSuccess = await RunLoginHelperAsync(logger, cancellationToken);
            if (!loginSuccess)
            {
                return false;
            }

            return ReloadCookiesFromFile(logger);
        }

        private bool ReloadCookiesFromFile(ILogger logger)
        {
            var container = LoadCookiesFromJson(logger, _cookieFilePath);
            if (!HasVendorCookies(container))
            {
                logger.LogWarning("Cookie file {Path} contained no cookies for {Domain}.", _cookieFilePath, _vendorBaseUri.Host);
                return false;
            }

            ReplaceHttpClient(container);
            return true;
        }

        private CookieContainer LoadCookiesFromJson(ILogger logger, string cookieFilePath)
        {
            var container = new CookieContainer();

            if (!File.Exists(cookieFilePath))
            {
                logger.LogWarning("Cookie file {Path} not found; no cookies loaded.", cookieFilePath);
                return container;
            }

            try
            {
                var json = File.ReadAllText(cookieFilePath, Encoding.UTF8);
                var cookies = JsonSerializer.Deserialize<List<CookieDto>>(json, ResponseSerializerOptions);

                if (cookies == null || cookies.Count == 0)
                {
                    logger.LogWarning("Cookie file {Path} contained no cookies.", cookieFilePath);
                    return container;
                }

                foreach (var c in cookies)
                {
                    if (string.IsNullOrWhiteSpace(c.Domain) || string.IsNullOrWhiteSpace(c.Name))
                    {
                        continue;
                    }

                    try
                    {
                        var domain = c.Domain.Trim();
                        if (domain.StartsWith("."))
                        {
                            domain = domain.Substring(1);
                        }

                        var cookie = new Cookie(c.Name, c.Value ?? string.Empty, c.Path ?? "/", domain)
                        {
                            Secure = c.Secure,
                            HttpOnly = c.HttpOnly
                        };

                        container.Add(cookie);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to add cookie {Name} for domain {Domain}", c.Name, c.Domain);
                    }
                }

                var domains = cookies.Select(c => c.Domain).Where(d => !string.IsNullOrWhiteSpace(d)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                logger.LogInformation("Loaded {Count} cookies into CookieContainer. Domains: {Domains}", cookies.Count, string.Join(", ", domains));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to load cookies from {Path}", cookieFilePath);
            }

            return container;
        }

        private bool HasVendorCookies(CookieContainer container)
        {
            try
            {
                var cookies = container.GetCookies(_vendorBaseUri);
                return cookies != null && cookies.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        private HttpClient CreateHttpClientWithCookies(CookieContainer cookieContainer)
        {
            var handler = new HttpClientHandler
            {
                CookieContainer = cookieContainer,
                UseCookies = true,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };

            var client = new HttpClient(handler)
            {
                BaseAddress = _vendorBaseUri
            };

            return client;
        }

        private void ReplaceHttpClient(CookieContainer container)
        {
            var newClient = CreateHttpClientWithCookies(container);
            var oldClient = Interlocked.Exchange(ref _httpClient, newClient);
            _cookieContainer = container;
            oldClient?.Dispose();
        }

        private async Task<bool> RunLoginHelperAsync(ILogger logger, CancellationToken cancellationToken = default)
        {
            var pythonExe = Environment.GetEnvironmentVariable("TAPSI_PYTHON_PATH");
            if (string.IsNullOrWhiteSpace(pythonExe))
            {
                pythonExe = "python";
            }

            if (_loginScriptFullPath == null)
            {
                logger.LogError("Login helper script {Script} not found in expected locations.", LoginScriptName);
                return false;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = pythonExe,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = _loginScriptWorkingDirectory
            };

            startInfo.ArgumentList.Add(LoginScriptName);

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
                logger.LogError("Failed to start {Script}.", LoginScriptName);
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
                    logger.LogWarning(killEx, "Failed to kill {Script} process after timeout.", LoginScriptName);
                }

                logger.LogError("{Script} timed out after {TimeoutMs} ms.", LoginScriptName, timeoutMs);
                return false;
            }

            await waitForExitTask;
            process.WaitForExit();

            var exitCode = process.ExitCode;
            var stderr = stderrBuilder.ToString().Trim();
            var stdout = stdoutBuilder.ToString().Trim();

            logger.LogInformation("{Script} exited with code {ExitCode}.", LoginScriptName, exitCode);
            if (!string.IsNullOrWhiteSpace(stderr))
            {
                logger.LogInformation("{Script} stderr:\n{Stderr}", LoginScriptName, stderr);
            }

            if (!string.IsNullOrWhiteSpace(stdout))
            {
                logger.LogInformation("{Script} stdout:\n{Stdout}", LoginScriptName, stdout);
            }

            if (exitCode != 0)
            {
                logger.LogError("{Script} failed with exit code {ExitCode}.", LoginScriptName, exitCode);
                return false;
            }

            return true;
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

        private void ApplyDefaultHeaders(HttpRequestMessage httpRequest, string? bearerToken)
        {
            if (!string.IsNullOrWhiteSpace(bearerToken))
            {
                var sanitizedToken = SanitizeBearerToken(bearerToken);
                if (!string.IsNullOrWhiteSpace(sanitizedToken))
                {
                    httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanitizedToken);
                }
            }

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

        private sealed class CookieDto
        {
            public string? Domain { get; set; }

            public string? Name { get; set; }

            public string? Value { get; set; }

            public string? Path { get; set; }

            public bool Secure { get; set; }

            public bool HttpOnly { get; set; }

            public long? Expiry { get; set; }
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
