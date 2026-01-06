---
name: vware-dotnet
description: VWare .NET development patterns and conventions. Use when creating new services, adding features, debugging issues, or understanding the project architecture and coding standards.
allowed-tools: Read, Grep, Glob, Bash(dotnet:*)
---

# VWare .NET Development Guide

## Overview
VWare is a .NET 9 solution for e-commerce price management, web scraping, and marketplace integration.

## Project Structure
```
VWare/
├── Client/                           # Main services
│   ├── VWare.Calculator.Service/     # Price calculation
│   ├── VWare.Crawler.Service/        # Web scraping
│   ├── VWare.SnappShop.Service/      # SnappShop integration
│   ├── Viravin.TapsiShop.Service/    # TapsiShop integration
│   ├── VWare.TelegramBot.Service/    # Telegram notifications
│   └── VWare.SnappShop.Automation.Service/
├── Domains/                          # Domain models
│   ├── Domains/
│   └── Persistence/
├── Services/                         # Shared services
│   ├── Calculator/
│   ├── Crawler/
│   └── Authentication/
├── GiliX*/                           # Common utilities
├── tests/                            # Test projects
└── Test/                             # Lab/fixtures
```

## Technology Stack
- .NET 9
- Entity Framework Core (SQL Server)
- Serilog (logging)
- Google Sheets API
- HtmlAgilityPack (web scraping)
- xUnit (testing)

## Common Commands

### Build
```bash
dotnet build
dotnet build Client/VWare.Calculator.Service
```

### Run
```bash
dotnet run --project Client/VWare.Calculator.Service
```

### Test
```bash
dotnet test
dotnet test --filter "FullyQualifiedName~TestName"
```

### Database Migrations
```bash
dotnet ef migrations add MigrationName --project Domains/Persistence
dotnet ef database update --project Domains/Persistence
```

## Coding Conventions

### Naming
- Services: `*Service.cs`
- Interfaces: `I*.cs`
- Options: `*Options.cs`
- Models: Descriptive names in `Models/` or `Domain/`

### Project Organization
```
ServiceName/
├── Core/              # Business logic
│   ├── Domain/        # Domain models
│   ├── Interfaces/    # Contracts
│   ├── Models/        # DTOs
│   └── Qa/            # QA components
├── Infrastructure/    # External integrations
├── Options/           # Configuration classes
├── Program.cs
└── appsettings.json
```

### Configuration Pattern
```csharp
// Options class
public class ServiceOptions
{
    public bool Enabled { get; set; }
    public string ConnectionString { get; set; }
}

// Registration
services.Configure<ServiceOptions>(
    configuration.GetSection("ServiceOptions"));

// Usage
public class MyService
{
    private readonly ServiceOptions _options;
    public MyService(IOptions<ServiceOptions> options)
    {
        _options = options.Value;
    }
}
```

### Logging Pattern
```csharp
using Serilog;

public class MyService
{
    private static readonly ILogger _logger =
        Log.ForContext<MyService>();

    public void DoWork()
    {
        _logger.Information("Starting work for {Item}", itemName);
        _logger.Error(ex, "Failed to process {Item}", itemName);
    }
}
```

### Interface Segregation
```csharp
// Small, focused interfaces
public interface ICrawlProvider
{
    Task<CrawlFetchResult> FetchAsync(CrawlTarget target);
}

public interface IPageParser
{
    CrawlParseResult Parse(string html);
}
```

## Common Patterns

### GoogleSheets Integration
```csharp
var credential = GoogleCredential
    .FromFile(credentialsPath)
    .CreateScoped(SheetsService.Scope.Spreadsheets);

var service = new SheetsService(new BaseClientService.Initializer
{
    HttpClientInitializer = credential,
    ApplicationName = "VWare"
});
```

### Timezone Handling (CRITICAL)
```csharp
// Always convert to Tehran timezone for display/export
var tehranZone = TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
var tehranTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tehranZone);
```

### Retry Pattern
```csharp
private const int MaxRetries = 3;
private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(2);

for (int attempt = 0; attempt < MaxRetries; attempt++)
{
    try
    {
        return await DoWorkAsync();
    }
    catch (Exception ex) when (attempt < MaxRetries - 1)
    {
        await Task.Delay(InitialDelay * (attempt + 1));
    }
}
```

### Price Handling
```csharp
// Prices in Toman (not Rial)
// Round to nearest 1000
var roundedPrice = Math.Round(price / 1000) * 1000;
```

## appsettings.json Structure
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=VWareDB;..."
  },
  "Settings": {
    "Active": true,
    "GoogleSheet": { ... },
    "Calculator": { ... }
  },
  "Serilog": {
    "MinimumLevel": "Information",
    "WriteTo": [
      { "Name": "Console" },
      { "Name": "File", "Args": { "path": "logs/app-.log" } }
    ]
  }
}
```

## Testing Patterns

### Unit Test Structure
```csharp
public class MyServiceTests
{
    [Fact]
    public async Task Method_Scenario_ExpectedResult()
    {
        // Arrange
        var sut = new MyService();

        // Act
        var result = await sut.DoWorkAsync();

        // Assert
        Assert.Equal(expected, result);
    }
}
```

### Using Fixtures
```csharp
// Load HTML fixtures for parser tests
var html = File.ReadAllText("Fixtures/shop/product-page.html");
var parser = new ShopParser();
var result = parser.Parse(html);
```

## Debugging Tips
1. Check `logs/` directory for service logs
2. Use `appsettings.Development.json` for local settings
3. Set Serilog MinimumLevel to "Debug" for verbose output
4. Use `--environment Development` for dev configuration
