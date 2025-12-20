using System;
using System.IO;
using Application.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace VWare.Crawler.Service;

public sealed class DesignTimeCrawlerDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connectionString = GetConnectionStringFromEnvironment();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            var root = FindRepositoryRoot();
            var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Development";

            var configuration = new ConfigurationBuilder()
                .SetBasePath(root)
                .AddJsonFile("Client/VWare.Crawler.Service/appsettings.json", optional: true, reloadOnChange: false)
                .AddJsonFile($"Client/VWare.Crawler.Service/appsettings.{environment}.json", optional: true, reloadOnChange: false)
                .AddEnvironmentVariables(prefix: "VWARE_CRAWLER_")
                .AddEnvironmentVariables()
                .Build();

            connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is missing. Set VWARE_CRAWLER_ConnectionStrings__DefaultConnection or update Client/VWare.Crawler.Service/appsettings.json.");
        }

        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
        optionsBuilder.UseSqlServer(connectionString);

        return new ApplicationDbContext(optionsBuilder.Options);
    }

    private static string? GetConnectionStringFromEnvironment()
    {
        return Environment.GetEnvironmentVariable("VWARE_CRAWLER_CONNECTION_STRING")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? Environment.GetEnvironmentVariable("VWARE_CONNECTION_STRING");
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory ?? Directory.GetCurrentDirectory());

        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Viravin.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Could not locate Viravin.sln. Run EF commands from inside the repository or set VWARE_CRAWLER_CONNECTION_STRING.");
    }
}
