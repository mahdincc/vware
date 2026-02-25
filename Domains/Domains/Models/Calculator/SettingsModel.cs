using Domains.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domains.Models.Calculator
{
    #region Settings
    public class SettingsModel
    {
        public required GoogleSheetModel GoogleSheet { get; set; }
        public required CalculatorModel Calculator { get; set; }
        public required string ViravinNameInSnappShop { get; set; }
        public string? VendorKey { get; set; }
        public bool EnableAutomaticDatabaseMigration { get; set; }
        public required int LastMonthDay { get; set; }
        public required bool UseCacheFile { get; set; }
        public required bool UseDB { get; set; }
        public required bool UseGoogleSheetSettings { get; set; }
        public required bool Active { get; set; }

        /// <summary>
        /// Run mode for the Calculator: "Live" (default) or "QA".
        /// QA mode runs full pricing pipeline but writes to Google Sheets instead of SnappShop API.
        /// </summary>
        public string RunMode { get; set; } = "Live";

        /// <summary>
        /// Returns true if running in QA mode.
        /// </summary>
        public bool IsQaMode => string.Equals(RunMode, "QA", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// When true, uses exact color matching (case-insensitive) instead of substring/alias matching.
        /// This trusts the user's explicit color mapping in the Google Sheet.
        /// Default: true (exact matching enabled).
        /// </summary>
        public bool TrustSheetColorMapping { get; set; } = true;
    }
    #endregion

    #region Google Sheet
    public class GoogleSheetModel
    {
        public required string SpreadId { get; set; }
        public required string Name { get; set; }
        public required string QaName { get; set; }
        public required string ColumnRange { get; set; }
        public required int StartIndex { get; set; }
        public bool UseCsv { get; set; } = false;
        public string? CsvPath { get; set; }

        public required GoogleSheetColumnsIndexModel ColumnIndex { get; set; }
    }
    public class GoogleSheetColumnsIndexModel
    {
        public required int ChargerPrice { get; set; }
        public required int PurchasedPrice { get; set; }
        public required int OfflineInput1 { get; set; }
        public required int OfflineInput2 { get; set; }
        public required int Status { get; set; }
        public required int SnappShopId { get; set; }
        public int SnappShopChecksum { get; set; } = -1; // Deprecated - not used
        public required int SnappShopLink { get; set; }
        public required int SnappShopColor { get; set; }
        public required int SnappShopWarranty { get; set; }
        public required int SnappShopProductCode { get; set; }
        public required int SnappShopProductName { get; set; }
        public required int Mobile140Link { get; set; }
        public required int Mobile140Color { get; set; }
        public required int GooshiShopLink { get; set; }
        public required int GooshiShopColor { get; set; }
        public required int LipakLink { get; set; }
        public required int LipakColor { get; set; }
        public required int TechnoLifeLink { get; set; }
        public required int TechnoLifeColor { get; set; }
        public required int HamrahTelLink { get; set; }
        public required int HamrahTelColor { get; set; }
        public required int FarnaaLink { get; set; }
        public required int FarnaaColor { get; set; }
        public required int AvaneedLink { get; set; }
        public required int AvaneedColor { get; set; }
        public required int BarsamLink { get; set; }
        public required int BarsamColor { get; set; }
        public required int CtelecomLink { get; set; }
        public required int CtelecomColor { get; set; }
        public required int GooshiOnlineLink { get; set; }
        public required int GooshiOnlineColor { get; set; }
        public required int DigikalaLink { get; set; }
        public required int DigikalaColor { get; set; }
        public required int GooshiPlazaLink { get; set; }
        public required int GooshiPlazaColor { get; set; }
        public required int TellStarLink { get; set; }
        public required int TellStarColor { get; set; }
        public required int HamrahSeebLink { get; set; }
        public required int HamrahSeebColor { get; set; }
        public required int PershiaMobileLink { get; set; }
        public required int PershiaMobileColor { get; set; }
        public required int SanaHamrahLink { get; set; }
        public required int SanaHamrahColor { get; set; }
        public required int KalamikLink { get; set; }
        public required int KalamikColor { get; set; }
        public int ZitroStatus { get; set; } = -1;
        public required int ZitroLinks { get; set; }
        public required int ZitroColor { get; set; }
        public required int ZitroPartNumber { get; set; }
        public int ZitroGuarantee { get; set; } = -1;

        // New suppliers (crawlers not yet implemented)
        public int TTAriaLink { get; set; } = -1;
        public int TTAriaColor { get; set; } = -1;
        public int TTAriaPartNumber { get; set; } = -1;
        public int UbileLink { get; set; } = -1;
        public int UbileColor { get; set; } = -1;
        public int UbilePartNumber { get; set; } = -1;
        public int NineteenKalaLink { get; set; } = -1; // 19kala.com
        public int NineteenKalaColor { get; set; } = -1;
        public int SadralandLink { get; set; } = -1;
        public int SadralandColor { get; set; } = -1;
        public int SadralandPartNumber { get; set; } = -1;
        public int KalatikLink { get; set; } = -1;
        public int KalatikColor { get; set; } = -1;
        public int KalatikPartNumber { get; set; } = -1;
        public int MoboniazLink { get; set; } = -1;
        public int MoboniazColor { get; set; } = -1;
    }
    #endregion

    #region Calculator
    public class CalculatorModel
    {
        public required CalculatorType Type { get; set; }
        public required Convertor Convertor { get; set; }
        public required string ExcelFilePath { get; set; }
        public required int RepetitionPerDayInMinutes { get; set; }
        public required int CrawlAndStoreRepetitionInMinutes { get; set; }
        public required int SnappShopUpdateRepetitionInMinutes { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
        /// <summary>
        /// Maximum degree of parallelism for product processing.
        /// Set to 1 for sequential processing (default), or higher for parallel processing.
        /// Note: Parallel processing requires careful consideration of rate limits.
        /// </summary>
        public int? ParallelProductProcessing { get; set; } = 1;
        /// <summary>
        /// When true, fetches and persists SnappShop API snapshots during calculation.
        /// Disable if experiencing rate limiting (429) errors.
        /// </summary>
        public bool EnableSnapshotFetch { get; set; } = false;
        public required decimal MinimumProfitPercentage { get; set; }
        public required decimal MaximumProfitPercentage { get; set; }
        public required int StockQuantity { get; set; }
        public required long RoundPriceRatio { get; set; }
        public required decimal DiscountPercentage { get; set; }
        public required SnappShop_Model SnappShop { get; set; }
        public required Mobile140_Model Mobile140 { get; set; }
        public required GooshiShop_Model GooshiShop { get; set; }
        public required Lipak_Model Lipak { get; set; }
        public required TechnoLife_Model TechnoLife { get; set; }
        public required HamrahTel_Model HamrahTel { get; set; }
        public required Farnaa_Model Farnaa { get; set; }
        public required Avaneed_Model Avaneed { get; set; }
        public required Barsam_Model Barsam { get; set; }
        public required Ctelecom_Model Ctelecom { get; set; }
        public required GooshiOnline_Model GooshiOnline { get; set; }
        public required Digikala_Model Digikala { get; set; }
        public required GooshiPlaza_Model GooshiPlaza { get; set; }
        public required TellStar_Model TellStar { get; set; }
        public required HamrahSeeb_Model HamrahSeeb { get; set; }
        public required PershiaMobile_Model PershiaMobile { get; set; }
        public required SanaHamrah_Model SanaHamrah { get; set; }
        public required Kalamik_Model Kalamik { get; set; }
        public required Zitro_Model Zitro { get; set; }
        public NineteenKala_Model? NineteenKala { get; set; }
        public Kalatik_Model? Kalatik { get; set; }
        public Moboniaz_Model? Moboniaz { get; set; }
    }

    #region SnappShop
    public class SnappShop_Model
    {
        public required bool IsActive { get; set; }
        public required bool OnlyBoxMode { get; set; }
        public required bool UseForPricing { get; set; }
        public decimal InfrastructureFeeRate { get; set; } = 0;
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
        public required string SpreadId { get; set; }
        public required decimal Commission { get; set; }
        public required long DeliveryCost { get; set; }
        public required long? PriceBalanceUnit { get; set; }
        public required decimal PriceBalancePercentage { get; set; }
        public required PriceBalanceType PriceBalanceType { get; set; }
        public required int DeliveryPeriodToWarehouseDay { get; set; }
        public required int PossibilityExpressDelivery { get; set; }
        public required string Token { get; set; }
        public required string TokenApi { get; set; }
        public required bool UseTokenApi { get; set; }
        public bool ResetStockBeforeRun { get; set; } = false;
        public bool ResetAlsoDisable { get; set; } = false;
        public SnappShopCategoryPricingSettings CategoryPricing { get; set; } = new();
        public required string ShopCode { get; set; }
        public required string UserAgent { get; set; }
        public required int MaximumOrder { get; set; }
        public required int Stock { get; set; }
        public required int LeadTime { get; set; }
        public required bool HasExpressDelivery { get; set; }
        public required bool UseFixPrice { get; set; }
    }

    public class CategoryPricingProfile
    {
        public required string CategoryKey { get; set; }
        public string? CategoryName { get; set; }
        public decimal CommissionRate { get; set; }
        public decimal InfrastructureFeeRate { get; set; }
        public decimal TargetMarginPercent { get; set; }
        public decimal MinMarginPercent { get; set; }
        public decimal? MaxMarginPercent { get; set; }
        public decimal? ExtraBufferPercent { get; set; }
    }

    public class SnappShopCategoryPricingSettings
    {
        public List<CategoryPricingProfile> CategoryProfiles { get; set; } = new();
        public CategoryPricingProfile DefaultProfile { get; set; } = new()
        {
            CategoryKey = "default",
            CategoryName = "default",
            CommissionRate = 0,
            InfrastructureFeeRate = 0,
            TargetMarginPercent = 0,
            MinMarginPercent = 0,
            MaxMarginPercent = null,
            ExtraBufferPercent = null
        };
    }
    #endregion

    #region Mobile140
    public class Mobile140_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region GooshiShop
    public class GooshiShop_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Lipak
    public class Lipak_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region TechnoLife
    public class TechnoLife_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region HamrahTel
    public class HamrahTel_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Farnaa
    public class Farnaa_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Avaneed
    public class Avaneed_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Barsam
    public class Barsam_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Ctelecom
    public class Ctelecom_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region GooshiOnline
    public class GooshiOnline_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Digikala
    public class Digikala_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region GooshiPlaza
    public class GooshiPlaza_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region TellStar
    public class TellStar_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region HamrahSeeb
    public class HamrahSeeb_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region PershiaMobile
    public class PershiaMobile_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region SanaHamrah
    public class SanaHamrah_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Kalamik
    public class Kalamik_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Zitro
    public class Zitro_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region NineteenKala
    public class NineteenKala_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Kalatik
    public class Kalatik_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #region Moboniaz
    public class Moboniaz_Model
    {
        public required bool IsActive { get; set; }
        public required CrawlerMethod Method { get; set; }
        public required bool ShowChrome { get; set; }
        public required int NumberCrawlAttempts { get; set; }
        public required decimal TaskDelay { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
    }
    #endregion

    #endregion
}
