using System.Net.Http;
using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using VWare.SnappShop.Service.Clients;
using VWare.SnappShop.Service.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<SnappshopOptions>(builder.Configuration.GetSection("Snappshop"));

builder.Services.AddHttpClient("Snappshop", (serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<SnappshopOptions>>().Value;
    ConfigureSnappshopClient(client, options);
});

builder.Services.AddHttpClient<SnappshopClient>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<SnappshopOptions>>().Value;
    ConfigureSnappshopClient(client, options);
});

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.MapGet("/debug/snappshop/vendors", async (
    IHttpClientFactory hcf,
    Microsoft.Extensions.Options.IOptions<SnappshopOptions> opt,
    HttpRequest http,
    CancellationToken ct) =>
{
    var client = hcf.CreateClient("Snappshop");

    // Read token from header; fallback to options
    var auth = http.Headers.Authorization.ToString();
    var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        ? auth.Substring("Bearer ".Length).Trim()
        : auth?.Trim();
    if (string.IsNullOrWhiteSpace(token)) token = opt.Value.Token;

    // Read UA from header; fallback to options
    var ua = http.Headers.UserAgent.ToString();
    if (string.IsNullOrWhiteSpace(ua)) ua = opt.Value.UserAgent;

    using var req = new HttpRequestMessage(HttpMethod.Get, "vendors");
    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    req.Headers.UserAgent.Clear();
    req.Headers.UserAgent.ParseAdd(ua);

    var resp = await client.SendAsync(req, ct);
    var body = await resp.Content.ReadAsStringAsync(ct);

    return Results.Json(new { ok = resp.IsSuccessStatusCode, statusCode = (int)resp.StatusCode, body });
});

app.Run();

static void ConfigureSnappshopClient(HttpClient client, SnappshopOptions options)
{
    if (!string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        client.BaseAddress = new Uri(options.BaseUrl);
    }

    if (string.IsNullOrWhiteSpace(options.Token))
    {
        client.DefaultRequestHeaders.Authorization = null;
    }
    else
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.Token);
    }

    client.DefaultRequestHeaders.UserAgent.Clear();
    if (!string.IsNullOrWhiteSpace(options.UserAgent))
    {
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
    }
}
