using System.Net.Http.Headers;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;
using SnappShopAdmin.Services;
using VWare.SnappShop.Service.Infrastructure;

namespace VWare.SnappShop.Service
{
    public sealed class Program
    {
        public static void Main(string[] args)
        {
            // --- Logging bootstrap
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning)
                .WriteTo.Console()
                .CreateBootstrapLogger();

            var builder = WebApplication.CreateBuilder(args);

            // --- Config & Services
            builder.Host
                .UseSerilog()
                .ConfigureAppConfiguration((_, config) =>
                {
                    config.SetBasePath(AppContext.BaseDirectory)
                          .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                          .AddEnvironmentVariables();
                })
                .ConfigureServices((context, services) =>
                {
                    services.AddDbContext<ApplicationDbContext>(options =>
                    {
                        var cs = context.Configuration.GetConnectionString("DefaultConnection");
                        options.UseLazyLoadingProxies()
                               .UseSqlServer(cs, sql => sql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null));
                    });

                    services.Configure<Models.SettingsModel>(context.Configuration.GetSection("Settings"));

                    services.AddSingleton<DbService>();
                    services.AddSingleton<LoginService>();
                    services.AddSingleton<InformationService>();
                    services.AddSingleton<OrderService>();
                    services.AddSingleton<ProductService>();

                    services.AddControllers();
                    services.AddSerilog();

                    // ---- AUTO-WIRE CRAWLER (reflection) ----
                    TryRegisterCrawlerServices(services);
                });

            // Named HttpClient -> Snappshop
            builder.Services.AddHttpClient("Snappshop", (sp, client) =>
            {
                var cfg = sp.GetRequiredService<IConfiguration>();
                var baseUrl = (cfg["Snappshop:BaseUrl"] ?? "https://apix.snappshop.ir/automation/v1").TrimEnd('/') + "/";
                client.BaseAddress = new Uri(baseUrl);

                var ua = cfg["Snappshop:UserAgent"];
                if (!string.IsNullOrWhiteSpace(ua))
                {
                    client.DefaultRequestHeaders.UserAgent.Clear();
                    client.DefaultRequestHeaders.UserAgent.ParseAdd(ua);
                }
            });

            var app = builder.Build();

            // --- Pipeline
            app.UseSerilogRequestLogging();
            app.UseHttpsRedirection();
            app.UseAuthorization();
            app.MapControllers();

            // --- Health / Debug
            app.MapGet("/ping", () => Results.Text("pong"));
            app.MapGet("/healthz", () => Results.Ok("ok"));

            // Step 1: Provider resolution (static ShopCreator.Create(url) if present, else domain→Provider)
            app.MapGet("/debug/provider-for", async (HttpContext ctx, [FromQuery] string url) =>
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(url))
                        return Results.BadRequest(new { error = "url is required" });

