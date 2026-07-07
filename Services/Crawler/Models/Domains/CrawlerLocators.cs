using OpenQA.Selenium;

namespace Crawler.Models.Domains
{
    public class CrawlerLocators
    {
        public required By ByMain { get; set; }

        public required By ByUnavailable { get; set; }

        public required By ByError404 { get; set; }
    }
}
