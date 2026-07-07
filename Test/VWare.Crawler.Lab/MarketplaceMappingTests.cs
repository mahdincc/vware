using System;
using Domains.Enums;

namespace VWare.Crawler.Lab.Tests
{
    // This class avoids test framework attributes so the project builds without xUnit package references.
    // Convert to proper xUnit/MSTest/NUnit tests later and add test framework packages as desired.
    public static class MarketplaceMappingTests
    {
        public static void EnsureMappingsCompileOnly()
        {
            // Tapsi mapping
            if (!MarketplaceShopMapper.TryMap(Marketplace.TapsiShop, out var tapsiShop) || tapsiShop != Shop.TapsiShop)
            {
                throw new Exception("Marketplace.TapsiShop should map to Shop.TapsiShop");
            }

            // Snapp mapping
            if (!MarketplaceShopMapper.TryMap(Marketplace.SnappShop, out var snappShop) || snappShop != Shop.SnappShop)
            {
                throw new Exception("Marketplace.SnappShop should map to Shop.SnappShop");
            }

            // Undefined mapping should not silently succeed
            var unknown = (Marketplace)999;
            var mapped = MarketplaceShopMapper.TryMap(unknown, out _);
            if (mapped)
            {
                throw new Exception("Unknown marketplace unexpectedly mapped.");
            }

            // Sanity: Shop enum contains TapsiShop
            if (!Enum.IsDefined(typeof(Shop), "TapsiShop"))
            {
                throw new Exception("Shop enum must contain TapsiShop.");
            }
        }
    }
}