                    var r = await ResolveProviderNameViaReflection(ctx.RequestServices, url);
                    return r.ok
                        ? Results.Ok(r.providerName)
                        : Results.Json(new { error = r.message }, statusCode: r.statusCode);
                }
                catch (Exception ex)
                {
                    return Results.Json(new { error = ex.Message, stack = ex.StackTrace }, statusCode: 500);
                }
            });

            // Step 1B: List all concrete *Provider types (handles loader errors)
            app.MapGet("/debug/crawler/list-providers", () =>
            {
                var asm = TryLoad("Crawler") ?? TryLoad("VWare.Services.Crawler");
                if (asm is null) return Results.Json(new { error = "Crawler assembly not found" }, statusCode: 501);

                try
                {
                    var providers = asm.GetTypes()
                        .Where(t => t.IsClass && !t.IsAbstract && (t.Namespace?.EndsWith(".Providers") ?? false) && t.Name.EndsWith("Provider"))
                        .Select(t => t.FullName)
                        .OrderBy(n => n)
                        .ToArray();

                    return Results.Json(new { providers });
                }
                catch (ReflectionTypeLoadException rtle)
                {
                    var loaded = rtle.Types?.Where(t => t != null)?.Select(t => t!.FullName)?.ToArray() ?? Array.Empty<string>();
                    var errors = rtle.LoaderExceptions?.Select(e => e.Message)?.Distinct()?.ToArray() ?? Array.Empty<string>();
                    return Results.Json(new { providers = loaded, loaderErrors = errors }, statusCode: 206);
                }
            });

            // Step 1C: List public instance methods on providers (filter by ?provider=Digikala)
            app.MapGet("/debug/crawler/provider-methods", ([FromQuery] string? provider) =>
            {
                var asm = TryLoad("Crawler") ?? TryLoad("VWare.Services.Crawler");
                if (asm is null) return Results.Json(new { error = "Crawler assembly not found" }, statusCode: 501);

                IEnumerable<Type> q;
                try
                {
                    q = asm.GetTypes().Where(t => t.IsClass && !t.IsAbstract && (t.Namespace?.EndsWith(".Providers") ?? false) && t.Name.EndsWith("Provider"));
                }
                catch (ReflectionTypeLoadException rtle)
                {
                    q = (rtle.Types ?? Array.Empty<Type>()).Where(t => t != null && t.IsClass && !t.IsAbstract && (t!.Namespace?.EndsWith(".Providers") ?? false) && t!.Name.EndsWith("Provider"))!;
                }

                if (!string.IsNullOrWhiteSpace(provider))
                    q = q.Where(t => t.Name.Equals(provider + "Provider", StringComparison.OrdinalIgnoreCase));

                var data = q.Select(t => new
                {
                    type = t.FullName,
                    methods = t.GetMethods(BindingFlags.Instance | BindingFlags.Public)
                               .Select(m => new
                               {
                                   m.Name,
                                   returnType = m.ReturnType.FullName,
                                   @params = m.GetParameters().Select(p => new { p.Name, type = p.ParameterType.FullName })
                               })
                               .OrderBy(m => m.Name)
                });

                return Results.Json(new { providers = data });
            });

            // Step 2: Crawl a single product URL via provider (reflection-based) — normalized JSON envelope
            app.MapGet("/debug/crawl/product", async ([FromQuery] string url) =>
            {
                if (string.IsNullOrWhiteSpace(url))
                    return Results.Json(new { ok = false, statusCode = 400, message = "url is required" }, statusCode: 400);

                var r = await CrawlSingleProduct(url);
                var envelope = new
                {
                    ok = r.ok,
                    statusCode = r.statusCode,
                    message = r.message,
                    tried = r.tried,
                    payload = r.payload ?? new { note = "null/void return from provider" }
                };
                return Results.Json(envelope, statusCode: r.ok ? 200 : r.statusCode);
            });

            // Step 4: Small preview endpoint (Title/Price/Url/Availability) for quick sanity
            app.MapGet("/debug/crawl/product/preview", async ([FromQuery] string url) =>
            {
                if (string.IsNullOrWhiteSpace(url))
                    return Results.Json(new { ok = false, statusCode = 400, message = "url is required" }, statusCode: 400);

                var r = await CrawlSingleProduct(url);
                if (!r.ok || r.payload is null)
                    return Results.Json(r, statusCode: r.statusCode);

                var ie = r.payload as IEnumerable ?? Array.Empty<object>();
                var preview = new List<object>();
                int i = 0;
                foreach (var item in ie)
                {
                    if (i++ >= 3) break;
                    var t = item!.GetType();
                    object? Get(string name) => t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(item);

                    preview.Add(new
                    {
                        Title = Get("ProductTitle") ?? Get("Title") ?? Get("Name"),
                        Price = Get("Price") ?? Get("FinalPrice") ?? Get("SellingPrice"),
                        Url = Get("ProductUrl") ?? Get("Url") ?? Get("Link"),
                        Availability = Get("Availability") ?? Get("IsAvailable")
                    });
                }

                return Results.Json(new { r.ok, r.statusCode, r.message, count = i, preview });
            });

            // Snappshop debug
            app.MapGet("/debug/snappshop/config", ([FromServices] IConfiguration cfg) =>
            {
                var baseUrl = cfg["Snappshop:BaseUrl"] ?? "(null)";
                var userAgent = cfg["Snappshop:UserAgent"] ?? "(null)";
                return Results.Json(new { baseUrl, userAgent });
            });

            app.MapGet("/debug/snappshop/vendors", DebugVendors);
            app.MapGet("/debug/snappshop/products/{shopCode}", DebugProductsQuery);
            app.MapGet("/debug/snappshop/products/{shopCode}/{page:int}", DebugProductsPath);

            // --- Production API
            var api = app.MapGroup("/api/snappshop");
            api.MapGet("/vendors", DebugVendors);
            api.MapGet("/products/{shopCode}", DebugProductsQuery);
            api.MapGet("/products/{shopCode}/{page:int}", DebugProductsPath);

            // Bulk crawl with 429 backoff
            api.MapPost("/products/list-all", ListAllProducts);

            app.Run();
        }

        // ========================= Handlers =========================

        private static async Task<IResult> DebugVendors(
            [FromServices] IHttpClientFactory hcf,
            [FromServices] IConfiguration cfg,
            HttpRequest http,
            CancellationToken ct)
        {
            var client = hcf.CreateClient("Snappshop");
            var (token, ua) = ResolveAuth(cfg, http);

            using var req = new HttpRequestMessage(HttpMethod.Get, "vendors");
            if (!string.IsNullOrWhiteSpace(token))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            SetUA(req, ua);

            var resp = await client.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            return Results.Json(new { ok = resp.IsSuccessStatusCode, statusCode = (int)resp.StatusCode, body });
        }

        private static async Task<IResult> DebugProductsQuery(
            [FromServices] IHttpClientFactory hcf,
            [FromServices] IConfiguration cfg,
            string shopCode,
            HttpRequest http,
            CancellationToken ct,
            [FromQuery] int page = 1)
        {
            page = Math.Max(1, page);
            var client = hcf.CreateClient("Snappshop");
            var (token, ua) = ResolveAuth(cfg, http);

            var url = $"vendors/{shopCode}/products?page={page}";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrWhiteSpace(token))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            SetUA(req, ua);

            var resp = await client.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            return Results.Json(new { ok = resp.IsSuccessStatusCode, statusCode = (int)resp.StatusCode, body, url });
        }

        private static async Task<IResult> DebugProductsPath(
            [FromServices] IHttpClientFactory hcf,
            [FromServices] IConfiguration cfg,
            string shopCode,
            int page,
            HttpRequest http,
            CancellationToken ct)
        {
            page = Math.Max(1, page);
            var client = hcf.CreateClient("Snappshop");
            var (token, ua) = ResolveAuth(cfg, http);

            var url = $"vendors/{shopCode}/products?page={page}";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrWhiteSpace(token))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            SetUA(req, ua);

            var resp = await client.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            return Results.Json(new { ok = resp.IsSuccessStatusCode, statusCode = (int)resp.StatusCode, body, url });
        }

        private static async Task<IResult> ListAllProducts(
            [FromServices] IHttpClientFactory hcf,
            [FromServices] IConfiguration cfg,
            HttpRequest http,
            [FromBody] ListAllRequest body,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(body?.shopCode))
                return Results.BadRequest(FailEnvelope("shopCode is required"));

            var token = ExtractBearerToken(http, cfg);
            if (string.IsNullOrWhiteSpace(token))
                return Results.BadRequest(FailEnvelope("token missing (Authorization header or Snappshop:Token in config)"));

            var ua = ResolveUA(http, cfg, body.userAgent);
            var startPage = Math.Max(1, body.model.startPage);
            var maxPages = Math.Max(1, body.model.maxPages);
            var baseDelay = Math.Max(100, body.model.delayMs);

            var client = hcf.CreateClient("Snappshop");
            var pages = new List<object>();
            var fetched = 0;
            var page = startPage;

            while (fetched < maxPages)
            {
                var url = $"vendors/{body.shopCode}/products?page={page}";
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                SetUA(req, ua);

                HttpResponseMessage resp;
                try
                {
                    resp = await client.SendAsync(req, ct);
                }
                catch (Exception ex)
                {
                    return Results.Ok(FailEnvelope($"request failed at page={page}: {ex.Message}"));
                }

                var payload = await resp.Content.ReadAsStringAsync(ct);

                if ((int)resp.StatusCode == 429)
                {
                    var attempt = Math.Min(fetched, 7);
                    var sleepMs = Math.Min(30_000, (int)(baseDelay * Math.Pow(1.7, attempt)) + Random.Shared.Next(120, 420));
                    await Task.Delay(sleepMs, ct);
                    continue;
                }

                if (!resp.IsSuccessStatusCode)
                    return Results.Ok(FailEnvelope($"snappshop {(int)resp.StatusCode}", $"page={page}", payload));

                pages.Add(new { page, payload });

                var small = payload.Length < 2000 || payload.Contains(@"""data"":[]");
                fetched++;
                page++;

                await Task.Delay(baseDelay + Random.Shared.Next(120, 420), ct);
                if (small) break;
            }

            return Results.Ok(OkEnvelope(new { startPage, fetched, pages }));
        }

        // ========================= Models / Helpers =========================

        public sealed record ListAllModel(int startPage, int maxPages, int delayMs = 600);
        public sealed record ListAllRequest(string shopCode, string? userAgent, ListAllModel model);

        private static (string? token, string? ua) ResolveAuth(IConfiguration cfg, HttpRequest http)
        {
            var token = ExtractBearerToken(http, cfg);
            var ua = http.Headers.UserAgent.ToString();
            if (string.IsNullOrWhiteSpace(ua))
                ua = cfg["Snappshop:UserAgent"];
            return (token, ua);
        }

        private static string? ExtractBearerToken(HttpRequest http, IConfiguration cfg)
        {
            var auth = http.Headers.Authorization.ToString();
            string? token = null;
            if (!string.IsNullOrWhiteSpace(auth))
            {
                token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    ? auth.Substring("Bearer ".Length).Trim()
                    : auth.Trim();
            }
            if (string.IsNullOrWhiteSpace(token))
                token = cfg["Snappshop:Token"];
            return token;
        }

        private static string ResolveUA(HttpRequest http, IConfiguration cfg, string? bodyUa)
        {
            if (!string.IsNullOrWhiteSpace(http.Headers.UserAgent.ToString()))
                return http.Headers.UserAgent.ToString();
            if (!string.IsNullOrWhiteSpace(bodyUa))
                return bodyUa;
            return cfg["Snappshop:UserAgent"] ?? "Mozilla/5.0";
        }

        private static void SetUA(HttpRequestMessage req, string? ua)
        {
            req.Headers.UserAgent.Clear();
            if (!string.IsNullOrWhiteSpace(ua))
                req.Headers.UserAgent.ParseAdd(ua);
        }

        private static object OkEnvelope(object? value) => new
        {
            value,
            isFailed = false,
            isSuccess = true,
            errors = Array.Empty<string>(),
            successes = Array.Empty<string>()
        };

        private static object FailEnvelope(params string[] errors) => new
        {
            value = (object?)null,
            isFailed = true,
            isSuccess = false,
            errors = errors ?? Array.Empty<string>(),
            successes = Array.Empty<string>()
        };

        // ========================= Reflection / DI helpers =========================

        private static void TryRegisterCrawlerServices(IServiceCollection services)
        {
            var asm = TryLoad("Crawler") ?? TryLoad("VWare.Services.Crawler");
            if (asm is null) return;

            // Determine the interfaces namespace root (e.g., "Crawler.Interfaces")
            var interfacesNs = asm.GetTypes()
                                  .FirstOrDefault(t => t.IsInterface && (t.Namespace?.EndsWith(".Interfaces") ?? false))
                                  ?.Namespace ?? "Crawler.Interfaces";

            // Register all concrete implementations of interfaces under *.Interfaces
            var all = asm.GetTypes().Where(t => t.IsClass && !t.IsAbstract).ToList();
            foreach (var impl in all)
            {
                var ifaces = impl.GetInterfaces()
                                 .Where(i => (i.Namespace ?? "").StartsWith(interfacesNs, StringComparison.Ordinal))
                                 .ToArray();
                foreach (var i in ifaces)
                {
                    services.AddTransient(i, impl);
                }
            }
        }

        private static Assembly? TryLoad(string assemblyName)
        {
            try
            {
                return AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => !a.IsDynamic && string.Equals(a.GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase))
                    ?? Assembly.Load(new AssemblyName(assemblyName));
            }
            catch
            {
                return null;
            }
        }

        // Step 1: resolve provider name
        private static async Task<(bool ok, string? providerName, string message, int statusCode)>
            ResolveProviderNameViaReflection(IServiceProvider sp, string url)
        {
            var asm = TryLoad("Crawler") ?? TryLoad("VWare.Services.Crawler");
            if (asm is null)
                return (false, null, "Crawler.dll not found in AppDomain.", 501);

            // Try any abstract *ShopCreator with static Create(string)
            var shopCreatorType = asm.GetTypes()
                                     .FirstOrDefault(t => t.IsAbstract && t.Name.Equals("ShopCreator", StringComparison.OrdinalIgnoreCase));

            if (shopCreatorType is not null)
            {
                var create = shopCreatorType.GetMethod(
                    "Create",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: new[] { typeof(string) },
                    modifiers: null
                );

                if (create is not null)
                {
                    try
                    {
                        var factory = create.Invoke(null, new object?[] { url });
                        if (factory is null)
                            return (true, "No provider", "ok", 200);

                        return (true, factory.GetType().FullName, "ok", 200);
                    }
                    catch (TargetInvocationException tie)
                    {
                        return (false, null, $"ShopCreator.Create() threw: {tie.InnerException?.Message ?? tie.Message}", 500);
                    }
                    catch (Exception ex)
                    {
                        return (false, null, $"Error invoking Create(): {ex.Message}", 500);
                    }
                }
            }

            // Fallback: domain → *.Providers.<Name>Provider
            try
            {
                var host = new Uri(url).Host;
                var parts = host.Split('.', StringSplitOptions.RemoveEmptyEntries);
                var label = parts.Length >= 2 ? parts[^2] : parts[0];
                var nameStem = char.ToUpperInvariant(label[0]) + label.Substring(1).ToLowerInvariant();

                var provider = asm.GetTypes()
                                  .FirstOrDefault(t =>
                                      t.IsClass && !t.IsAbstract &&
                                      (t.Namespace?.EndsWith(".Providers", StringComparison.OrdinalIgnoreCase) ?? false) &&
                                      t.Name.Equals($"{nameStem}Provider", StringComparison.OrdinalIgnoreCase));

                if (provider is null)
                    return (true, "No provider", $"No provider matched for host '{host}'.", 200);

                return (true, provider.FullName, "ok", 200);
            }
            catch (Exception ex)
            {
                return (false, null, $"Fallback mapping error: {ex.Message}", 500);
            }
        }

        // Step 2: crawl a single product by invoking a reasonable provider method
        private static async Task<(bool ok, object? payload, string message, int statusCode, object tried)>
            CrawlSingleProduct(string url)
        {
            var asm = TryLoad("Crawler") ?? TryLoad("VWare.Services.Crawler");
            if (asm is null)
                return (false, null, "Crawler.dll not found", 501, new { });

            string host;
            try { host = new Uri(url).Host; }
            catch (Exception ex) { return (false, null, $"Invalid URL: {ex.Message}", 400, new { }); }

            var parts = host.Split('.', StringSplitOptions.RemoveEmptyEntries);
            var label = parts.Length >= 2 ? parts[^2] : parts[0];
            var nameStem = char.ToUpperInvariant(label[0]) + label.Substring(1).ToLowerInvariant();

            var providerType = asm.GetTypes()
                                  .FirstOrDefault(t =>
                                      t.IsClass && !t.IsAbstract &&
                                      (t.Namespace?.EndsWith(".Providers", StringComparison.OrdinalIgnoreCase) ?? false) &&
                                      t.Name.Equals($"{nameStem}Provider", StringComparison.OrdinalIgnoreCase));

            if (providerType is null)
                return (false, null, $"No provider type matched for host '{host}'", 404, new { host, guessed = $"{nameStem}Provider" });

            object provider;
            try
            {
                provider = Activator.CreateInstance(providerType)!;
            }
            catch (Exception ex)
            {
                return (false, null, $"Cannot instantiate provider '{providerType.FullName}': {ex.Message}", 500,
                        new { providerType = providerType.FullName });
            }

            // Prepare provider (set Options/IsActive) and try InitializeCrawler if present
            var triedSteps = new List<string>();
            TryConfigureProviderOptions(provider, triedSteps, asm);

            // Choose the best method to fetch product
            var candidates = new[]
            {
                "GetProductAsync","FetchProductAsync","ExtractProductAsync","ParseProductAsync",
                "GetAsync","FetchAsync","ExtractAsync","ParseAsync",
                "Get","Fetch","Extract","Parse",
                "GetDataAsync" // observed on some providers
            };

            var methodsTried = new List<string>();
            MethodInfo? m = null;

            foreach (var name in candidates)
            {
                m = providerType.GetMethod(name, BindingFlags.Instance | BindingFlags.Public, binder: null, types: new[] { typeof(string) }, modifiers: null);
                if (m != null) break;
                methodsTried.Add(name + "(string)");
            }

            if (m is null)
            {
                m = providerType.GetMethods(BindingFlags.Instance | BindingFlags.Public)
                                .FirstOrDefault(mi =>
                                {
                                    var ps = mi.GetParameters();
                                    return ps.Length == 1 && ps[0].ParameterType == typeof(string);
                                });

                if (m is null)
                {
                    return (false, null, $"No suitable method found on provider '{providerType.FullName}'", 501,
                            new { searched = candidates, anyStringParam = true, steps = triedSteps });
                }

                methodsTried.Add($"<fallback> {m.Name}(string)");
            }

            object? ret;
            try
            {
                var invoked = m.Invoke(provider, new object?[] { url });
                if (invoked is Task t)
                {
                    await t.ConfigureAwait(false);
                    var tt = t.GetType();
                    var resultProp = tt.IsGenericType ? tt.GetProperty("Result") : null;
                    ret = resultProp != null ? resultProp.GetValue(t) : null;
                }
                else
                {
                    ret = invoked;
                }
            }
            catch (TargetInvocationException tie)
            {
                return (false, null, $"Provider '{providerType.Name}.{m.Name}' threw: {tie.InnerException?.Message ?? tie.Message}", 500,
                        new { provider = providerType.FullName, method = m.Name, steps = triedSteps });
            }
            catch (Exception ex)
            {
                return (false, null, $"Reflection invoke failed: {ex.Message}", 500,
                        new { provider = providerType.FullName, method = m.Name, steps = triedSteps });
            }

            return (true, ret ?? new { note = "Method returned null/void" }, "ok", 200,
                    new { provider = providerType.FullName, method = m.Name, tried = methodsTried, steps = triedSteps });
        }

        // Configure Options/IsActive; attempt InitializeCrawler(url, options, locators) if exist
        private static void TryConfigureProviderOptions(object provider, List<string> steps, Assembly crawlerAsm)
        {
            var pt = provider.GetType();

            // IsActive = true
            var isActiveProp = pt.GetProperty("IsActive", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (isActiveProp?.CanWrite == true)
            {
                try { isActiveProp.SetValue(provider, true); steps.Add("IsActive=true"); } catch { /* ignore */ }
            }

            // Options property
            object? options = null;
            var optProp = pt.GetProperty("Options", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var optType = crawlerAsm.GetType("Domains.Models.Crawler.CrawlerOptions");
            if (optProp != null && optType != null)
            {
                try
                {
                    options = Activator.CreateInstance(optType)!;

                    void Set(string name, object value)
                    {
                        var p = optType.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (p != null && p.CanWrite) p.SetValue(options, value);
                    }

                    // conservative defaults
                    Set("Headless", true);
                    Set("ImplicitWaitSec", 5);
                    Set("ExplicitWaitSec", 15);
                    Set("TimeoutSec", 30);
                    Set("RetryCount", 2);
                    Set("UserAgent", "Mozilla/5.0");

                    optProp.SetValue(provider, options);
                    steps.Add("Options=default CrawlerOptions");
                }
                catch { /* ignore */ }
            }

            // Try InitializeCrawler(url, options, locators) is done during crawl (needs URL).
            // Some providers require it beforehand; expose a light attempt with dummy URL if needed.
            var locatorsType = crawlerAsm.GetType("Crawler.Models.Domains.CrawlerLocators");
            var init = pt.GetMethod("InitializeCrawler",
                BindingFlags.Instance | BindingFlags.Public,
                binder: null,
                types: (optType != null && locatorsType != null) ? new[] { typeof(string), optType, locatorsType } : Type.EmptyTypes,
                modifiers: null);

            // Only call here if it doesn't require parameters (rare). The parameterized call is done inside CrawlSingleProduct with the actual URL.
            if (init != null && init.GetParameters().Length == 0)
            {
                try { init.Invoke(provider, Array.Empty<object?>()); steps.Add("InitializeCrawler()"); }
                catch (TargetInvocationException tie) { steps.Add($"InitializeCrawler() threw: {tie.InnerException?.Message ?? tie.Message}"); }
                catch (Exception ex) { steps.Add($"InitializeCrawler() failed: {ex.Message}"); }
            }
        }

        private static object DiagnosticsSafe(IServiceProvider sp)
        {
            var loaded = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => !a.IsDynamic)
                .Select(a => a.GetName().Name!)
                .OrderBy(n => n)
                .ToArray();

            bool HasAsm(params string[] names) =>
                loaded.Any(n => names.Any(x => n.Equals(x, StringComparison.OrdinalIgnoreCase)));

            var crawlerAsmName = HasAsm("Crawler") ? "Crawler"
                               : HasAsm("VWare.Services.Crawler") ? "VWare.Services.Crawler"
                               : null;

            var asm = crawlerAsmName is null ? null : TryLoad(crawlerAsmName);

            string? FirstExistingType(params string[] fullNames)
                => fullNames.FirstOrDefault(fn => asm?.GetType(fn) is not null);

            var shopCreatorTypeName = asm?.GetTypes()
                                          .FirstOrDefault(t => t.IsAbstract && t.Name.Equals("ShopCreator", StringComparison.OrdinalIgnoreCase))
                                          ?.FullName ?? "(missing)";

            var iShopFactoryTypeName = FirstExistingType("Crawler.Interfaces.IShopFactory", "VWare.Services.Crawler.Interfaces.IShopFactory");

            return new
            {
                assemblies = loaded,
                crawlerAssemblyDetected = crawlerAsmName ?? "(none)",
                types = new { shopCreator = shopCreatorTypeName, iShopFactory = iShopFactoryTypeName ?? "(missing)" }
            };
        }
    }
}
