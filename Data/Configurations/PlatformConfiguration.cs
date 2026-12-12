using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RewardMax.Api.Models;

namespace RewardMax.Api.Data.Configurations;

public sealed class PlatformConfiguration : IEntityTypeConfiguration<Platform>
{
    public void Configure(EntityTypeBuilder<Platform> entity)
    {
        entity.ToTable("platforms");
        entity.HasKey(e => e.PlatformId);
        entity.Property(e => e.PlatformId).HasColumnName("platform_id").UseIdentityAlwaysColumn();
        entity.Property(e => e.PlatformName).HasColumnName("platform_name").HasMaxLength(150).IsRequired();
        entity.Property(e => e.PlatformImageUrl).HasColumnName("platform_image_url").HasMaxLength(2048);
        entity.HasIndex(e => e.PlatformName).IsUnique();
    }
}
