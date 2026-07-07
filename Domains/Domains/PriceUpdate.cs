using Domains.SeedWork;
using System.ComponentModel.DataAnnotations;

namespace Domains;

public class PriceUpdate :
        Entity,
        IEntityHasIsSystemic
{
    #region Constructor
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    public PriceUpdate() : base()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    {
    }
    #endregion /Constructor

    [Required]
    public long DeliveryCost { get; set; }

    [Required]
    public long PriceBalanceUnit { get; set; }

    [Required]
    public decimal Commission { get; set; }

    [Required]
    public decimal DiscountPercentage { get; set; }

    [Required]
    public decimal MinimumProfitPercentage { get; set; }

    [Required]
    public decimal MaximumProfitPercentage { get; set; }

    public System.Guid? CrawlerId { get; set; }

    public virtual Crawler? Crawler { get; set; }

    public virtual IList<ProductPriceUpdate> ProductPriceUpdate { get; private set; }

    public bool IsSystemic { get; set; }
}

