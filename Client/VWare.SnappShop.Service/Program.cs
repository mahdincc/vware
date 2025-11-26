using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using Application.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;
using SnappShopAdmin.Services;
using VWare.SnappShop.Service.Infrastructure;
using VWare.SnappShop.Client;

// ReSharper disable InconsistentNaming

namespace VWare.SnappShop.Service
{
    public sealed class Program
    {
        public static void Main(string[] args)
        {
            // --- Logging bootstrap (fully-qualified to avoid 'Log' ambiguity)
            Serilog.Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning)
                .WriteTo.Console()
                .CreateBootstrapLogger();

            var builder = WebApplication.CreateBuilder(args);
            builder.WebHost.UseUrls("http://localhost:1360");


            // --- Config & Services
            builder.Host
                .UseSerilog()
                .ConfigureAppConfiguration((ctx, config) =>
                {
                    var env = ctx.HostingEnvironment;

                    config.SetBasePath(AppContext.BaseDirectory)
                          .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                          .AddJsonFile($"appsettings.{env.EnvironmentName}.json", optional: true, reloadOnChange: true)
                          .AddEnvironmentVariables();
                })
                .ConfigureServices((context, services) =>
                {
                    // ---------- DbContext: VWareDB on localhost ----------
                    services.AddDbContext<ApplicationDbContext>(options =>
                    {
                        // Try DefaultConnection first, then VWareDB as fallback
                        var cs = context.Configuration.GetConnectionString("DefaultConnection");
                        if (string.IsNullOrWhiteSpace(cs))
                            cs = context.Configuration.GetConnectionString("VWareDB");

                        if (string.IsNullOrWhiteSpace(cs))
                        {
                            throw new InvalidOperationException(
                                "Connection string 'DefaultConnection' or 'VWareDB' is not configured. " +
                                "Check appsettings.json / appsettings.{Environment}.json.");
                        }

                        options.UseLazyLoadingProxies()
                               .UseSqlServer(cs, sql => sql.EnableRetryOnFailure(
                                   maxRetryCount: 5,
                                   maxRetryDelay: TimeSpan.FromSeconds(10),
                                   errorNumbersToAdd: null));
                    });

                    services.Configure<Models.SettingsModel>(context.Configuration.GetSection("Settings"));

                    services.AddSingleton<DbService>();
                    services.AddSingleton<LoginService>();
                    services.AddSingleton<InformationService>();
                    services.AddSingleton<OrderService>();
                    services.AddSingleton<ProductService>();
                    services.AddSingleton<SnappShopClientOptions>(sp =>
                    {
                        var cfg = sp.GetRequiredService<IConfiguration>();
                        var authModeRaw = cfg["Snappshop:AuthMode"];
                        var authMode = Enum.TryParse<SnappShopAuthMode>(authModeRaw, true, out var parsedMode)
                            ? parsedMode
                            : SnappShopAuthMode.TokenOnly;

                        return new SnappShopClientOptions
                        {
                            BaseUrl = cfg["Snappshop:BaseUrl"] ?? "https://apix.snappshop.ir",
                            AutomationBaseUrl = cfg["Snappshop:AutomationBaseUrl"] ?? "https://apix.snappshop.ir/automation/v1",
                            Token = cfg["Snappshop:Token"] ?? "eyJ0eXAiOiJKV1QiLCJhbGciOiJSUzI1NiJ9.eyJhdWQiOiIxMDQiLCJqdGkiOiI0NTM2MmFiZGExMjkzN2I1NWI2ODAxZjI3NjM5NGJhNzFkMDljZDBlMTY4ODQwYmNmMDM0ZWE1YzMwNjFhNzdjNzM2M2Y3NzMzMWZiMjg3MCIsImlhdCI6MTc2MjQ0MTQ5MC41Nzk0ODcsIm5iZiI6MTc2MjQ0MTQ5MC41Nzk0ODksImV4cCI6MTc5Mzk3NzQ5MC41NzA2MDIsInN1YiI6IjU1NyIsInNjb3BlcyI6W119.P4EBprz22dTG8yV8AenAEyULs6wocMIjXV8__t7Ah1KWyMlskpRkDh2lXsYPd2VyaU-lk02ycd48QTDf9xc5Y9yBjnQKRd6BD5ljceHdbE1Q4ILmfCEPZ7TQk8EPpJuhkg-4oOx3-5QUy-SGGUYv6vpf5Q9osMcFwTtYhCjTV8BS6hVKPJP0COFqoh6rHAnO8S_SRegkIJlxudZP66oegcce3q6PcNLN_K39lUGprPlQNS2BOAW5PmunCeDF9IMLOaY3ZxvNrwoNT0khSFIxE5sWLrNDzM2kyW-N0f4WU9fQSIqkdCJrr1o_rBtRBrivVLbgpsgwQF29g0pvPzILqmN9HAMlrws1bH2Dx8PTH7s-llLTAubsysfau8_X8BwECrZlDKsqqgcjM-ejHpi-wuFqr7NwOy-uT3XAnb4DD2_ovMW0ijali8hG44O4Z5nH3FSkWVmgdDmoxEr3LPrYC18L4ly1UOtOiMIHmQRubfy-knvOEuP9hlwlPkTHBDXioiuVPARVuroDgjlDBGBPPa5GpywlLtKSsfnyLVvyAO-NL70Evu_XLBULp7X_ruTOC7Re5919RS-pvZ2WhYjN2R2LgObiIHhe8p8o8st2Q0HAcPAg5JtNlUBhojnLTzidjNNqkDo0jeEU9wj8zA0Skoz-te0R88RQAQDZzqfxl3E",
                            VendorId = cfg["Snappshop:VendorId"] ?? cfg["Settings:ShopCode"] ?? "q7eWZN",
                            ShopCode = cfg["Snappshop:ShopCode"] ?? cfg["Settings:ShopCode"] ?? "q7eWZN",
                            UserAgent = cfg["Snappshop:UserAgent"] ?? "SNV_q7eWZN52fp6tqZ3wVD",
                            NameInSnappShop = cfg["Snappshop:NameInSnappShop"] ?? "کوییک سل",
                            AuthMode = authMode,
                            OtpPhoneNumber = cfg["Snappshop:OtpPhoneNumber"]
                        };
                    });
                    services.AddSingleton<ISnappShopAuthProvider>(sp =>
                    {
                        var opts = sp.GetRequiredService<SnappShopClientOptions>();
                        return opts.AuthMode switch
                        {
                            SnappShopAuthMode.OtpOnly => new SnappShopOtpAuthProvider(opts),
                            SnappShopAuthMode.TokenThenOtp => new SnappShopCompositeAuthProvider(
                                new SnappShopTokenAuthProvider(opts),
                                new SnappShopOtpAuthProvider(opts)),
                            _ => new SnappShopTokenAuthProvider(opts)
                        };
                    });
                    services.AddSingleton<ISnappShopClient>(sp =>
                    {
                        var auth = sp.GetRequiredService<ISnappShopAuthProvider>();
                        var opts = sp.GetRequiredService<SnappShopClientOptions>();
                        return new SnappShopClient(auth, opts);
                    });

                    services.AddControllers();
                    services.AddSerilog();

                    // ---- AUTO-WIRE CRAWLER (reflection) ----
                    TryRegisterCrawlerServices(services);
                });

