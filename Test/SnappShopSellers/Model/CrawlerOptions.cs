using System.ComponentModel;

namespace SnappShopSellers.Model
{
    public class CrawlerOptions
    {
        public CrawlerOptions()
        {
            ShowChrome = false;
            RepeatCount = 10;
            Delay = 0.5m;
            BatchSizeForRunTasks = 10;
        }

        [DefaultValue(false)]
        public bool ShowChrome { get; set; }

        [DefaultValue(10)]
        public int RepeatCount { get; set; }

        [DefaultValue(0.5)]
        public decimal Delay { get; set; }

        [DefaultValue(10)]
        public int BatchSizeForRunTasks { get; set; }
    }
}
