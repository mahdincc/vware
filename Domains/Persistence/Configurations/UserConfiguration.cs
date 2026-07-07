using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using Domains;
using System.Security;

namespace Persistence.Configurations
{
    internal sealed class UserConfiguration
        : object,
        IEntityTypeConfiguration<User>
    {
        public UserConfiguration() : base()
        {
        }

        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder
              .HasMany(current => current.UserTokens)
              .WithOne(other => other.User)
              .IsRequired(required: false)
              .HasForeignKey(other => other.UserId)
              .OnDelete(deleteBehavior: DeleteBehavior.NoAction)
              ;

            #region Initial
            //string passwordHash = "REPLACE_WITH_ENV_SALT";
            //string passwordSalt = "REPLACE_WITH_ENV_SALT";

            //var pHash = ConvertHexStringToByteArray(passwordHash);
            //var pSalt = ConvertHexStringToByteArray(passwordSalt);

            //List<User> userDataList =
            //[
            //   new User
            //    {
            //        Username = "amin",
            //        PasswordHash = pHash,
            //        PasswordSalt = pSalt,
            //        FullName = "Amin Eisapour",
            //        PhoneNumber = "09XXXXXXXXX"
            //    },
            //    new User
            //    {
            //        Username = "mahdi",
            //        PasswordHash = pHash,
            //        PasswordSalt = pSalt,
            //        FullName = "Mahdi Agha Khani",
            //        PhoneNumber = "09XXXXXXXXX"
            //    },
            //    new User
            //    {
            //        Username = "siavash",
            //        PasswordHash = pHash,
            //        PasswordSalt = pSalt,
            //        FullName = "Siavash Esmaeili",
            //        PhoneNumber = "09XXXXXXXXX"
            //    }
            //];

            //builder.HasData(data: userDataList);
            #endregion
        }

        private static byte[] ConvertHexStringToByteArray(string hex)
        {
            return Enumerable.Range(0, hex.Length / 2)
                             .Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16))
                             .ToArray();
        }
    }
}
