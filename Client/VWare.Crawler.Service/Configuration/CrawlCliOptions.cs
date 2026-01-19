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
            }

            return options;
        }

        public bool SourceEquals(string value)
        {
            return string.Equals(Source, value, StringComparison.OrdinalIgnoreCase);
        }
    }
}
