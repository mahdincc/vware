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
    }
}
