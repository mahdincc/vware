using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using OpenQA.Selenium.Chrome;

namespace Crawler.Interfaces
{
    public interface IShopFactory
    {
        public string Name { get; }

        public ConsoleColor Color { get; }

        public string BaseUrl { get; }

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public string? Username { get; }

        public string? Password { get; }

        public Task<List<ProductShopViewModel>> GetDataAsync(string url);

        //public Task<ProductShopViewModel?> GetCustomizedDataAsync(ChromeDriver driver, string url, decimal delay, string sellerName, string color, string warranty);

    }
}
