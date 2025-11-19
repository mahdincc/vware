using Microsoft.EntityFrameworkCore;

namespace Viravin.TapsiShop.Service.Data
{
    public class TapsiCalculatorDbContext : DbContext
    {
        public TapsiCalculatorDbContext(DbContextOptions<TapsiCalculatorDbContext> options)
            : base(options)
        {
        }

        public DbSet<CrawlerProductEntity> CrawlerProducts => Set<CrawlerProductEntity>();
        public DbSet<CrawlerResultEntity> CrawlerResults => Set<CrawlerResultEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<CrawlerProductEntity>(entity =>
            {
                entity.ToTable("CrawlerProducts");
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.SnappShopId, e.SnappShopColor }).IsUnique();
            });

            modelBuilder.Entity<CrawlerResultEntity>(entity =>
            {
                entity.ToTable("CrawlerResults");
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.ProductId);
            });
        }
    }
}
