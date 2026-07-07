using Domains.SeedWork;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Domains
{
    public class Product: 
        Entity, 
        IEntityHasIsSystemic
    {
        #region Constructor
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        public Product() : base()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        {
        }
        #endregion /Constructor


        [Required]
        public string Link { get; set; }

        [Required]
        public string Name { get; set; }

        public string? EnName { get; set; }

        public string? Category { get; set; }

        public string? Brand { get; set; }

        public string? Warranty { get; set; }

        [Required]
        public string Seller { get; set; }

        public string? SellerLink { get; set; }

        public string? DeliveryType { get; set; }

        [Required]
        public string Color { get; set; }

        [Required]
        public long Price { get; set; }

        [Required]
        public long PriceWithDiscount { get; set; }

        [Required]
        public int PriceDiscountPercent { get; set; }

        public string? PriceUnit { get; set; }

        [DefaultValue(false)]
        public bool IsInBox { get; set; }

        public System.Guid? CrawlerId { get; set; }

        public virtual Crawler? Crawler { get; set; }

        public virtual IList<ProductPriceUpdate> ProductPriceUpdate { get; private set; }

        public bool IsSystemic { get; set; }
    }
}
