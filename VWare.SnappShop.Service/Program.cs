using System;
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
