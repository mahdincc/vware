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
            //string passwordHash = "D2099AC355F75F82F1339FB36B4D90F92A913573AAAADD0672553DF629E2EC97886126B2DDCA77C4237C44C4D05290B4B5FBB67EE509B94B232756BCE5F83C20";
            //string passwordSalt = "2E040917A179AE9D43FDFC68E3D39E43E2CD8995367C0DF3327B11CBCFC7EAA9FFCCA865B0957178173132BEC6BC20386E4B70440215426BB2B868245509F1EC2CE78312A2E074E6EDBF078EDD75655733CDE62BE4453448DCC4BFFA173095C13E53DFF7F072D9BE874DF6C1BA670C5CDC41EB7A9A679E849F1D2A6CE7326494";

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
            //        PhoneNumber = "09123353287"
            //    },
            //    new User
            //    {
            //        Username = "mahdi",
            //        PasswordHash = pHash,
            //        PasswordSalt = pSalt,
            //        FullName = "Mahdi Agha Khani",
            //        PhoneNumber = "09336441097"
            //    },
            //    new User
            //    {
            //        Username = "siavash",
            //        PasswordHash = pHash,
            //        PasswordSalt = pSalt,
            //        FullName = "Siavash Esmaeili",
            //        PhoneNumber = "09125466740"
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
