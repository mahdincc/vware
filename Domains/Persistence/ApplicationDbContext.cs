using Domains;
using Microsoft.EntityFrameworkCore;

namespace Application.Persistence;

public class ApplicationDbContext : DbContext
{
    // Make it nullable – sometimes it's not set (CLI, DI without param)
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

    #region Table
    public DbSet<Product> Products { get; set; }
    public DbSet<Crawler> Crawlers { get; set; }
    public DbSet<Shop> Shops { get; set; }
    public DbSet<PriceUpdate> PriceUpdate { get; set; }
    public DbSet<ProductPriceUpdate> ProductsPriceUpdate { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<UserToken> UserTokens { get; set; }
    public DbSet<SnappShopProduct> SnappShopProducts { get; set; }
    #endregion

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Always ensure there is a valid connection string, even if DI already configured options.
        var connectionString = _connectionString;

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            // Default local connection for ALL callers (CLI + services)
            connectionString =
                "Server=localhost;Database=VWareDB;Trusted_Connection=True;TrustServerCertificate=True;";
        }

        // Force EF to use this connection string
        optionsBuilder
            .UseLazyLoadingProxies()
            .UseSqlServer(connectionString);
    }
}
