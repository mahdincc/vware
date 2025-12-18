using Crawler.Core;
using Crawler.Creators;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.Models.Crawler;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Orchestration
{
    public sealed class ShopMapping
    {
        public Shop Shop { get; init; }
        public int LinkColumn { get; init; }
        public int ColorColumn { get; init; }
        public int? StatusColumn { get; init; }
        public int? PartNumberColumn { get; init; }
        public int? GuaranteeColumn { get; init; }
        public ShopCreator? Creator { get; init; }
    }

    public sealed class ShopMappingResolver
    {
        private readonly ILogger<ShopMappingResolver> _logger;

        public ShopMappingResolver(ILogger<ShopMappingResolver> logger)
        {
            _logger = logger;
        }

        public Dictionary<Shop, ShopMapping> Build(SettingsModel settings, RobotDataModelSchema schema)
        {
            var mappings = new Dictionary<Shop, ShopMapping>();
            var calculator = settings.Calculator;

            if (schema.SnappShopLinkColumn != null)
            {
                mappings[Shop.SnappShop] = new ShopMapping
                {
                    Shop = Shop.SnappShop,
                    LinkColumn = schema.SnappShopLinkColumn.Index,
                    ColorColumn = schema.SnappShopColorColumn?.Index ?? schema.SnappShopLinkColumn.Index,
                    Creator = CreateSnappShopCreator(calculator.SnappShop)
                };
            }

            TryAddSupplierMapping(mappings, Shop.Mobile140, schema, calculator.Mobile140, () => new Mobile140Creator());
            TryAddSupplierMapping(mappings, Shop.GooshiShop, schema, calculator.GooshiShop, () => new GooshiShopCreator());
            TryAddSupplierMapping(mappings, Shop.Lipak, schema, calculator.Lipak, () => new LipakCreator());
            TryAddSupplierMapping(mappings, Shop.TechnoLife, schema, calculator.TechnoLife, () => new TechnoLifeCreator());
            TryAddSupplierMapping(mappings, Shop.HamrahTel, schema, calculator.HamrahTel, () => new HamrahTelCreator());
            TryAddSupplierMapping(mappings, Shop.Farnaa, schema, calculator.Farnaa, () => new FarnaaCreator());
            TryAddSupplierMapping(mappings, Shop.Avaneed, schema, calculator.Avaneed, () => new AvaneedCreator());
            TryAddSupplierMapping(mappings, Shop.Barsam, schema, calculator.Barsam, () => new BarsamCreator());
            TryAddSupplierMapping(mappings, Shop.Ctelecom, schema, calculator.Ctelecom, () => new CtelecomCreator());
            TryAddSupplierMapping(mappings, Shop.GooshiOnline, schema, calculator.GooshiOnline, () => new GooshiOnlineCreator());
            TryAddSupplierMapping(mappings, Shop.Digikala, schema, calculator.Digikala, () => new DigikalaCreator());
            TryAddSupplierMapping(mappings, Shop.GooshiPlaza, schema, calculator.GooshiPlaza, () => new GooshiPlazaCreator());
            TryAddSupplierMapping(mappings, Shop.TellStar, schema, calculator.TellStar, () => new TellStarCreator());
            TryAddSupplierMapping(mappings, Shop.HamrahSeeb, schema, calculator.HamrahSeeb, () => new HamrahSeebCreator());
            TryAddSupplierMapping(mappings, Shop.PershiaMobile, schema, calculator.PershiaMobile, () => new PershiaMobileCreator());
            TryAddSupplierMapping(mappings, Shop.SanaHamrah, schema, calculator.SanaHamrah, () => new SanaHamrahCreator());
            TryAddSupplierMapping(mappings, Shop.Kalamik, schema, calculator.Kalamik, () => new KalamikCreator());
            TryAddSupplierMapping(mappings, Shop.Zitro, schema, calculator.Zitro, () => new ZitroCreator());

            AddOfflineMapping(mappings, Shop.OfflinePurchased, schema);
            AddOfflineMapping(mappings, Shop.OfflineInput1, schema);
            AddOfflineMapping(mappings, Shop.OfflineInput2, schema);

            return mappings;
        }

        private ShopCreator? CreateSnappShopCreator(SnappShop_Model config)
        {
            var method = config.Method == CrawlerMethod.Selenium ? CrawlerMethod.Api : config.Method;
            if (config.Method == CrawlerMethod.Selenium)
            {
                _logger.LogWarning("SnappShop crawler method Selenium is not allowed; forcing Api mode.");
            }

            var creator = new SnappShopCreator
            {
                IsActive = config.IsActive,
                Options = new CrawlerOptions
                {
                    Delay = config.TaskDelay,
                    Method = method,
                    RepeatCount = config.NumberCrawlAttempts,
                    ShowChrome = config.ShowChrome,
                    BatchSizeForRunTasks = config.BatchSizeForRunTasks
                }
            };

            return creator;
        }

        private static void TryAddSupplierMapping<TConfig>(
            IDictionary<Shop, ShopMapping> mappings,
            Shop shop,
            RobotDataModelSchema schema,
            TConfig config,
            Func<ShopCreator> creatorFactory)
            where TConfig : class
        {
            if (!schema.TryGetSupplier(shop, out var supplier) || supplier == null)
            {
                return;
            }

            var creator = CreateCreator(config, creatorFactory);
            var colorIndex = supplier.ColorColumn?.Index
                ?? schema.SnappShopColorColumn?.Index
                ?? supplier.LinkColumn.Index;

            mappings[shop] = new ShopMapping
            {
                Shop = shop,
                LinkColumn = supplier.LinkColumn.Index,
                ColorColumn = colorIndex,
                Creator = creator
            };
        }

        private static ShopCreator? CreateCreator<TConfig>(TConfig config, Func<ShopCreator> creatorFactory)
            where TConfig : class
        {
            if (config == null)
            {
                return null;
            }

            dynamic cfg = config;
            var creator = creatorFactory();
            creator.IsActive = cfg.IsActive;
            creator.Options = new CrawlerOptions
            {
                Delay = cfg.TaskDelay,
                Method = cfg.Method,
                RepeatCount = cfg.NumberCrawlAttempts,
                ShowChrome = cfg.ShowChrome,
                BatchSizeForRunTasks = cfg.BatchSizeForRunTasks
            };
            return creator;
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
                Creator = null
            };
        }
    }
}
