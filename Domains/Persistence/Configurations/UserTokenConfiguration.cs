using Domains;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Configurations
{
    internal sealed class UserTokenConfiguration : object,
        IEntityTypeConfiguration<UserToken>
    {
        public UserTokenConfiguration() : base()
        {
        }

        public void Configure(EntityTypeBuilder<UserToken> builder)
        {
            builder
                .HasIndex(current => new { current.UserId })
                .IsUnique(unique: false)
                ;

        }
    }
}
