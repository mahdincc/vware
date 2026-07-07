using System.Threading;
using Crawler.Interfaces;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using OpenQA.Selenium.Chrome;

namespace Crawler.Core
{
    public abstract class ShopCreator : IShopFactory
    {
        public abstract IShopFactory FactoryMethod();

        public string Name => FactoryMethod().Name;

        public ConsoleColor Color => FactoryMethod().Color;

        public string BaseUrl => FactoryMethod().BaseUrl;

        public string? Username => FactoryMethod().Username;

        public string? Password => FactoryMethod().Password;

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public virtual async Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            return await FactoryMethod().GetDataAsync(url);
        }
        public virtual Task<List<ProductShopViewModel>> GetDataAsync(string url, CancellationToken cancellationToken)
        {
            var factory = FactoryMethod();
            if (factory is ICancellableShopFactory cancellable)
            {
                return cancellable.GetDataAsync(url, cancellationToken);
            }

            return factory.GetDataAsync(url);
        }

    }
}
