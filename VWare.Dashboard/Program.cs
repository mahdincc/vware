using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VWare.Dashboard.Models;
using VWare.Dashboard.Services;
var builder = WebApplication.CreateBuilder(args);

// Add server-side Blazor and controllers
builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();
builder.Services.AddControllers();

// Http client for UI -> API calls
builder.Services.AddHttpClient();

// Bind dashboard options (safe defaults when config is missing)
builder.Services.Configure<DashboardServiceOptions>(builder.Configuration.GetSection("Dashboard:Services"));
builder.Services.Configure<DashboardPanelOptions>(builder.Configuration.GetSection("Dashboard:Panels"));

// OpenRouter AI configuration
builder.Services.Configure<OpenRouterOptions>(builder.Configuration.GetSection(OpenRouterOptions.SectionName));
builder.Services.AddHttpClient<IOpenRouterClient, OpenRouterClient>();

// SkillsMP API configuration
builder.Services.Configure<SkillsmpOptions>(builder.Configuration.GetSection(SkillsmpOptions.SectionName));
builder.Services.AddHttpClient<ISkillsmpClient, SkillsmpClient>();

// Register calculator runner
builder.Services.AddSingleton<ICalculatorRunner, DummyCalculatorRunner>();

// Service status providers
builder.Services.AddSingleton<IServiceStatusProvider, SnappshopLinkFillerStatusProvider>();
builder.Services.AddSingleton<IServiceStatusProvider, TapsiShopStatusProvider>();
builder.Services.AddSingleton<IServiceStatusProvider, CalculatorServiceStatusProvider>();
builder.Services.AddSingleton<IServiceStatusProvider, SnappShopClientStatusProvider>();
builder.Services.AddSingleton<IServiceStatusProvider, SnappShopServiceStatusProvider>();
builder.Services.AddSingleton<ServiceStatusAggregator>();

// Panel summary providers
builder.Services.AddSingleton<IPanelSummaryProvider, SnappShopPanelSummaryProvider>();
builder.Services.AddSingleton<IPanelSummaryProvider, TapsiShopPanelSummaryProvider>();
builder.Services.AddSingleton<PanelSummaryAggregator>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();

app.MapControllers();      // map controller endpoints
app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

// lightweight health/log endpoints (optional)
app.MapGet("/api/simple-status", (IWebHostEnvironment env) =>
{
    return Results.Json(new { running = true, lastRun = DateTimeOffset.UtcNow, environment = env.EnvironmentName });
});

app.Run();