            // Named HttpClient -> Snappshop
            builder.Services.AddHttpClient("Snappshop", (sp, client) =>
            {
                var cfg = sp.GetRequiredService<IConfiguration>();
                var baseUrl = (cfg["Snappshop:AutomationBaseUrl"]
                               ?? cfg["Snappshop:BaseUrl"]
                               ?? "https://apix.snappshop.ir/automation/v1")
                    .TrimEnd('/') + "/";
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
                    var loaded = rtle.Types?.Where(t => t != null)?.Select(t => t!.FullName)?.ToArray()
                                 ?? Array.Empty<string>();
                    var errors = rtle.LoaderExceptions?.Select(e => e.Message)?.Distinct()?.ToArray()
                                 ?? Array.Empty<string>();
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
                    q = asm.GetTypes()
                           .Where(t => t.IsClass && !t.IsAbstract &&
                                       (t.Namespace?.EndsWith(".Providers") ?? false) &&
                                       t.Name.EndsWith("Provider"));
                }
                catch (ReflectionTypeLoadException rtle)
                {
                    q = (rtle.Types ?? Array.Empty<Type>())
                        .Where(t => t != null && t.IsClass && !t.IsAbstract &&
                                    (t!.Namespace?.EndsWith(".Providers") ?? false) &&
                                    t!.Name.EndsWith("Provider"))!;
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
                                   @params = m.GetParameters()
                                              .Select(p => new { p.Name, type = p.ParameterType.FullName })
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

            // Step 4A: HTML diagnostics
            app.MapGet("/debug/crawl/product/html", async ([FromQuery] string url, [FromQuery] bool init = true, [FromQuery] bool headless = false) =>
            {
                if (string.IsNullOrWhiteSpace(url))
                    return Results.Json(new { ok = false, statusCode = 400, message = "url is required" }, statusCode: 400);

                var diag = await WithProviderAndDriver(url, init, headless, async ctx =>
                {
                    var driver = ctx.driver;
                    string? title = null;
                    string? currentUrl = null;
                    int pageLength = 0;

                    if (driver != null)
                    {
                        try { title = GetProp(driver, "Title") as string; } catch { }
                        try { currentUrl = GetProp(driver, "Url") as string; } catch { }
                        try
                        {
                            var src = GetProp(driver, "PageSource") as string;
                            pageLength = src?.Length ?? 0;
                        }
                        catch { }
                    }

                    return new
                    {
                        ok = true,
                        statusCode = 200,
                        message = "ok",
                        headless,
                        init,
                        provider = ctx.providerType.FullName,
                        title,
                        currentUrl,
                        pageLength
                    };
                });

                return Results.Json(diag.body, statusCode: diag.status);
            });

            // Step 4B: Selector probe
            app.MapGet("/debug/crawl/product/probe", async ([FromQuery] string url, [FromQuery] bool init = true, [FromQuery] bool headless = false) =>
            {
                if (string.IsNullOrWhiteSpace(url))
                    return Results.Json(new { ok = false, statusCode = 400, message = "url is required" }, statusCode: 400);

                var probe = await WithProviderAndDriver(url, init, headless, async ctx =>
                {
                    var results = new List<object>();
                    if (ctx.driver == null)
                    {
                        return new
                        {
                            ok = true,
                            statusCode = 200,
                            message = "no driver — nothing to probe",
                            headless,
                            init,
                            provider = ctx.providerType.FullName,
                            matches = results
                        };
                    }

                    var locatorsObj = ctx.locatorsInstance;
                    var stringProps = locatorsObj?
                        .GetType()
                        .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                        .Where(p => p.CanRead && p.PropertyType == typeof(string))
                        .ToArray() ?? Array.Empty<PropertyInfo>();

                    var byType = FindTypeAcrossAssemblies("OpenQA.Selenium.By");
                    var byCss = byType?.GetMethod("CssSelector", BindingFlags.Public | BindingFlags.Static, new[] { typeof(string) });
                    var byXpath = byType?.GetMethod("XPath", BindingFlags.Public | BindingFlags.Static, new[] { typeof(string) });

                    var driverType = ctx.driver.GetType();
                    var findElements = byType == null
                        ? null
                        : driverType.GetMethod("FindElements", BindingFlags.Instance | BindingFlags.Public, new[] { byType });

                    var iWebElementType = FindTypeAcrossAssemblies("OpenQA.Selenium.IWebElement");
                    var countMethod = iWebElementType == null
                        ? null
                        : typeof(Enumerable).GetMethods(BindingFlags.Static | BindingFlags.Public)
                            .First(m => m.Name == "Count" && m.GetParameters().Length == 1)
                            .MakeGenericMethod(iWebElementType);

                    foreach (var p in stringProps.Take(24))
                    {
                        string name = p.Name;
                        string? sel = null;
                        try { sel = p.GetValue(locatorsObj) as string; } catch { }

                        if (string.IsNullOrWhiteSpace(sel)) continue;

                        object? by = null;
                        try
                        {
                            var trimmed = sel.TrimStart();
                            by = (trimmed.StartsWith("/") || trimmed.StartsWith("("))
                                ? byXpath?.Invoke(null, new object?[] { sel })
                                : byCss?.Invoke(null, new object?[] { sel });
                        }
                        catch { }

                        int count = -1;
                        string? error = null;
                        if (by != null && findElements != null && countMethod != null)
                        {
                            try
                            {
                                var list = findElements.Invoke(ctx.driver, new[] { by });
                                count = (int)countMethod.Invoke(null, new[] { list })!;
                            }
                            catch (TargetInvocationException tie)
                            {
                                error = tie.InnerException?.Message ?? tie.Message;
                            }
                            catch (Exception ex)
                            {
                                error = ex.Message;
                            }
                        }

                        results.Add(new { name, selector = sel, matches = count, error });
                    }

                    var genericList = new[]
                    {
                        "[class*=price]:not([class*=compare]):not([class*=old])",
                        "[id*=price]:not([id*=old])",
                        "meta[itemprop=price]",
                        "div:has([itemprop=price])"
                    };

                    foreach (var sel in genericList)
                    {
                        object? by = null;
                        try { by = byCss?.Invoke(null, new object?[] { sel }); } catch { }

                        int count = -1;
                        string? error = null;
                        if (by != null && findElements != null && countMethod != null)
                        {
                            try
                            {
                                var list = findElements.Invoke(ctx.driver, new[] { by });
                                count = (int)countMethod.Invoke(null, new[] { list })!;
                            }
                            catch (Exception ex) { error = ex.Message; }
                        }

                        results.Add(new { name = "generic", selector = sel, matches = count, error });
                    }

                    return new
                    {
                        ok = true,
                        statusCode = 200,
                        message = "ok",
                        headless,
                        init,
                        provider = ctx.providerType.FullName,
                        matches = results
                    };
                });

                return Results.Json(probe.body, statusCode: probe.status);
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

            // --- Production API group ---
            var api = app.MapGroup("/api/snappshop");

            // GET vendors (debug-style)
            api.MapGet("/vendors", DebugVendors);

            // GET products برای crawler / PS script
            api.MapGet("/products/{shopCode}", DebugProductsQuery);
            api.MapGet("/products/{shopCode}/{page:int}", DebugProductsPath);

            // هیچ MapPost برای /products/list یا /products/list-all اینجا ثبت نمی‌کنیم.
            // آن‌ها را ProductController هندل می‌کند.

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

            return Results.Json(new
            {
                ok = resp.IsSuccessStatusCode,
                statusCode = (int)resp.StatusCode,
                body
            });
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

            // Pure reverse proxy: همان JSON Snappshop + status code اصلی
            return Results.Content(body, "application/json", Encoding.UTF8, (int)resp.StatusCode);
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

            return Results.Content(body, "application/json", Encoding.UTF8, (int)resp.StatusCode);
        }

        // ========================= Helpers =========================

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

        private static void SetUA(HttpRequestMessage req, string? ua)
        {
            req.Headers.UserAgent.Clear();
            if (!string.IsNullOrWhiteSpace(ua))
                req.Headers.UserAgent.ParseAdd(ua);
        }

        // ========================= Reflection / DI helpers =========================

        private static void TryRegisterCrawlerServices(IServiceCollection services)
        {
            var asm = TryLoad("Crawler") ?? TryLoad("VWare.Services.Crawler");
            if (asm is null) return;

            var interfacesNs = asm.GetTypes()
                                  .FirstOrDefault(t => t.IsInterface && (t.Namespace?.EndsWith(".Interfaces") ?? false))
                                  ?.Namespace ?? "Crawler.Interfaces";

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
                    .FirstOrDefault(a => !a.IsDynamic &&
                                         string.Equals(a.GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase))
                    ?? Assembly.Load(new AssemblyName(assemblyName));
            }
            catch
            {
                return null;
            }
        }

        private static Type? FindTypeAcrossAssemblies(string fullName)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = a.GetType(fullName, throwOnError: false, ignoreCase: false);
                    if (t != null) return t;
                }
                catch { }
            }
            return null;
        }

