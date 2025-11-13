using Domains.Models.Calculator;
using Microsoft.EntityFrameworkCore;

namespace Viravin.Calculator.Infrastructure
{
    public class VWareDbContext : DbContext
    {
        private readonly string _connectionString;

        public VWareDbContext(string connectionString)
        {
            _connectionString = connectionString;
        }

        public DbSet<CrawlerProduct> CrawlerProducts { get; set; } = null!;
        public DbSet<CrawlerResultEntity> CrawlerResults { get; set; } = null!;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                optionsBuilder.UseSqlServer(_connectionString);
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<CrawlerProduct>(e =>
            {
                e.ToTable("CrawlerProducts");
                e.HasIndex(x => new { x.SnappShopId, x.SnappShopColor }).IsUnique();
            });

            modelBuilder.Entity<CrawlerResultEntity>(e =>
            {
                e.ToTable("CrawlerResults");
                e.HasOne(r => r.Product)
                    .WithMany()
                    .HasForeignKey(r => r.ProductId);
            });
        }
    }
}
