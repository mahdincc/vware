using Crawler.Core;
using Crawler.Creators;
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
            AddProfile(profiles, Shop.Mobile140, calculator.Mobile140, () => new Mobile140Creator());
            AddProfile(profiles, Shop.GooshiShop, calculator.GooshiShop, () => new GooshiShopCreator());
            AddProfile(profiles, Shop.Lipak, calculator.Lipak, () => new LipakCreator());
            AddProfile(profiles, Shop.TechnoLife, calculator.TechnoLife, () => new TechnoLifeCreator());
            AddProfile(profiles, Shop.HamrahTel, calculator.HamrahTel, () => new HamrahTelCreator());
            AddProfile(profiles, Shop.Farnaa, calculator.Farnaa, () => new FarnaaCreator());
            AddProfile(profiles, Shop.Avaneed, calculator.Avaneed, () => new AvaneedCreator());
            AddProfile(profiles, Shop.Barsam, calculator.Barsam, () => new BarsamCreator());
            AddProfile(profiles, Shop.Ctelecom, calculator.Ctelecom, () => new CtelecomCreator());
            AddProfile(profiles, Shop.GooshiOnline, calculator.GooshiOnline, () => new GooshiOnlineCreator());
            AddProfile(profiles, Shop.Digikala, calculator.Digikala, () => new DigikalaCreator());
            AddProfile(profiles, Shop.GooshiPlaza, calculator.GooshiPlaza, () => new GooshiPlazaCreator());
            AddProfile(profiles, Shop.TellStar, calculator.TellStar, () => new TellStarCreator());
            AddProfile(profiles, Shop.HamrahSeeb, calculator.HamrahSeeb, () => new HamrahSeebCreator());
            AddProfile(profiles, Shop.PershiaMobile, calculator.PershiaMobile, () => new PershiaMobileCreator());
            AddProfile(profiles, Shop.SanaHamrah, calculator.SanaHamrah, () => new SanaHamrahCreator());
            AddProfile(profiles, Shop.Kalamik, calculator.Kalamik, () => new KalamikCreator());
            AddProfile(profiles, Shop.Zitro, calculator.Zitro, () => new ZitroCreator());

            return profiles;
        }

        private ShopCreator CreateSnappShopCreator(SnappShop_Model config)
        {
            var method = config.Method == CrawlerMethod.Selenium ? CrawlerMethod.Api : config.Method;
            if (config.Method == CrawlerMethod.Selenium)
            {
                _logger.LogWarning("SnappShop crawler method Selenium is not allowed; forcing Api mode.");
            }

            return new SnappShopCreator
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