        private static object? GetProp(object obj, string prop)
        {
            return obj.GetType()
                      .GetProperty(prop, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                      ?.GetValue(obj);
        }

        // Step 1: resolve provider name
        private static async Task<(bool ok, string? providerName, string message, int statusCode)>
            ResolveProviderNameViaReflection(IServiceProvider sp, string url)
        {
            var asm = TryLoad("Crawler") ?? TryLoad("VWare.Services.Crawler");
            if (asm is null)
                return (false, null, "Crawler.dll not found in AppDomain.", 501);

            var shopCreatorType = asm.GetTypes()
                                     .FirstOrDefault(t => t.IsAbstract &&
                                                          t.Name.Equals("ShopCreator", StringComparison.OrdinalIgnoreCase));

            if (shopCreatorType is not null)
            {
                var create = shopCreatorType.GetMethod(
                    "Create",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: new[] { typeof(string) },
                    modifiers: null);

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

            try
            {
                var host = new Uri(url).Host;
                var parts = host.Split('.', StringSplitOptions.RemoveEmptyEntries);
                var label = parts.Length >= 2 ? parts[^2] : parts[0];
                var nameStem = char.ToUpperInvariant(label[0]) + label[1..].ToLowerInvariant();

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

        // Step 2: crawl a single product by invoking provider.InitializeCrawler + GetDataAsync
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
            var nameStem = char.ToUpperInvariant(label[0]) + label[1..].ToLowerInvariant();

            var providerType = asm.GetTypes()
                                  .FirstOrDefault(t =>
                                      t.IsClass && !t.IsAbstract &&
                                      (t.Namespace?.EndsWith(".Providers", StringComparison.OrdinalIgnoreCase) ?? false) &&
                                      t.Name.Equals($"{nameStem}Provider", StringComparison.OrdinalIgnoreCase));

            if (providerType is null)
                return (false, null, $"No provider type matched for host '{host}'", 404,
                    new { host, guessed = $"{nameStem}Provider" });

            object provider;
            try { provider = Activator.CreateInstance(providerType)!; }
            catch (Exception ex)
            {
                return (false, null, $"Cannot instantiate provider '{providerType.FullName}': {ex.Message}", 500,
                    new { providerType = providerType.FullName });
            }

            var triedSteps = new List<string>();

            // Set IsActive=true if exists
            var isActiveProp = providerType.GetProperty("IsActive",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (isActiveProp?.CanWrite == true)
            {
                try
                {
                    isActiveProp.SetValue(provider, true);
                    triedSteps.Add("IsActive=true");
                }
                catch { }
            }

            // Prepare options/locators like production
            object? optionsInstance = null;
            object? locatorsInstance = null;
            try
            {
                var optionsType = FindTypeAcrossAssemblies("Domains.Models.Crawler.CrawlerOptions");
                var locatorsType = FindTypeAcrossAssemblies("Crawler.Models.Domains.CrawlerLocators");

                if (optionsType != null)
                {
                    optionsInstance = Activator.CreateInstance(optionsType);

                    var headlessProp = optionsType.GetProperty("Headless",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (headlessProp?.CanWrite == true)
                        try { headlessProp.SetValue(optionsInstance, true); } catch { }

                    var optionsProp = providerType.GetProperty("Options",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (optionsProp?.CanWrite == true)
                        try { optionsProp.SetValue(provider, optionsInstance); } catch { }

                    triedSteps.Add("Options=default");
                }

                if (locatorsType != null)
                {
                    locatorsInstance = Activator.CreateInstance(locatorsType);
                    triedSteps.Add("Locators=default");
                }

                // Call InitializeCrawler(url, options?, locators?)
                var initMethod = providerType.GetMethod("InitializeCrawler", BindingFlags.Instance | BindingFlags.Public);
                if (initMethod != null)
                {
                    object? ret;
                    var ps = initMethod.GetParameters();
                    if (ps.Length == 3)
                        ret = initMethod.Invoke(provider, new[] { url, optionsInstance, locatorsInstance });
                    else if (ps.Length == 1)
                        ret = initMethod.Invoke(provider, new object?[] { url });
                    else
                        ret = initMethod.Invoke(provider, new[] { url, optionsInstance, locatorsInstance });

                    if (ret is Task t)
                    {
                        await t.ConfigureAwait(false);
                    }

                    triedSteps.Add("InitializeCrawler called");
                }
            }
            catch (TargetInvocationException tie)
            {
                triedSteps.Add($"InitializeCrawler threw: {tie.InnerException?.Message ?? tie.Message}");
            }
            catch (Exception ex)
            {
                triedSteps.Add($"InitializeCrawler failed: {ex.Message}");
            }

            // Now choose best method (GetDataAsync / etc.)
            var candidates = new[]
            {
                "GetProductAsync","FetchProductAsync","ExtractProductAsync","ParseProductAsync",
                "GetAsync","FetchAsync","ExtractAsync","ParseAsync",
                "Get","Fetch","Extract","Parse",
                "GetDataAsync"
            };

            var methodsTried = new List<string>();
            MethodInfo? m = null;

            foreach (var name in candidates)
            {
                m = providerType.GetMethod(name,
                    BindingFlags.Instance | BindingFlags.Public,
                    binder: null,
                    types: new[] { typeof(string) },
                    modifiers: null);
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
                    return (false, null, $"No suitable method found on provider '{providerType.FullName}'", 501,
                        new { searched = candidates, anyStringParam = true, steps = triedSteps });

                methodsTried.Add($"<fallback> {m.Name}(string)");
            }

            object? retFinal;
            try
            {
                var invoked = m.Invoke(provider, new object?[] { url });
                if (invoked is Task t)
                {
                    await t.ConfigureAwait(false);
                    var tt = t.GetType();
                    var resultProp = tt.IsGenericType ? tt.GetProperty("Result") : null;
                    retFinal = resultProp != null ? resultProp.GetValue(t) : null;
                }
                else
                {
                    retFinal = invoked;
                }
            }
            catch (TargetInvocationException tie)
            {
                return (false, null,
                    $"Provider '{providerType.Name}.{m.Name}' threw: {tie.InnerException?.Message ?? tie.Message}",
                    500,
                    new { provider = providerType.FullName, method = m.Name, steps = triedSteps });
            }
            catch (Exception ex)
            {
                return (false, null, $"Reflection invoke failed: {ex.Message}", 500,
                    new { provider = providerType.FullName, method = m.Name, steps = triedSteps });
            }

            return (true,
                retFinal ?? new { note = "Method returned null/void" },
                "ok",
                200,
                new { provider = providerType.FullName, method = m.Name, tried = methodsTried, steps = triedSteps });
        }

        // Shared bootstrap for diagnostics endpoints
        private static async Task<(int status, object body)> WithProviderAndDriver(
            string url, bool init, bool headless,
            Func<(Type providerType, object provider, object? driver, object? optionsInstance, object? locatorsInstance), Task<object>> action)
        {
            var asm = TryLoad("Crawler") ?? TryLoad("VWare.Services.Crawler");
            if (asm is null) return (501, new { ok = false, statusCode = 501, message = "Crawler.dll not found" });

            string host;
            try { host = new Uri(url).Host; }
            catch (Exception ex) { return (400, new { ok = false, statusCode = 400, message = $"Invalid URL: {ex.Message}" }); }

            var parts = host.Split('.', StringSplitOptions.RemoveEmptyEntries);
            var label = parts.Length >= 2 ? parts[^2] : parts[0];
            var nameStem = char.ToUpperInvariant(label[0]) + label[1..].ToLowerInvariant();

            var providerType = asm.GetTypes()
                                  .FirstOrDefault(t =>
                                      t.IsClass && !t.IsAbstract &&
                                      (t.Namespace?.EndsWith(".Providers", StringComparison.OrdinalIgnoreCase) ?? false) &&
                                      t.Name.Equals($"{nameStem}Provider", StringComparison.OrdinalIgnoreCase));

            if (providerType is null)
                return (404, new { ok = false, statusCode = 404, message = $"No provider type for host '{host}'" });

            object provider;
            try { provider = Activator.CreateInstance(providerType)!; }
            catch (Exception ex)
            {
                return (500, new { ok = false, statusCode = 500, message = $"Cannot instantiate provider: {ex.Message}" });
            }

            var isActiveProp = providerType.GetProperty("IsActive",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (isActiveProp?.CanWrite == true)
                try { isActiveProp.SetValue(provider, true); } catch { }

            object? options = null;
            object? locators = null;
            object? driver = null;

            try
            {
                var optionsType = FindTypeAcrossAssemblies("Domains.Models.Crawler.CrawlerOptions");
                var locatorsType = FindTypeAcrossAssemblies("Crawler.Models.Domains.CrawlerLocators");

                if (optionsType != null)
                {
                    options = Activator.CreateInstance(optionsType);
                    var headlessProp = optionsType.GetProperty("Headless",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (headlessProp?.CanWrite == true)
                        try { headlessProp.SetValue(options, headless); } catch { }

                    var optionsProp = providerType.GetProperty("Options",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (optionsProp?.CanWrite == true)
                        try { optionsProp.SetValue(provider, options); } catch { }
                }

                if (locatorsType != null)
                {
                    locators = Activator.CreateInstance(locatorsType);
                }

                if (init)
                {
                    var initMethod = providerType.GetMethod("InitializeCrawler", BindingFlags.Instance | BindingFlags.Public);
                    if (initMethod != null)
                    {
                        object? ret;
                        var ps = initMethod.GetParameters();
                        if (ps.Length == 3)
                            ret = initMethod.Invoke(provider, new[] { url, options, locators });
                        else if (ps.Length == 1)
                            ret = initMethod.Invoke(provider, new object?[] { url });
                        else
                            ret = initMethod.Invoke(provider, new[] { url, options, locators });

                        if (ret is Task t)
                        {
                            await t.ConfigureAwait(false);
                            var tt = t.GetType();
                            var resultProp = tt.IsGenericType ? tt.GetProperty("Result") : null;
                            if (resultProp != null)
                                driver = resultProp.GetValue(t);
                        }
                        else
                        {
                            driver = ret;
                        }
                    }

                    if (driver == null)
                    {
                        var drvProp = providerType.GetProperty("Driver",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (drvProp != null)
                            driver = drvProp.GetValue(provider);
                    }
                }
            }
            catch (TargetInvocationException tie)
            {
                (driver as IDisposable)?.Dispose();
                return (500, new { ok = false, statusCode = 500, message = $"InitializeCrawler threw: {tie.InnerException?.Message ?? tie.Message}" });
            }
            catch (Exception ex)
            {
                (driver as IDisposable)?.Dispose();
                return (500, new { ok = false, statusCode = 500, message = $"InitializeCrawler failed: {ex.Message}" });
            }

            try
            {
                var body = await action((providerType, provider, driver, options, locators));
                return (200, body);
            }
            finally
            {
                (driver as IDisposable)?.Dispose();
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
                                          .FirstOrDefault(t => t.IsAbstract &&
                                                               t.Name.Equals("ShopCreator", StringComparison.OrdinalIgnoreCase))
                                          ?.FullName ?? "(missing)";

            var iShopFactoryTypeName = FirstExistingType("Crawler.Interfaces.IShopFactory",
                "VWare.Services.Crawler.Interfaces.IShopFactory");

            return new
            {
                assemblies = loaded,
                crawlerAssemblyDetected = crawlerAsmName ?? "(none)",
                types = new { shopCreator = shopCreatorTypeName, iShopFactory = iShopFactoryTypeName ?? "(missing)" }
            };
        }
    }
}

