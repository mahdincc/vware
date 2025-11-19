using System;
using Domains.Models.Calculator;
using Microsoft.EntityFrameworkCore;

namespace Viravin.TapsiShop.Service.Data
{
    public class VWareDbContext : DbContext
    {
        private readonly string _connectionString;

        public VWareDbContext(string connectionString)
        {
            _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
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
            modelBuilder.Entity<CrawlerProduct>(entity =>
            {
                entity.ToTable("CrawlerProducts");
                entity.HasIndex(e => new { e.SnappShopId, e.SnappShopColor }).IsUnique();
            });

            modelBuilder.Entity<CrawlerResultEntity>(entity =>
            {
                entity.ToTable("CrawlerResults");
                entity.HasOne(r => r.Product)
                    .WithMany()
                    .HasForeignKey(r => r.ProductId);
            });
        }
    }
}
