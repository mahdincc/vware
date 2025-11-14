using Domains;
using GiliX.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Persistence;

public class ApplicationDbContext : DbContext
{
    private readonly string _connectionString;

    public ApplicationDbContext() : base()
    {
        //Database.Migrate();
        //Database.EnsureCreated();
    }

    public ApplicationDbContext(string connectionString) : base()
    {
        _connectionString = connectionString;
    }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
        //Database.Migrate();
        //Database.EnsureCreated();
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
        if (!optionsBuilder.IsConfigured)
        {
            // Default connection string (Windows Authentication)
            var connectionString =
                "Server=localhost;Database=VWareDB;Trusted_Connection=True;TrustServerCertificate=True;";

            // If a custom connection string was passed via constructor, override the default
            if (!_connectionString.IsNullOrEmpty())
            {
                connectionString = _connectionString;
            }

            optionsBuilder
                .UseLazyLoadingProxies()
                .UseSqlServer(connectionString);
        }
    }
}
