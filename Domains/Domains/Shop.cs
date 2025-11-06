using Domains.Enums;
using Domains.SeedWork;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace Domains
{
    public class Shop:
         Entity,
         IEntityHasIsActive,
         IEntityHasIsUndeletable
    {
        #region Constructor
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        public Shop() : base()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        {
            ShowChrome = false;
            IsUndeletable = true;
        }
        #endregion /Constructor

        [Required]
        public Enums.Shop Name { get; set; }

        [Required]
        [DefaultValue(CrawlerMethod.Selenium)]
        public Domains.Enums.CrawlerMethod Method { get; set; }

        [DefaultValue(false)]
        public bool ShowChrome { get; set; }

        [Required]
        public int NumberCrawlAttempts { get; set; }

        [Required]
        [DefaultValue(0.5)]
        public decimal TaskDelay { get; set; }

        [Required]
        [DefaultValue(10)]
        public int BatchSizeForRunTasks { get; set; }

        [AllowNull]
        public string? Color { get; set; }

        [AllowNull]
        public string? BaseUrl { get; set; }

        [AllowNull]
        public string? Username { get; set; }

        [AllowNull]
        public string? Password { get; set; }

        [AllowNull]
        public string? Description { get; set; }

        public bool IsActive { get; set; }

        public bool IsUndeletable { get; set; }
    }
}
