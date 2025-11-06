using Domains.Enums;
using System.ComponentModel;

namespace Domains.Models.Crawler
{
    public class CrawlerOptions
    {
        public CrawlerOptions()
        {
            ShowChrome = false;
            RepeatCount = 10;
            Delay = 0.5m;
            Method = CrawlerMethod.Selenium;
            BatchSizeForRunTasks = 10;
        }

        [DefaultValue(false)]
        public bool ShowChrome {  get; set; }

        [DefaultValue(10)]
        public int RepeatCount { get; set; }

        [DefaultValue(0.5)]
        public decimal Delay { get; set; }

        [DefaultValue(CrawlerMethod.Selenium)]
        public CrawlerMethod Method { get; set; }

        [DefaultValue(10)]
        public int BatchSizeForRunTasks { get; set; }
    }
}
