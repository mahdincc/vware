namespace VWare.Crawler.Service.Configuration
{
    public sealed class CrawlersQaOptions
    {
        public bool Enabled { get; set; }

        public string SpreadsheetId { get; set; } = string.Empty;

        public string SpreadId
        {
            get => SpreadsheetId;
            set => SpreadsheetId = value;
        }

        public string SheetName { get; set; } = "CrawlersQA";

        public string CredentialJsonPath { get; set; } = string.Empty;

        public bool ClearBeforeWrite { get; set; } = true;

        public string WriteMode { get; set; } = "overwrite";

        public bool BatchingEnabled { get; set; } = true;

        public int BatchSize { get; set; } = 50;

        public int MaxQueueSize { get; set; } = 5000;

        public int MinDelayBetweenWritesMs { get; set; } = 1200;

        public int ProducerWaitTimeoutMs { get; set; } = 5000;

        public string SpillPath { get; set; } = "logs/qa-spill";

        public int FlushIntervalMs { get; set; }

        public int HeartbeatIntervalSeconds { get; set; } = 30;
    }
}
