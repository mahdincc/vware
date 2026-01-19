using System;
using System.Globalization;

namespace VWare.Crawler.Service.Configuration
{
    public sealed class CrawlCliOptions
    {
        public bool ShowHelp { get; set; }

        public string? Shop { get; set; }

        public string? Source { get; set; }

        public int? Max { get; set; }

        public string? Variants { get; set; }

        public string? Output { get; set; }

        public string? FixturesPath { get; set; }

        public bool? UseDb { get; set; }

        public string? ConnectionString { get; set; }

        public string? Seeds { get; set; }

        public string? CorrelationId { get; set; }

        public bool Smoke { get; set; }

        public bool ResetCircuit { get; set; }

        /// <summary>
        /// Run in link filler mode to automatically find and fill supplier links.
        /// </summary>
        public bool LinkFiller { get; set; }

        /// <summary>
        /// Minimum confidence score for link filler (0-10). Default is 7.0.
        /// </summary>
        public double MinConfidence { get; set; } = 7.0;

        /// <summary>
        /// Run in crawler generator mode to record HAR and generate crawler code.
        /// </summary>
        public bool GenerateCrawler { get; set; }

        /// <summary>
        /// URL to record for crawler generation.
        /// </summary>
        public string? RecordUrl { get; set; }

        /// <summary>
        /// Path to an existing HAR file to analyze.
        /// </summary>
        public string? HarFile { get; set; }

        /// <summary>
        /// Output directory for generated crawler code.
        /// </summary>
        public string? OutputDir { get; set; }

        /// <summary>
        /// Run in headless mode (no browser window).
        /// </summary>
        public bool Headless { get; set; } = true;

        /// <summary>
        /// Generate crawler code after analysis.
        /// </summary>
        public bool GenerateCode { get; set; }

        /// <summary>
        /// Path to an existing fixture file (HTML/TXT) to analyze.
        /// </summary>
        public string? FixtureFile { get; set; }

        /// <summary>
        /// Optimize an existing crawler by analyzing fixtures.
        /// </summary>
        public bool Optimize { get; set; }

        public static CrawlCliOptions Parse(string[] args)
        {
            var options = new CrawlCliOptions();
            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                if (string.Equals(arg, "--help", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "-h", StringComparison.OrdinalIgnoreCase))
                {
                    options.ShowHelp = true;
                    continue;
                }

                if (string.Equals(arg, "--shop", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.Shop = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--source", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.Source = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--fixturesPath", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.FixturesPath = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--max", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var max))
                    {
                        options.Max = max;
                    }
                    continue;
                }

                if (string.Equals(arg, "--output", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.Output = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--variants", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.Variants = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--useDb", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (bool.TryParse(args[++i], out var useDb))
                    {
                        options.UseDb = useDb;
                    }
                    continue;
                }

                if (string.Equals(arg, "--connectionString", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.ConnectionString = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--seeds", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.Seeds = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--correlationId", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.CorrelationId = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--smoke", StringComparison.OrdinalIgnoreCase))
                {
                    options.Smoke = true;
                    continue;
                }

                if (string.Equals(arg, "--resetCircuit", StringComparison.OrdinalIgnoreCase))
                {
                    options.ResetCircuit = true;
                    continue;
                }

                if (string.Equals(arg, "--linkfiller", StringComparison.OrdinalIgnoreCase))
                {
                    options.LinkFiller = true;
                    continue;
                }

                if (string.Equals(arg, "--minconfidence", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out var confidence))
                    {
                        options.MinConfidence = confidence;
                    }
                    continue;
                }

                if (string.Equals(arg, "--generate-crawler", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--generatecrawler", StringComparison.OrdinalIgnoreCase))
                {
                    options.GenerateCrawler = true;
                    continue;
                }

                if (string.Equals(arg, "--record-url", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.RecordUrl = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--har-file", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.HarFile = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--output-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.OutputDir = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--headless", StringComparison.OrdinalIgnoreCase))
                {
                    options.Headless = true;
                    continue;
                }

                if (string.Equals(arg, "--no-headless", StringComparison.OrdinalIgnoreCase))
                {
                    options.Headless = false;
                    continue;
                }

                if (string.Equals(arg, "--generate-code", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--generatecode", StringComparison.OrdinalIgnoreCase))
                {
                    options.GenerateCode = true;
                    continue;
                }

                if (string.Equals(arg, "--fixture-file", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.FixtureFile = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--optimize", StringComparison.OrdinalIgnoreCase))
                {
                    options.Optimize = true;
                    continue;
                }
            }

            return options;
        }

        public bool SourceEquals(string value)
        {
            return string.Equals(Source, value, StringComparison.OrdinalIgnoreCase);
        }
    }
}
