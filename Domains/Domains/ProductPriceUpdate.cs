using Domains.SeedWork;
using System.ComponentModel.DataAnnotations;

namespace Domains;

public class ProductPriceUpdate :
        Entity,
        IEntityHasIsSystemic
{
    #region Constructor
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    public ProductPriceUpdate() : base()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    {
    }
    #endregion /Constructor

    [Required]
    public string ProductCode { get; set; }

    [Required]
    public long ProductNumber { get; set; }

    [Required]
    public long Price { get; set; }

    [Required]
    public bool CanGetBox { get; set; }

    [Required]
    public Domains.Enums.Shop Shop { get; set; }

    [Required]
    public string Link { get; set; }

    public System.Guid? ProductId { get; set; }

    public virtual Product? Product { get; set; }

    public System.Guid? PriceUpdateId { get; set; }

    public virtual PriceUpdate? PriceUpdate { get; set; }

    public bool IsSystemic { get; set; }
}
