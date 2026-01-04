namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiApiOptions
    {
        public bool Enabled { get; set; } = true;

        public bool DryRun { get; set; } = false;

        public int BatchSize { get; set; } = 30;

        public int DelayBetweenBatchesMs { get; set; } = 0;

        public bool PushOnlyDiffs { get; set; } = true;

        public decimal DiffToleranceRial { get; set; } = 0m;

        public int MaxRetries { get; set; } = 3;

        public int RetryBaseDelayMs { get; set; } = 1000;

        public int RetryMaxDelayMs { get; set; } = 10_000;

        public int RetryJitterMs { get; set; } = 250;

        public bool ReportEnabled { get; set; } = true;

        public string ReportDirectory { get; set; } = "Cache\\Reports";

        public string ReportPrefix { get; set; } = "tapsi-update";

        public int ReconcileTopDiffs { get; set; } = 25;
    }
}
