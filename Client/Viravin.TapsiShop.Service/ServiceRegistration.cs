using Application.Persistence;
using Domains.ViewModels.TapsiShop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Viravin.TapsiShop.Service.Cache;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Core.Locking;
using Viravin.TapsiShop.Service.Core.Qa;
using Viravin.TapsiShop.Service.Helper;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services;
using Viravin.TapsiShop.Service.Services.Interfaces;

namespace Viravin.TapsiShop.Service;

/// <summary>
/// Shared DI registration helpers that eliminate duplication across the various
/// run-modes in <see cref="Program"/> (auto-update, reconcile, sync, QA, etc.).
/// Each method registers a logically cohesive group of services that callers can
/// compose as needed.
/// </summary>
public static class ServiceRegistration
{
    /// <summary>
    /// Registers the <see cref="ApplicationDbContext"/> with connection string
    /// resolution logic (tries DefaultConnection, then VWareDB).
    /// Used by all modes that need database access.
    /// </summary>
    public static IServiceCollection AddVWareDatabase(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ApplicationDbContext>(options =>
        {
            var cs = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(cs))
                cs = configuration.GetConnectionString("VWareDB");

            if (string.IsNullOrWhiteSpace(cs))
            {
                throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' or 'VWareDB' is not configured. Check appsettings.json.");
            }

            options.UseLazyLoadingProxies()
                   .UseSqlServer(cs);
        });

        return services;
    }

    /// <summary>
    /// Binds common configuration sections used by most run modes:
    /// Settings, TapsiPricing, TapsiApi, TapsiShop, TapsiTokenStore,
    /// SupplierPriceColumns, TapsiIndependentPrice, GoogleSheet.
    /// </summary>
    public static IServiceCollection AddCoreTapsiOptions(
        this IServiceCollection services, HostBuilderContext context)
    {
        services.Configure<SettingsViewModel>(context.Configuration.GetSection("Settings"));
        services.Configure<TapsiIndependentPriceOptions>(context.Configuration.GetSection("TapsiIndependentPrice"));
        services.Configure<TapsiPricingOptions>(context.Configuration.GetSection("TapsiPricing"));
        services.Configure<GoogleSheetOptions>(context.Configuration.GetSection("GoogleSheet"));
        services.Configure<TapsiApiOptions>(context.Configuration.GetSection("TapsiApi"));
        services.Configure<TapsiShopOptions>(context.Configuration.GetSection("TapsiShop"));
        services.Configure<TapsiTokenStoreOptions>(context.Configuration.GetSection("TapsiTokenStore"));
        services.Configure<SupplierPriceColumnsOptions>(context.Configuration.GetSection("SupplierPriceColumns"));

        return services;
    }

    /// <summary>
    /// Registers <see cref="ITapsiTokenStore"/> (file-based) and <see cref="TapsiTokenManager"/>
    /// for vendor token lifecycle management (refresh, cache, persist).
    /// </summary>
    public static IServiceCollection AddTapsiTokenManagement(
        this IServiceCollection services)
    {
        services.AddSingleton<ITapsiTokenStore, FileTapsiTokenStore>();
        services.AddSingleton<TapsiTokenManager>();
        return services;
    }

    /// <summary>
    /// Registers the pricing pipeline: pricing engine, supplier price provider,
    /// input mapper, category pricing, catalog reader, and HTTP clients.
    /// Does NOT include Worker, QA sink, or run-lock.
    /// </summary>
    public static IServiceCollection AddTapsiPricingPipeline(
        this IServiceCollection services, HostBuilderContext context)
    {
        ConfigureCategoryPricingServices(context, services);

        services.AddSingleton<CacheService>();
        services.AddSingleton(typeof(GoogleSheetsHelper));
        services.AddHttpClient();
        services.AddTapsiCatalogReader();

        services.AddSingleton<ITapsiPriceCalculator, TapsiPriceCalculator>();
        services.AddSingleton<ITapsiSupplierPriceProvider, TapsiSupplierPriceProvider>();
        services.AddSingleton<ITapsiPricingEngine, TapsiPricingEngine>();
        services.AddSingleton<ITapsiPricingInputMapper, TapsiPricingInputMapper>();

        return services;
    }

    /// <summary>
    /// Registers the <see cref="Worker"/>, stock reset, QA sink, run lock,
    /// and verification service. Call after <see cref="AddTapsiPricingPipeline"/>
    /// for price-update and auto-update modes.
    /// </summary>
    public static IServiceCollection AddTapsiWorkerPipeline(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<TapsiPriceVerificationService>();
        services.AddSingleton<ClearTapsiStock>();
        services.AddTapsiQaSink(configuration);
        services.Configure<RunLockOptions>(configuration.GetSection("RunLock"));
        services.AddSingleton<IRunLock, FileRunLock>();
        services.AddSingleton<Worker>();
        return services;
    }

    /// <summary>
    /// Configures category-based pricing: supplier sourcing, category source,
    /// category pricing options, and the category-to-profile mapping dictionary.
    /// </summary>
    public static void ConfigureCategoryPricingServices(
        HostBuilderContext context, IServiceCollection services)
    {
        services.Configure<TapsiSupplierSourcingOptions>(context.Configuration.GetSection("TapsiSupplierSourcing"));
        services.Configure<TapsiCategorySourceOptions>(context.Configuration.GetSection("TapsiCategorySource"));
        services.Configure<TapsiCategoryPricingOptions>(context.Configuration.GetSection("TapsiCategoryPricing"));

        var mappingsSection = context.Configuration.GetSection("TapsiCategoryMappings");
        var rawMappings = mappingsSection.Get<Dictionary<string, string>>() ?? new Dictionary<string, string>();
        var normalizedMappings = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var entry in rawMappings)
        {
            var key = entry.Key?.Trim();
            var value = entry.Value?.Trim();
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(value))
            {
                continue;
            }

            normalizedMappings[key] = value;
        }

        services.AddSingleton<IReadOnlyDictionary<string, string>>(normalizedMappings);
        services.AddSingleton<ICategoryProfileResolver, CategoryProfileResolver>();
    }
}
