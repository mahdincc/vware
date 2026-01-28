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

        /// <summary>
        /// Run link matcher training mode.
        /// </summary>
        public bool TrainLinkMatcher { get; set; }

        /// <summary>
        /// Path to CSV training data file.
        /// </summary>
        public string? TrainingDataPath { get; set; }

        /// <summary>
        /// Number of validation samples to use (default: all).
        /// </summary>
        public int? ValidationSamples { get; set; }

        /// <summary>
        /// Compare trained matcher with AI matcher in validation.
        /// </summary>
        public bool CompareWithAi { get; set; }

        /// <summary>
        /// Explanation level for compliance validation: none, mismatch, all.
        /// </summary>
        public string ExplainLevel { get; set; } = "none";

        /// <summary>
        /// Output directory for explanation reports.
        /// </summary>
        public string? ReportDir { get; set; }

        /// <summary>
        /// Custom run ID for reports (default: auto-generated from timestamp + hash).
        /// </summary>
        public string? RunId { get; set; }

        /// <summary>
        /// Run CSV link filler mode to fill missing supplier links from a trained model.
        /// </summary>
        public bool FillLinks { get; set; }

        /// <summary>
        /// Path to the result CSV file to fill links into.
        /// </summary>
        public string? ResultCsvPath { get; set; }

        /// <summary>
        /// Build supplier product index from sitemap.
        /// </summary>
        public bool BuildIndex { get; set; }

        /// <summary>
        /// Path to index file (for saving or loading).
        /// </summary>
        public string? IndexFile { get; set; }

        /// <summary>
        /// Path to file containing product URLs (one per line), alternative to sitemap crawling.
        /// </summary>
        public string? UrlsFile { get; set; }

        /// <summary>
        /// Use pre-built index for link filling (requires --index-file).
        /// </summary>
        public bool UseIndex { get; set; }

        /// <summary>
        /// Target supplier column for indexed link filling.
        /// </summary>
        public string? SupplierColumn { get; set; }

        /// <summary>
        /// Build Digikala reference index for a category.
        /// </summary>
        public bool BuildDigikalaReference { get; set; }

        /// <summary>
        /// Category for Digikala reference index (e.g., Mobile, Laptop, Smartwatch).
        /// </summary>
        public string? Category { get; set; }

        /// <summary>
        /// Maximum number of pages to crawl (for testing).
        /// </summary>
        public int? MaxPages { get; set; }

        /// <summary>
        /// Build reference index for all supported categories.
        /// </summary>
        public bool AllCategories { get; set; }

        /// <summary>
        /// Run SnappShop to Digikala matching test.
        /// </summary>
        public bool TestMatching { get; set; }

        /// <summary>
        /// Path to SnappShop reference index directory.
        /// </summary>
        public string? SnappShopIndexPath { get; set; }

        /// <summary>
        /// Path to Digikala reference index directory.
        /// </summary>
        public string? DigikalaIndexPath { get; set; }

        /// <summary>
        /// Build supplier product index.
        /// </summary>
        public bool BuildSupplierIndex { get; set; }

        /// <summary>
        /// Target supplier name (e.g., Mobile140, Farnaa) or "all" for all suppliers.
        /// </summary>
        public string? Supplier { get; set; }

        /// <summary>
        /// Match SnappShop products against supplier indexes.
        /// </summary>
        public bool MatchSnappShopSupplier { get; set; }

        /// <summary>
        /// Match Digikala products against supplier indexes.
        /// </summary>
        public bool MatchDigikalaSupplier { get; set; }

        /// <summary>
        /// Path to supplier index directory.
        /// </summary>
        public string? SupplierIndexPath { get; set; }

        /// <summary>
        /// Fill Digikala links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillDigikalaLinks { get; set; }

        /// <summary>
        /// Path to the input CSV file for Digikala link filling.
        /// </summary>
        public string? InputCsvPath { get; set; }

        /// <summary>
        /// Build Mobile140 reference index from API fixtures.
        /// </summary>
        public bool BuildMobile140Reference { get; set; }

        /// <summary>
        /// Fill Mobile140 links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillMobile140Links { get; set; }

        /// <summary>
        /// Index Mobile140 products from live API by category.
        /// </summary>
        public bool IndexMobile140Live { get; set; }

        /// <summary>
        /// Mobile140 category slug to index (e.g., mobile, headphone-handsfree, laptop-tablet).
        /// Use "all" to index all categories from sitemap.
        /// </summary>
        public string? Mobile140Category { get; set; }

        /// <summary>
        /// Build 19kala reference index from sitemap file.
        /// </summary>
        public bool Build19KalaReference { get; set; }

        /// <summary>
        /// Fill 19kala links in CSV by matching SnappShop products.
        /// </summary>
        public bool Fill19KalaLinks { get; set; }

        /// <summary>
        /// Path to the sitemap file for 19kala products.
        /// </summary>
        public string? SitemapFile { get; set; }

        /// <summary>
        /// Comma-separated list of sitemap files for building reference index.
        /// Alternative to --sitemap-file for multi-file scenarios.
        /// </summary>
        public string? SitemapFiles { get; set; }

        /// <summary>
        /// Build Zitro reference index from sitemap file.
        /// </summary>
        public bool BuildZitroReference { get; set; }

        /// <summary>
        /// Fill Zitro links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillZitroLinks { get; set; }

        /// <summary>
        /// Build Mobile140 sitemap-based reference index.
        /// </summary>
        public bool BuildMobile140SitemapReference { get; set; }

        /// <summary>
        /// Fill Mobile140 links in CSV using sitemap-based reference index.
        /// </summary>
        public bool FillMobile140SitemapLinks { get; set; }

        /// <summary>
        /// Build Kalatik reference index from sitemap file.
        /// </summary>
        public bool BuildKalatikReference { get; set; }

        /// <summary>
        /// Fill Kalatik links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillKalatikLinks { get; set; }

        /// <summary>
        /// Build Kalamik reference index from sitemap file.
        /// </summary>
        public bool BuildKalamikReference { get; set; }

        /// <summary>
        /// Fill Kalamik links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillKalamikLinks { get; set; }

        /// <summary>
        /// Build Lipak reference index from sitemap file.
        /// </summary>
        public bool BuildLipakReference { get; set; }

        /// <summary>
        /// Fill Lipak links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillLipakLinks { get; set; }

        /// <summary>
        /// Build GooshiOnline reference index from sitemap file.
        /// </summary>
        public bool BuildGooshiOnlineReference { get; set; }

        /// <summary>
        /// Fill GooshiOnline links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillGooshiOnlineLinks { get; set; }

        /// <summary>
        /// Build Farnaa reference index from sitemap file.
        /// </summary>
        public bool BuildFarnaaReference { get; set; }

        /// <summary>
        /// Fill Farnaa links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillFarnaaLinks { get; set; }

        /// <summary>
        /// Build TapsiShop reference index from sitemap files.
        /// </summary>
        public bool BuildTapsiShopReference { get; set; }

        /// <summary>
        /// Fill TapsiShop links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillTapsiShopLinks { get; set; }

        /// <summary>
        /// Build Avaneed reference index from sitemap files.
        /// </summary>
        public bool BuildAvaneedReference { get; set; }

        /// <summary>
        /// Fill Avaneed links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillAvaneedLinks { get; set; }

        /// <summary>
        /// Build Barsam reference index from sitemap file.
        /// </summary>
        public bool BuildBarsamReference { get; set; }

        /// <summary>
        /// Fill Barsam links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillBarsamLinks { get; set; }

        /// <summary>
        /// Build GooshiPlaza reference index from sitemap files.
        /// </summary>
        public bool BuildGooshiPlazaReference { get; set; }

        /// <summary>
        /// Fill GooshiPlaza links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillGooshiPlazaLinks { get; set; }

        /// <summary>
        /// Build GooshiShop reference index from sitemap files.
        /// </summary>
        public bool BuildGooshiShopReference { get; set; }

        /// <summary>
        /// Fill GooshiShop links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillGooshiShopLinks { get; set; }

        /// <summary>
        /// Build HamrahSeeb reference index from sitemap file.
        /// </summary>
        public bool BuildHamrahSeebReference { get; set; }

        /// <summary>
        /// Fill HamrahSeeb links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillHamrahSeebLinks { get; set; }

        /// <summary>
        /// Build TechnoLife reference index from sitemap files.
        /// </summary>
        public bool BuildTechnoLifeReference { get; set; }

        /// <summary>
        /// Fill TechnoLife links in CSV by matching SnappShop products.
        /// </summary>
        public bool FillTechnoLifeLinks { get; set; }

        /// <summary>
        /// Validate link matcher against manually filled links in CSV.
        /// </summary>
        public bool ValidateLinkMatcher { get; set; }

        /// <summary>
        /// Supplier to validate (Kalatik, Kalamik, Lipak, GooshiOnline, Farnaa, TapsiShop, Zitro, or "all").
        /// </summary>
        public string? ValidateSupplier { get; set; }

        /// <summary>
        /// Generate health diagnostics report for troubleshooting.
        /// </summary>
        public bool Health { get; set; }

        /// <summary>
        /// Run the chat API server for the dashboard chatbot.
        /// </summary>
        public bool ChatServer { get; set; }

        /// <summary>
        /// Port for the chat API server (default: 5177).
        /// </summary>
        public int ChatServerPort { get; set; } = 5177;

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

                if (string.Equals(arg, "--train-linkmatcher", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--trainlinkmatcher", StringComparison.OrdinalIgnoreCase))
                {
                    options.TrainLinkMatcher = true;
                    continue;
                }

                if (string.Equals(arg, "--training-data", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.TrainingDataPath = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--validation-samples", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var samples))
                    {
                        options.ValidationSamples = samples;
                    }
                    continue;
                }

                if (string.Equals(arg, "--compare-ai", StringComparison.OrdinalIgnoreCase))
                {
                    options.CompareWithAi = true;
                    continue;
                }

                if (string.Equals(arg, "--explain", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    var level = args[++i].ToLowerInvariant();
                    if (level == "none" || level == "mismatch" || level == "all")
                    {
                        options.ExplainLevel = level;
                    }
                    continue;
                }

                if (string.Equals(arg, "--report-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.ReportDir = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--run-id", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.RunId = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--fill-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--filllinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--result-csv", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.ResultCsvPath = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--build-index", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildindex", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildIndex = true;
                    continue;
                }

                if (string.Equals(arg, "--index-file", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.IndexFile = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--urls-file", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.UrlsFile = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--use-index", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--useindex", StringComparison.OrdinalIgnoreCase))
                {
                    options.UseIndex = true;
                    continue;
                }

                if (string.Equals(arg, "--supplier-column", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.SupplierColumn = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--build-digikala-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--digikala-reference", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildDigikalaReference = true;
                    continue;
                }

                if (string.Equals(arg, "--category", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.Category = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--max-pages", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var maxPages))
                    {
                        options.MaxPages = maxPages;
                    }
                    continue;
                }

                if (string.Equals(arg, "--all-categories", StringComparison.OrdinalIgnoreCase))
                {
                    options.AllCategories = true;
                    continue;
                }

                if (string.Equals(arg, "--test-matching", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--testmatching", StringComparison.OrdinalIgnoreCase))
                {
                    options.TestMatching = true;
                    continue;
                }

                if (string.Equals(arg, "--snappshop-index", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.SnappShopIndexPath = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--digikala-index", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.DigikalaIndexPath = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--build-supplier-index", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildsupplierindex", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildSupplierIndex = true;
                    continue;
                }

                if (string.Equals(arg, "--supplier", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.Supplier = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--match-snappshop-supplier", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--matchsnappshopsupplier", StringComparison.OrdinalIgnoreCase))
                {
                    options.MatchSnappShopSupplier = true;
                    continue;
                }

                if (string.Equals(arg, "--match-digikala-supplier", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--matchdigikalasupplier", StringComparison.OrdinalIgnoreCase))
                {
                    options.MatchDigikalaSupplier = true;
                    continue;
                }

                if (string.Equals(arg, "--supplier-index", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.SupplierIndexPath = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--fill-digikala-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--filldigikalalinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillDigikalaLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--input-csv", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.InputCsvPath = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--build-mobile140-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildmobile140ref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildMobile140Reference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-mobile140-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillmobile140links", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillMobile140Links = true;
                    continue;
                }

                if (string.Equals(arg, "--index-mobile140-live", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--indexmobile140live", StringComparison.OrdinalIgnoreCase))
                {
                    options.IndexMobile140Live = true;
                    continue;
                }

                if (string.Equals(arg, "--mobile140-category", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.Mobile140Category = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--max-pages", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (int.TryParse(args[++i], out var maxPages))
                        options.MaxPages = maxPages;
                    continue;
                }

                if (string.Equals(arg, "--build-19kala-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--build19kalaref", StringComparison.OrdinalIgnoreCase))
                {
                    options.Build19KalaReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-19kala-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fill19kalalinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.Fill19KalaLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--sitemap-file", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.SitemapFile = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--sitemap-files", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.SitemapFiles = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--build-zitro-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildzitroref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildZitroReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-zitro-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillzitrolinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillZitroLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-mobile140-sitemap-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildmobile140sitemapref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildMobile140SitemapReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-mobile140-sitemap-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillmobile140sitemaplinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillMobile140SitemapLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-kalatik-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildkalatikref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildKalatikReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-kalatik-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillkalatiklinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillKalatikLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-kalamik-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildkalamikref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildKalamikReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-kalamik-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillkalamiklinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillKalamikLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-lipak-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildlipakref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildLipakReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-lipak-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--filllipaklinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillLipakLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-gooshionline-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildgooshionlineref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildGooshiOnlineReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-gooshionline-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillgooshionlinelinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillGooshiOnlineLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-farnaa-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildfarnaaref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildFarnaaReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-farnaa-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillfarnaalinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillFarnaaLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-tapsishop-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildtapsishopref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildTapsiShopReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-tapsishop-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--filltapsishoplinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillTapsiShopLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-avaneed-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildavaneedref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildAvaneedReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-avaneed-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillavaneedlinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillAvaneedLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-barsam-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildbarsamref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildBarsamReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-barsam-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillbarsamlinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillBarsamLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-gooshiplaza-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildgooshiplazaref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildGooshiPlazaReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-gooshiplaza-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillgooshiplazalinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillGooshiPlazaLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-gooshishop-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildgooshishopref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildGooshiShopReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-gooshishop-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillgooshishoplinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillGooshiShopLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-hamrahseeb-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildhamrahseebref", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildHamrahSeebReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-hamrahseeb-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--fillhamrahseeblinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillHamrahSeebLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--build-technolife-ref", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--buildtechnoliferef", StringComparison.OrdinalIgnoreCase))
                {
                    options.BuildTechnoLifeReference = true;
                    continue;
                }

                if (string.Equals(arg, "--fill-technolife-links", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--filltechnolifelinks", StringComparison.OrdinalIgnoreCase))
                {
                    options.FillTechnoLifeLinks = true;
                    continue;
                }

                if (string.Equals(arg, "--validate-linkmatcher", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--validatelinkmatcher", StringComparison.OrdinalIgnoreCase))
                {
                    options.ValidateLinkMatcher = true;
                    continue;
                }

                if (string.Equals(arg, "--validate-supplier", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.ValidateSupplier = args[++i];
                    continue;
                }

                if (string.Equals(arg, "--health", StringComparison.OrdinalIgnoreCase))
                {
                    options.Health = true;
                    continue;
                }

                if (string.Equals(arg, "--chat-server", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--chatserver", StringComparison.OrdinalIgnoreCase))
                {
                    options.ChatServer = true;
                    continue;
                }

                if (string.Equals(arg, "--chat-port", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var port))
                    {
                        options.ChatServerPort = port;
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
