using System;

namespace Domains.Enums
{
    /// <summary>
    /// Single mapping point between Marketplace and Shop enums.
    /// Use this whenever code needs to convert persisted marketplace values
    /// into the Shop enum used in product/supplier logic.
    /// </summary>
    public static class MarketplaceShopMapper
    {
        /// <summary>
        /// Try to map Marketplace -> Shop. Returns false if no mapping defined.
        /// </summary>
        public static bool TryMap(Marketplace marketplace, out Shop shop)
        {
            switch (marketplace)
            {
                case Marketplace.SnappShop:
                    shop = Shop.SnappShop;
                    return true;
                case Marketplace.TapsiShop:
                    shop = Shop.TapsiShop;
                    return true;
                default:
                    shop = default;
                    return false;
            }
        }

        /// <summary>
        /// Map or throw a clear exception. Use in places where missing mapping is a programming/configuration error.
        /// </summary>
        public static Shop MapOrThrow(Marketplace marketplace)
        {
            if (TryMap(marketplace, out var shop))
            {
                return shop;
            }

            throw new InvalidOperationException($"No mapping defined from Marketplace.{marketplace} to Shop. Add mapping in MarketplaceShopMapper.");
        }
    }
}