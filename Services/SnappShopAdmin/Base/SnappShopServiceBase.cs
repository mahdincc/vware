using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using SnappShopAdmin.Options;

namespace SnappShopAdmin.Base;

public abstract class SnappShopServiceBase : BaseClass
{
    private readonly SnappShopOptions _options;

    protected SnappShopServiceBase()
        : this((SnappShopOptions?)null)
    {
    }

    protected SnappShopServiceBase(IOptions<SnappShopOptions> options)
        : this(options?.Value)
    {
    }

    protected SnappShopServiceBase(SnappShopOptions? options)
    {
        _options = options ?? LoadOptions();
    }

    protected SnappShopOptions Options => _options;

    protected string GetVendorId(string? fallback = null)
    {
        if (!string.IsNullOrWhiteSpace(_options.VendorId))
        {
            return _options.VendorId;
        }

        if (!string.IsNullOrWhiteSpace(_options.ShopCode))
        {
            return _options.ShopCode;
        }

        if (!string.IsNullOrWhiteSpace(fallback))
        {
            return fallback;
        }

        throw new InvalidOperationException("SnappShop vendor id is not configured.");
    }

    protected string GetShopCode(string? fallback = null)
    {
        if (!string.IsNullOrWhiteSpace(_options.ShopCode))
        {
            return _options.ShopCode;
        }

        if (!string.IsNullOrWhiteSpace(fallback))
        {
            return fallback;
        }

        if (!string.IsNullOrWhiteSpace(_options.VendorId))
        {
            return _options.VendorId;
        }

        throw new InvalidOperationException("SnappShop shop code is not configured.");
    }

    protected string GetBaseUrl()
    {
        return string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://apix.snappshop.ir"
            : _options.BaseUrl.TrimEnd('/');
    }

    protected string GetAutomationBaseUrl()
    {
        if (!string.IsNullOrWhiteSpace(_options.AutomationBaseUrl))
            return _options.AutomationBaseUrl.TrimEnd('/');

        return $"{GetBaseUrl()}/automation/v1";
    }

    protected string GetUserAgent()
    {
        return string.IsNullOrWhiteSpace(_options.UserAgent)
            ? "REPLACE_WITH_UNIQUE_CODE"
            : _options.UserAgent;
    }

    protected string BuildUrl(string relativePath)
    {
        relativePath = relativePath.TrimStart('/');
        return $"{GetBaseUrl()}/{relativePath}";
    }

    protected string BuildAutomationUrl(string relativePath)
    {
        relativePath = relativePath.TrimStart('/');
        return $"{GetAutomationBaseUrl()}/{relativePath}";
    }

    private static SnappShopOptions LoadOptions()
    {
        var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                          ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                          ?? "Production";

        var builder = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false);

        if (!string.IsNullOrWhiteSpace(environment))
        {
            builder.AddJsonFile($"appsettings.{environment}.json", optional: true, reloadOnChange: false);
        }

        builder.AddEnvironmentVariables();

        var configuration = builder.Build();

        var options = new SnappShopOptions();
        configuration.GetSection("SnappShop").Bind(options);
        configuration.GetSection("Snappshop").Bind(options);
        return options;
    }
}
