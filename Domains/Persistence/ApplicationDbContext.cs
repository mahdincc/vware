using Domains;
using Domains.Models.Calculator;
using Microsoft.EntityFrameworkCore;

namespace Application.Persistence;

public class ApplicationDbContext : DbContext
{
    // Nullable – برای سناریوهایی که کانکشن‌استرینگ مستقیم پاس می‌دیم
    private readonly string? _connectionString;

    public ApplicationDbContext()
    {
    }

    public ApplicationDbContext(string connectionString)
    {
        _connectionString = connectionString;
    }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    #region Tables
    public DbSet<Product> Products { get; set; }
    public DbSet<Crawler> Crawlers { get; set; }
    public DbSet<CrawlerRun> CrawlerRuns { get; set; }
    public DbSet<CalculatorRun> CalculatorRuns { get; set; }
    public DbSet<CrawlerPage> CrawlerPages { get; set; }
    public DbSet<CrawlerNormalizedItem> CrawlerNormalizedItems { get; set; }
    public DbSet<Shop> Shops { get; set; }
    public DbSet<PriceUpdate> PriceUpdate { get; set; }
    public DbSet<ProductPriceUpdate> ProductsPriceUpdate { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<UserToken> UserTokens { get; set; }
    public DbSet<SnappShopProduct> SnappShopProducts { get; set; }
    public DbSet<VWareProduct> VWareProducts { get; set; }
    public DbSet<VWareProductVariant> VWareProductVariants { get; set; }
    public DbSet<MarketplaceListing> MarketplaceListings { get; set; }
    public DbSet<MarketplaceListingVariantMap> MarketplaceListingVariantMaps { get; set; }
    public DbSet<SupplierOffer> SupplierOffers { get; set; }
    public DbSet<PurchasePriceSnapshot> PurchasePriceSnapshots { get; set; }
    public DbSet<SupplierOfferPrice> SupplierOfferPrices { get; set; }
    public DbSet<SnappShopOfferSnapshot> SnappShopOfferSnapshots { get; set; }
    public DbSet<ProductAlias> ProductAliases { get; set; }
    public DbSet<SupplierPriceEvent> SupplierPriceEvents { get; set; }
    public DbSet<CrawlAttempt> CrawlAttempts { get; set; }
    public DbSet<ListingPriceDecision> ListingPriceDecisions { get; set; }
    public DbSet<CalculatorSuccessTracking> CalculatorSuccessTracking { get; set; }
    public DbSet<CrawlRunKpiSnapshot> CrawlRunKpiSnapshots { get; set; }
    // برای SnappShopPricingInput نیازی به DbSet پراپرتی نیست؛ با کانفیگ در OnModelCreating مپ می‌شود
    #endregion

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // تمام IEntityTypeConfiguration<...> ها (مثل SnappShopPricingInputConfiguration)
        // را به‌طور خودکار از همین اسمبلی لود می‌کند
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // اگر قبلاً کانفیگ شده (مثلاً توی HostBuilder) دوباره اوررایت نکن
        if (optionsBuilder.IsConfigured)
            return;

        var connectionString = _connectionString;

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            // دیفالت لوکال برای همه‌ی کالرها
            connectionString =
                "Server=localhost;Database=VWareDB;Trusted_Connection=True;TrustServerCertificate=True;";
        }

        optionsBuilder
            .UseLazyLoadingProxies()
            .UseSqlServer(connectionString);
    }
}
