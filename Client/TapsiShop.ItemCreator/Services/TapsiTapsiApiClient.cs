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
        public sealed record LoginHelperResult(
            bool Success,
            bool TimedOut,
            int? ExitCode,
            string Stdout,
            string Stderr,
            string Executable,
            string ScriptPath,
            string WorkingDirectory,
            string Command);

        public sealed record LoginRefreshResult(
            bool Success,
            int LoadedCookieCount,
            string Domains,
            string? ErrorMessage,
            LoginHelperResult? Diagnostics);

        private const int LoginHelperTimeoutMs = 300_000;
        private const string LoginScriptName = "tapsi_shop_login.py";
        private const string CookieFileName = "vendor_session_cookies.json";

        private readonly ILogger<TapsiTapsiApiClient> _logger;
        private readonly string _guestToken;
        private readonly string _clientName;
        private readonly string _clientVersion;
        private readonly Uri _publicBaseUri;
        private readonly string _publicClientName;
        private readonly string _publicClientVersion;
        private readonly string _publicAuthToken;
        private readonly string? _vendorUserName;
        private readonly string? _vendorPassword;
        private readonly Uri _vendorBaseUri;
        private string? _accessToken;
        private readonly string _loginScriptWorkingDirectory;
        private readonly string? _loginScriptFullPath;
        private readonly string _cookieFilePath;
        private bool _hasTriedLoginOnce;
        private readonly object _authLock = new();

        private HttpClient _httpClient;
        private CookieContainer _cookieContainer;

        public CookieContainer CookieContainer => _cookieContainer;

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

            _vendorUserName = Environment.GetEnvironmentVariable("TAPSI_USERNAME");
            if (string.IsNullOrWhiteSpace(_vendorUserName))
            {
                _vendorUserName = opts.VendorUserName;
            }

            _vendorPassword = Environment.GetEnvironmentVariable("TAPSI_PASSWORD");
            if (string.IsNullOrWhiteSpace(_vendorPassword))
            {
                _vendorPassword = opts.VendorPassword;
            }

            _clientName = string.IsNullOrWhiteSpace(opts.ClientName) ? "vendor.dartil.com" : opts.ClientName;
            _clientVersion = string.IsNullOrWhiteSpace(opts.ClientVersion) ? "0.1.142" : opts.ClientVersion;
            var publicBase = !string.IsNullOrWhiteSpace(opts.PublicBaseAddress)
                ? opts.PublicBaseAddress
                : opts.PublicBaseUrl;
            _publicBaseUri = new Uri(string.IsNullOrWhiteSpace(publicBase) ? "https://qcommercegw.tapsi.shop" : publicBase);

            _publicClientName = string.IsNullOrWhiteSpace(opts.PublicSearchClientName)
                ? "qcommerce.tapsi.shop"
                : opts.PublicSearchClientName;

            _publicClientVersion = string.IsNullOrWhiteSpace(opts.PublicSearchClientVersion)
                ? "0.1.38"
                : opts.PublicSearchClientVersion;

            var publicAuthToken = _guestToken;
            if (string.IsNullOrWhiteSpace(publicAuthToken))
            {
                publicAuthToken = opts.PublicSearchAuthorization;
            }
            _publicAuthToken = !string.IsNullOrWhiteSpace(publicAuthToken)
                ? publicAuthToken!
                : LoadPublicTokenFromFile();

            _loginScriptWorkingDirectory = ResolveScriptWorkingDirectory(LoginScriptName, out _loginScriptFullPath);
            _cookieFilePath = Path.Combine(_loginScriptWorkingDirectory, CookieFileName);

            _cookieContainer = new CookieContainer();
            _httpClient = CreateHttpClientWithCookies(_cookieContainer);

            // Try to preload cookies if the file already exists.
            ReloadCookiesFromFile(_logger, out _, out _);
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
                await EnsureAccessTokenAsync(cancellationToken);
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

                    var refreshResult = await RefreshCookiesFromLoginAsync(_logger, cancellationToken);
                    if (!refreshResult.Success)
                    {
                        var message = $"Unauthorized; login helper failed. {refreshResult.ErrorMessage ?? "See logs."} Suggest: run with --refresh-login to renew cookies.";
                        _logger.LogError(message);
                        return new TapsiCreateItemsResult
                        {
                            Success = false,
                            StatusCode = (int)HttpStatusCode.Unauthorized,
                            RawBody = unauthorizedBody,
                            Messages = new[] { message }
                        };
                    }

                    _accessToken = null;
                    await EnsureAccessTokenAsync(cancellationToken);

                    _logger.LogInformation("Retrying create items after refreshing cookies (loaded {Count} cookies for {Domains}).", refreshResult.LoadedCookieCount, refreshResult.Domains);
                    response = await SendCreateItemsRequestAsync(request, cancellationToken);
                }

                if (response.StatusCode == HttpStatusCode.Unauthorized && _hasTriedLoginOnce)
                {
                    var retryUnauthorizedBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    var message = "Unauthorized even after login retry. Run with --refresh-login to renew cookies, then retry.";
                    _logger.LogError("Tapsi API returned 401 Unauthorized even after login retry; aborting. Body: {Body}", retryUnauthorizedBody);
                    return new TapsiCreateItemsResult
                    {
                        Success = false,
                        StatusCode = (int)HttpStatusCode.Unauthorized,
                        RawBody = retryUnauthorizedBody,
                        Messages = new[] { message }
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

            if (ReloadCookiesFromFile(logger, out _, out _))
            {
                return true;
            }

            logger.LogInformation("No valid Tapsi cookies found; invoking login helper.");
            var loginResult = await RunLoginHelperAsync(logger, cancellationToken);
            if (!loginResult.Success)
            {
                return false;
            }

            return ReloadCookiesFromFile(logger, out _, out _);
        }

        private async Task<LoginRefreshResult> RefreshCookiesFromLoginAsync(ILogger logger, CancellationToken cancellationToken = default)
        {
            logger.LogInformation("Received 401 from vendorgw; invoking login helper and reloading cookies.");
            var loginResult = await RunLoginHelperAsync(logger, cancellationToken);
            if (!loginResult.Success)
            {
                var message = $"Login helper failed (ExitCode={loginResult.ExitCode?.ToString() ?? "unknown"}, Timeout={loginResult.TimedOut}). Stderr='{Truncate(loginResult.Stderr, 500)}'";
                logger.LogError("{Message}", message);
                return new LoginRefreshResult(false, 0, string.Empty, message, loginResult);
            }

            if (ReloadCookiesFromFile(logger, out var cookieCount, out var domains))
            {
                logger.LogInformation("Reloaded cookies after login. Count={Count}, Domains={Domains}", cookieCount, domains);
                return new LoginRefreshResult(true, cookieCount, domains, null, loginResult);
            }

            var reloadMessage = "Cookie reload failed after successful login helper.";
            logger.LogError(reloadMessage);
            return new LoginRefreshResult(false, 0, string.Empty, reloadMessage, loginResult);
        }

        private bool ReloadCookiesFromFile(ILogger logger, out int cookieCount, out string domains)
        {
            var container = LoadCookiesFromJson(logger, _cookieFilePath, out cookieCount, out domains);
            if (!HasVendorCookies(container))
            {
                logger.LogWarning("Cookie file {Path} contained no cookies for {Domain}.", _cookieFilePath, _vendorBaseUri.Host);
                return false;
            }

            ReplaceHttpClient(container);
            return true;
        }

        private CookieContainer LoadCookiesFromJson(ILogger logger, string cookieFilePath, out int cookieCount, out string domains)
        {
            var container = new CookieContainer();
            cookieCount = 0;
            domains = string.Empty;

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
                        cookieCount++;
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to add cookie {Name} for domain {Domain}", c.Name, c.Domain);
                    }
                }

                var domainList = cookies.Select(c => c.Domain).Where(d => !string.IsNullOrWhiteSpace(d)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                domains = string.Join(", ", domainList);
                logger.LogInformation("Loaded {Count} cookies into CookieContainer. Domains: {Domains}", cookieCount, domains);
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

        public async Task<LoginRefreshResult> RefreshLoginAsync(CancellationToken cancellationToken = default)
        {
            return await RefreshCookiesFromLoginAsync(_logger, cancellationToken);
        }

        public async Task<string> EnsureVendorAuthorizationAsync(CancellationToken cancellationToken = default)
        {
            if (!await EnsureVendorCookiesAsync(_logger, cancellationToken))
            {
                throw new InvalidOperationException("Unable to ensure vendor cookies for authentication.");
            }

            await EnsureAccessTokenAsync(cancellationToken);

            var token = _accessToken;
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException("Access token was not populated after authentication.");
            }

            return token;
        }

        public void ResetAccessToken()
        {
            _accessToken = null;
        }

        private async Task EnsureAccessTokenAsync(CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(_accessToken))
            {
                return;
            }

            var sessionRequest = new HttpRequestMessage(HttpMethod.Get, new Uri("https://vendor.tapsi.shop/api/auth/session/"));
            sessionRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            HttpResponseMessage sessionResponse;
            try
            {
                sessionResponse = await _httpClient.SendAsync(sessionRequest, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch access token from /api/auth/session.");
                throw;
            }

            var body = await sessionResponse.Content.ReadAsStringAsync(cancellationToken);
            if (!sessionResponse.IsSuccessStatusCode)
            {
                var status = (int)sessionResponse.StatusCode;
                _logger.LogWarning("Failed to fetch access token. StatusCode={StatusCode}, Body={Body}", status, Truncate(body, 500));
                throw new InvalidOperationException($"Unable to fetch access token. StatusCode={status}");
            }

            string? accessToken = null;
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("accessToken", out var tokenElement))
                {
                    accessToken = tokenElement.GetString();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to parse access token from /api/auth/session body: {Body}", Truncate(body, 1000));
                throw;
            }

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                _logger.LogError("Access token missing in /api/auth/session response. Body={Body}", Truncate(body, 1000));
                throw new InvalidOperationException("Access token missing in auth session response.");
            }

            _accessToken = accessToken;
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
            if (!_httpClient.DefaultRequestHeaders.Contains("client-name"))
            {
                _httpClient.DefaultRequestHeaders.Add("client-name", _clientName);
            }

            if (!_httpClient.DefaultRequestHeaders.Contains("client-version"))
            {
                _httpClient.DefaultRequestHeaders.Add("client-version", _clientVersion);
            }

            if (!_httpClient.DefaultRequestHeaders.Accept.Any())
            {
                _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            }

            _logger.LogInformation(
                "[Auth] Fetched accessToken from /api/auth/session and applied Authorization header. TokenLength={TokenLength}",
                _accessToken.Length);
        }

        private async Task<LoginHelperResult> RunLoginHelperAsync(ILogger logger, CancellationToken cancellationToken = default)
        {
            var pythonExe = Environment.GetEnvironmentVariable("TAPSI_PYTHON_PATH");
            if (string.IsNullOrWhiteSpace(pythonExe))
            {
                pythonExe = "python";
            }

            if (_loginScriptFullPath == null)
            {
                logger.LogError("Login helper script {Script} not found in expected locations.", LoginScriptName);
                return new LoginHelperResult(false, false, null, string.Empty, "script not found", pythonExe, LoginScriptName, _loginScriptWorkingDirectory, string.Empty);
            }

            var workingDirectory = Path.GetDirectoryName(_loginScriptFullPath) ?? _loginScriptWorkingDirectory;
            var startInfo = new ProcessStartInfo
            {
                FileName = pythonExe,
                RedirectStandardOutput = false,
                RedirectStandardError = true,
                RedirectStandardInput = false,
                UseShellExecute = false,
                CreateNoWindow = false,
                WorkingDirectory = workingDirectory
            };

            startInfo.ArgumentList.Add(_loginScriptFullPath);

            if (!string.IsNullOrWhiteSpace(_vendorUserName))
            {
                startInfo.Environment["TAPSI_USERNAME"] = _vendorUserName;
            }

            if (!string.IsNullOrWhiteSpace(_vendorPassword))
            {
                startInfo.Environment["TAPSI_PASSWORD"] = _vendorPassword;
            }

            var commandDisplay = BuildCommandDisplay(startInfo);
            logger.LogInformation("Launching {Script} via: {Command}", LoginScriptName, commandDisplay);
            logger.LogInformation("A Chrome window will open. Automatic login will run using the configured credentials. Timeout is {TimeoutMs} ms.", LoginHelperTimeoutMs);

            using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };

            var stderrBuilder = new StringBuilder();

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
                var failedCommand = $"{pythonExe} {_loginScriptFullPath}";
                return new LoginHelperResult(false, false, null, string.Empty, "failed to start process", pythonExe, _loginScriptFullPath, workingDirectory, failedCommand);
            }

            process.BeginErrorReadLine();

            var waitForExitTask = process.WaitForExitAsync(cancellationToken);
            var completedTask = await Task.WhenAny(waitForExitTask, Task.Delay(LoginHelperTimeoutMs, cancellationToken));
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

                var stderrTimeout = stderrBuilder.ToString().Trim();
                logger.LogError("Login helper failed. Script={Script}, ExitCode={ExitCode}, Timeout={Timeout}, Stderr='{Stderr}', Command='{Command}'. Try running python manually to complete login.", LoginScriptName, "n/a", true, Truncate(stderrTimeout, 500), commandDisplay);
                return new LoginHelperResult(false, true, null, string.Empty, Truncate(stderrTimeout, 1000), pythonExe, _loginScriptFullPath, workingDirectory, commandDisplay);
            }

            await waitForExitTask;
            process.WaitForExit();

            var exitCode = process.ExitCode;
            var stderr = stderrBuilder.ToString().Trim();

            logger.LogInformation("{Script} exited with code {ExitCode}. Command='{Command}'", LoginScriptName, exitCode, commandDisplay);
            if (!string.IsNullOrWhiteSpace(stderr))
            {
                logger.LogInformation("{Script} stderr (truncated):\n{Stderr}", LoginScriptName, Truncate(stderr, 2000));
            }

            if (exitCode != 0)
            {
                logger.LogError("Login helper failed. Script={Script}, ExitCode={ExitCode}, Timeout={Timeout}, Stderr='{Stderr}', Command='{Command}'", LoginScriptName, exitCode, false, Truncate(stderr, 500), commandDisplay);
                return new LoginHelperResult(false, false, exitCode, string.Empty, Truncate(stderr, 1000), pythonExe, _loginScriptFullPath, workingDirectory, commandDisplay);
            }

            return new LoginHelperResult(true, false, exitCode, string.Empty, Truncate(stderr, 1000), pythonExe, _loginScriptFullPath, workingDirectory, commandDisplay);
        }

        private string ResolveScriptWorkingDirectory(string scriptName, out string? scriptFullPath)
        {
            var candidates = new List<string>
            {
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory,
                Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..")),
                Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..")),
                Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..")),
                Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."))
            }.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            foreach (var baseDir in candidates)
            {
                var candidate = Path.Combine(baseDir, scriptName);
                if (File.Exists(candidate))
                {
                    scriptFullPath = candidate;
                    return Path.GetDirectoryName(candidate) ?? baseDir;
                }
            }

            _logger.LogWarning("{Script} not found in search paths: {Paths}", scriptName, string.Join(", ", candidates));
            scriptFullPath = null;
            return Directory.GetCurrentDirectory();
        }

        public async Task<TapsiProductDetailResult> GetProductDetailAsync(
            string hsin,
            string storeId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(hsin) || string.IsNullOrWhiteSpace(storeId))
            {
                throw new ArgumentException("hsin and storeId are required for product detail.");
            }

            if (string.IsNullOrWhiteSpace(_publicAuthToken))
            {
                var errorMessage = $"Public/guest token is not configured. Cannot call product detail endpoint for HSIN={hsin}, StoreId={storeId}.";
                _logger.LogError(errorMessage);
                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = errorMessage,
                    IsGuestTokenMissing = true
                };
            }

            var requestUri = new Uri(_publicBaseUri, $"/Product/Detail/{hsin}");

            using var httpRequest = new HttpRequestMessage(HttpMethod.Get, requestUri);

            var sanitizedToken = SanitizeBearerToken(_publicAuthToken);
            if (!string.IsNullOrWhiteSpace(sanitizedToken))
            {
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanitizedToken);
            }

            httpRequest.Headers.TryAddWithoutValidation("client-name", _publicClientName);
            httpRequest.Headers.TryAddWithoutValidation("client-version", _publicClientVersion);
            if (!httpRequest.Headers.Accept.Any())
            {
                httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            }

            _logger.LogInformation(
                "Requesting product detail (public gateway) for HSIN={Hsin}, StoreId={StoreId}. Base={Base}",
                hsin,
                storeId,
                _publicBaseUri);

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to fetch product detail for HSIN={Hsin}, StoreId={StoreId}.",
                    hsin,
                    storeId);

                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    IsNetworkFailure = true,
                    Error = $"network-error: {ex.Message}"
                };
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                _logger.LogWarning(
                    "Public product detail returned 401 for HSIN={Hsin}, StoreId={StoreId}. Body={Body}",
                    hsin,
                    storeId,
                    Truncate(body));

                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = "unauthorized"
                };
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Failed to load public product detail for HSIN={Hsin}, StoreId={StoreId}. Status={StatusCode}, Body={Body}",
                    hsin,
                    storeId,
                    response.StatusCode,
                    Truncate(body));

                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = $"status: {(int)response.StatusCode} {response.ReasonPhrase}. Body: {Truncate(body)}"
                };
            }

            TapsiProductDetailResponse? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<TapsiProductDetailResponse>(
                    body,
                    ResponseSerializerOptions);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to parse product detail for HSIN={Hsin}, StoreId={StoreId}. Body={Body}",
                    hsin,
                    storeId,
                    Truncate(body));

                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = $"parse-error: {ex.Message}"
                };
            }

            if (parsed?.Success != true)
            {
                _logger.LogWarning(
                    "Product detail indicated failure for HSIN={Hsin}, StoreId={StoreId}. Body={Body}",
                    hsin,
                    storeId,
                    Truncate(body));

                return new TapsiProductDetailResult
                {
                    IsSuccess = false,
                    Error = "api indicated failure"
                };
            }

            var product = parsed.Data?.UniqueProducts?.FirstOrDefault();
            if (product == null || string.IsNullOrWhiteSpace(product.Id) || product.FinalPrice == null)
            {
                _logger.LogWarning(
                    "Product detail missing id or finalPrice for HSIN={Hsin}, StoreId={StoreId}. Body={Body}",
                    hsin,
                    storeId,
                    Truncate(body));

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

        public string? GetPublicAuthToken()
        {
            var sanitized = SanitizeBearerToken(_publicAuthToken);
            return string.IsNullOrWhiteSpace(sanitized) ? null : sanitized;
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

        private static string BuildCommandDisplay(ProcessStartInfo startInfo)
        {
            var args = startInfo.ArgumentList.Select(FormatArgForLog);
            return $"{startInfo.FileName} {string.Join(" ", args)} (cwd={startInfo.WorkingDirectory})";
        }

        private static string FormatArgForLog(string arg) => arg.Any(char.IsWhiteSpace) ? $"\"{arg}\"" : arg;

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

        private string LoadPublicTokenFromFile()
        {
            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "public_guest_token.json");
            if (!File.Exists(filePath))
            {
                return string.Empty;
            }

            try
            {
                var json = File.ReadAllText(filePath, Encoding.UTF8);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("token", out var tokenElement))
                {
                    var token = tokenElement.GetString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(token))
                    {
                        _logger.LogInformation("Loaded public token from {File}.", filePath);
                        return token;
                    }
                }

                _logger.LogWarning("public_guest_token.json found but no 'token' field present.");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read public token file at {File}.", filePath);
            }

            return string.Empty;
        }
    }
}
