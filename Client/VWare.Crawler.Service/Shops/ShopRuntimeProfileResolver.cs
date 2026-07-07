using Crawler.Core;
using Crawler.Provider;
using Crawler.Providers;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.Models.Crawler;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Shops
{
    public sealed class ShopRuntimeProfileResolver
    {
        private readonly ILogger<ShopRuntimeProfileResolver> _logger;

        public ShopRuntimeProfileResolver(ILogger<ShopRuntimeProfileResolver> logger)
        {
            _logger = logger;
        }

        public IReadOnlyDictionary<Shop, ShopRuntimeProfile> Build(SettingsModel settings)
        {
            var profiles = new Dictionary<Shop, ShopRuntimeProfile>();
            var calculator = settings.Calculator;

            AddProfile(profiles, Shop.SnappShop, calculator.SnappShop, () => CreateSnappShopCreator(calculator.SnappShop));
            AddProfile(profiles, Shop.Mobile140, calculator.Mobile140, () => new ShopCreator<Mobile140Provider>());
            AddProfile(profiles, Shop.GooshiShop, calculator.GooshiShop, () => new ShopCreator<GooshiShopProvider>());
            AddProfile(profiles, Shop.Lipak, calculator.Lipak, () => new ShopCreator<LipakProvider>());
            AddProfile(profiles, Shop.TechnoLife, calculator.TechnoLife, () => new ShopCreator<TechnoLifeProvider>());
            AddProfile(profiles, Shop.HamrahTel, calculator.HamrahTel, () => new ShopCreator<HamrahTelProvider>());
            AddProfile(profiles, Shop.Farnaa, calculator.Farnaa, () => new ShopCreator<FarnaaProvider>());
            AddProfile(profiles, Shop.Avaneed, calculator.Avaneed, () => new ShopCreator<AvaneedProvider>());
            AddProfile(profiles, Shop.Barsam, calculator.Barsam, () => new ShopCreator<BarsamProvider>());
            AddProfile(profiles, Shop.Ctelecom, calculator.Ctelecom, () => new ShopCreator<CtelecomProvider>());
            AddProfile(profiles, Shop.GooshiOnline, calculator.GooshiOnline, () => new ShopCreator<GooshiOnlineProvider>());
            AddProfile(profiles, Shop.Digikala, calculator.Digikala, () => new ShopCreator<DigikalaProvider>());
            AddProfile(profiles, Shop.GooshiPlaza, calculator.GooshiPlaza, () => new ShopCreator<GooshiPlazaProvider>());
            AddProfile(profiles, Shop.TellStar, calculator.TellStar, () => new ShopCreator<TellStarProvider>());
            AddProfile(profiles, Shop.HamrahSeeb, calculator.HamrahSeeb, () => new ShopCreator<HamrahSeebProvider>());
            AddProfile(profiles, Shop.PershiaMobile, calculator.PershiaMobile, () => new ShopCreator<PershiaMobileProvider>());
            AddProfile(profiles, Shop.SanaHamrah, calculator.SanaHamrah, () => new ShopCreator<SanaHamrahProvider>());
            AddProfile(profiles, Shop.Kalamik, calculator.Kalamik, () => new ShopCreator<KalamikProvider>());
            AddProfile(profiles, Shop.Zitro, calculator.Zitro, () => new ShopCreator<ZitroProvider>());
            AddProfile(profiles, Shop.Moboniaz, calculator.Moboniaz, () => new ShopCreator<MoboniazProvider>());

            return profiles;
        }

        private ShopCreator CreateSnappShopCreator(SnappShop_Model config)
        {
            var method = config.Method == CrawlerMethod.Selenium ? CrawlerMethod.Api : config.Method;
            if (config.Method == CrawlerMethod.Selenium)
            {
                _logger.LogWarning("SnappShop crawler method Selenium is not allowed; forcing Api mode.");
            }

            return new ShopCreator<SnappShopProvider>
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
        }

        private static void AddProfile<TConfig>(
            IDictionary<Shop, ShopRuntimeProfile> profiles,
            Shop shop,
            TConfig config,
            Func<ShopCreator> creatorFactory)
            where TConfig : class
        {
            if (config == null)
            {
                return;
            }

            var creator = CreateCreator(config, creatorFactory);
            if (creator == null || creator.Options == null)
            {
                return;
            }

            profiles[shop] = new ShopRuntimeProfile
            {
                Shop = shop,
                Options = creator.Options,
                Method = creator.Options.Method,
                IsActive = creator.IsActive,
                Creator = creator
            };
        }

        private static ShopCreator? CreateCreator<TConfig>(TConfig config, Func<ShopCreator> creatorFactory)
            where TConfig : class
        {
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
    }
}
