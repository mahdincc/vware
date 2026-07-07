using Domains.SeedWork;
using System.ComponentModel.DataAnnotations;

namespace Domains
{
    public class Crawler : 
        Entity, 
        IEntityHasIsSystemic, 
        IEntityHasIsActive
    {
        #region Constructor
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        public Crawler() : base()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        {
            IsActive = true;

            Products =
                new List<Product>();
        }
        #endregion /Constructor

        [Required]
        public string Title { get; set; }

        public string? Description { get; set; }

        public virtual IList<Product> Products { get; private set; }

        public virtual IList<PriceUpdate> PriceUpdate { get; private set; }

        public bool IsSystemic { get; set; }

        public bool IsActive { get; set; }
    }
}
