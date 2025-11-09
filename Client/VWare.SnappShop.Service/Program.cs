using System.Net.Http.Headers;
using Application.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;
using SnappShopAdmin.Services;
using VWare.SnappShop.Service.Infrastructure;

namespace VWare.SnappShop.Service
{
    public class Program
    {
        public static void Main(string[] args)
        {
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning)
                .WriteTo.Console()
                .CreateBootstrapLogger();

            var builder = WebApplication.CreateBuilder(args);

            builder.Host
                .UseSerilog()
                .ConfigureAppConfiguration((context, config) =>
                {
                    config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                })
                .ConfigureServices((context, services) =>
                {
                    services.AddDbContext<ApplicationDbContext>(options =>
                    {
                        var connectionString = context.Configuration.GetConnectionString("DefaultConnection");
                        options
                            .UseLazyLoadingProxies()
                            .UseSqlServer(connectionString, sql =>
                            {
                                sql.EnableRetryOnFailure(
                                    maxRetryCount: 5,
                                    maxRetryDelay: TimeSpan.FromSeconds(10),
                                    errorNumbersToAdd: null);
                            });
                    });

                    services.Configure<Models.SettingsModel>(context.Configuration.GetSection("Settings"));

                    services.AddSingleton<DbService>();
                    services.AddSingleton<LoginService>();
                    services.AddSingleton<InformationService>();
                    services.AddSingleton<OrderService>();
                    services.AddSingleton<ProductService>();
                });

            // Serilog + Controllers
            builder.Services.AddSerilog();
            builder.Services.AddControllers();

            // HttpClient for Snappshop (BaseUrl from config or default)
            builder.Services.AddHttpClient("Snappshop", (sp, client) =>
            {
                var cfg = sp.GetRequiredService<IConfiguration>();
                var baseUrl = cfg["Snappshop:BaseUrl"] ?? "https://apix.snappshop.ir/automation/v1/"; // note the trailing slash
                client.BaseAddress = new Uri(baseUrl);

                var ua = cfg["Snappshop:UserAgent"];
                if (!string.IsNullOrWhiteSpace(ua))
                    client.DefaultRequestHeaders.UserAgent.ParseAdd(ua);
            });

            var app = builder.Build();

            app.UseSerilogRequestLogging();
            app.UseHttpsRedirection();
            app.UseAuthorization();

            app.MapControllers();

            // Quick sanity route
            app.MapGet("/ping", () => Results.Text("pong"));

            // Debug route to prove headers and connectivity to Snappshop
            app.MapGet("/debug/snappshop/vendors", async (
                [FromServices] IHttpClientFactory hcf,
                [FromServices] IConfiguration cfg,
                HttpRequest http,
                CancellationToken ct) =>
            {
                var client = hcf.CreateClient("Snappshop");

                // Token from Authorization header → fallback to config
                var auth = http.Headers.Authorization.ToString();
                var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    ? auth.Substring("Bearer ".Length).Trim()
                    : auth?.Trim();
                if (string.IsNullOrWhiteSpace(token))
                    token = cfg["Snappshop:Token"];

                // User-Agent from header → fallback to config
                var ua = http.Headers.UserAgent.ToString();
                if (string.IsNullOrWhiteSpace(ua))
                    ua = cfg["Snappshop:UserAgent"];

                using var req = new HttpRequestMessage(HttpMethod.Get, "vendors");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                req.Headers.UserAgent.Clear();
                req.Headers.UserAgent.ParseAdd(ua);

                var resp = await client.SendAsync(req, ct);
                var body = await resp.Content.ReadAsStringAsync(ct);

                return Results.Json(new { ok = resp.IsSuccessStatusCode, statusCode = (int)resp.StatusCode, body });
            });

            app.MapGet("/debug/snappshop/config", ([FromServices] IConfiguration cfg) =>
            {
                var baseUrl = cfg["Snappshop:BaseUrl"] ?? "(null)";
                var userAgent = cfg["Snappshop:UserAgent"] ?? "(null)";
                return Results.Json(new { baseUrl, userAgent });
            });

            app.MapGet("/debug/snappshop/products/{shopCode}", async (
    [FromServices] IHttpClientFactory hcf,
    [FromServices] IConfiguration cfg,
    string shopCode,
    int page,
    HttpRequest http,
    CancellationToken ct) =>
            {
                var client = hcf.CreateClient("Snappshop");

                // token from header → fallback to config
                var auth = http.Headers.Authorization.ToString();
                var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    ? auth.Substring("Bearer ".Length).Trim()
                    : auth?.Trim();
                if (string.IsNullOrWhiteSpace(token))
                    token = cfg["Snappshop:Token"];

                // UA from header → fallback to config
                var ua = http.Headers.UserAgent.ToString();
                if (string.IsNullOrWhiteSpace(ua))
                    ua = cfg["Snappshop:UserAgent"];

                var url = $"vendors/{shopCode}/products?page={(page < 1 ? 1 : page)}";
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                req.Headers.UserAgent.Clear();
                req.Headers.UserAgent.ParseAdd(ua);

                var resp = await client.SendAsync(req, ct);
                var body = await resp.Content.ReadAsStringAsync(ct);

                return Results.Json(new { ok = resp.IsSuccessStatusCode, statusCode = (int)resp.StatusCode, body, url });
            });

            app.Run();
        }
    }
}
