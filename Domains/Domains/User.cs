using Domains.SeedWork;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace Domains
{
    public class User :
        Entity,
        IEntityHasIsActive
    {
        #region Constructor
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        public User() : base()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        {
            UserTokens = new List<UserToken>();
        }
        #endregion /Constructor

        [Required]
        public string Username { get; set; }

        [Required]
        public string FullName { get; set; }

        [AllowNull]
        public string ChatId { get; set; }

        [Required]
        public string PhoneNumber { get; set; }

        [Required]
        [System.Text.Json.Serialization.JsonIgnore]
        public byte[] PasswordHash { get; set; }

        [Required]
        [System.Text.Json.Serialization.JsonIgnore]
        public byte[] PasswordSalt { get; set; }

        public bool IsActive { get; set; }

        public virtual IList<UserToken> UserTokens { get; private set; }
    }
}
