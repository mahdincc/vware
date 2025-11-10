using System.Net.Http.Headers;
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
                });

            builder.Services.AddSerilog();
            builder.Services.AddControllers();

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
            api.MapGet("/vendors", DebugVendors); // same impl
            api.MapGet("/products/{shopCode}", DebugProductsQuery); // same impl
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

        // /.../products/{shopCode}?page=1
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

        // /.../products/{shopCode}/{page}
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

        // POST /api/snappshop/products/list-all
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
                    continue; // retry same page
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
    }
}
