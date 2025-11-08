using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VWare.Dashboard.Services;

var builder = WebApplication.CreateBuilder(args);

// Add server-side Blazor and controllers
builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();
builder.Services.AddControllers();

// Http client for UI -> API calls
builder.Services.AddHttpClient();

// Register calculator runner
builder.Services.AddSingleton<ICalculatorRunner, DummyCalculatorRunner>();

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
    return Results.Json(new { running = true, lastRun = DateTime.Now, environment = env.EnvironmentName });
});

app.Run();
