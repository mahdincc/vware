using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Domains.Enums;
using Domains.SeedWork;
using ShopEnum = Domains.Enums.Shop;

namespace Domains
{
    public class CrawlerRun : Entity
    {
        public CrawlerRun()
        {
            Pages = new List<CrawlerPage>();
            NormalizedItems = new List<CrawlerNormalizedItem>();
            Status = CrawlerRunStatus.Pending;
        }

        [Required]
        public string Source { get; set; } = string.Empty;

        public ShopEnum Shop { get; set; }

        public CrawlerRunStatus Status { get; set; }

        public DateTime StartedAtUtc { get; set; }

        public DateTime? CompletedAtUtc { get; set; }

        public int TotalPages { get; set; }

        public int SuccessCount { get; set; }

        public int FailureCount { get; set; }

        public string? OptionsJson { get; set; }

        public string? RunKey { get; set; }

        public virtual IList<CrawlerPage> Pages { get; private set; }

        public virtual IList<CrawlerNormalizedItem> NormalizedItems { get; private set; }
    }
}
