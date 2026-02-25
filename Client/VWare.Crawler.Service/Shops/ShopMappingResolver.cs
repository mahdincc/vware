using Domains.Enums;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Shops
{
    public sealed class ShopMapping
    {
        public Shop Shop { get; init; }
        public int LinkColumn { get; init; }
        public int ColorColumn { get; init; }
        public int? StatusColumn { get; init; }
        public int? PartNumberColumn { get; init; }
        public int? GuaranteeColumn { get; init; }
        public ShopRuntimeProfile? Profile { get; init; }
    }

    public sealed class ShopMappingResolver
    {
        public Dictionary<Shop, ShopMapping> Build(
            IReadOnlyDictionary<Shop, ShopRuntimeProfile> profiles,
            RobotDataModelSchema schema)
        {
            var mappings = new Dictionary<Shop, ShopMapping>();

            if (schema.SnappShopLinkColumn != null)
            {
                profiles.TryGetValue(Shop.SnappShop, out var snappProfile);
                mappings[Shop.SnappShop] = new ShopMapping
                {
                    Shop = Shop.SnappShop,
                    LinkColumn = schema.SnappShopLinkColumn.Index,
                    ColorColumn = schema.SnappShopColorColumn?.Index ?? schema.SnappShopLinkColumn.Index,
                    Profile = snappProfile
                };
            }

            TryAddSupplierMapping(mappings, Shop.Mobile140, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.GooshiShop, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.Lipak, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.TechnoLife, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.HamrahTel, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.Farnaa, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.Avaneed, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.Barsam, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.Ctelecom, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.GooshiOnline, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.Digikala, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.GooshiPlaza, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.TellStar, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.HamrahSeeb, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.PershiaMobile, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.SanaHamrah, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.Kalamik, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.Zitro, schema, profiles);
            TryAddSupplierMapping(mappings, Shop.Moboniaz, schema, profiles);

            AddOfflineMapping(mappings, Shop.OfflinePurchased, schema);
            AddOfflineMapping(mappings, Shop.OfflineInput1, schema);
            AddOfflineMapping(mappings, Shop.OfflineInput2, schema);

            return mappings;
        }

        private static void TryAddSupplierMapping(
            IDictionary<Shop, ShopMapping> mappings,
            Shop shop,
            RobotDataModelSchema schema,
            IReadOnlyDictionary<Shop, ShopRuntimeProfile> profiles)
        {
            if (!schema.TryGetSupplier(shop, out var supplier) || supplier == null)
            {
                return;
            }

            profiles.TryGetValue(shop, out var profile);
            var colorIndex = supplier.ColorColumn?.Index
                ?? schema.SnappShopColorColumn?.Index
                ?? supplier.LinkColumn.Index;
            var partNumberIndex = supplier.PartNumberColumn?.Index;
            var statusIndex = supplier.StatusColumn?.Index;

            mappings[shop] = new ShopMapping
            {
                Shop = shop,
                LinkColumn = supplier.LinkColumn.Index,
                ColorColumn = colorIndex,
                StatusColumn = statusIndex,
                PartNumberColumn = partNumberIndex,
                Profile = profile
            };
        }

        private static void AddOfflineMapping(
            IDictionary<Shop, ShopMapping> mappings,
            Shop shop,
            RobotDataModelSchema schema)
        {
            if (schema.SnappShopLinkColumn == null)
            {
                return;
            }

            var colorIndex = schema.SnappShopColorColumn?.Index ?? schema.SnappShopLinkColumn.Index;
            mappings[shop] = new ShopMapping
            {
                Shop = shop,
                LinkColumn = schema.SnappShopLinkColumn.Index,
                ColorColumn = colorIndex,
                Profile = null
            };
        }
    }
}
