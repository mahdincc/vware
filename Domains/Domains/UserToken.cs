using Domains.SeedWork;
using System.ComponentModel.DataAnnotations;

namespace Domains
{
    public class UserToken :
        Entity,
        IEntityHasIsActive
    {
        #region Constructor
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        public UserToken() : base()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        {
        }
        #endregion /Constructor

        [Required]
        public string Token { get; set; }

        [Required]
        public System.Guid UserId { get; set; }

        public virtual User User { get; set; }

        public bool IsActive { get; set; }
    }
}
