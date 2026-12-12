using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RewardMax.Api.Models;

namespace RewardMax.Api.Data.Configurations;

public sealed class UserPlatformPreferenceConfiguration : IEntityTypeConfiguration<UserPlatformPreference>
{
    public void Configure(EntityTypeBuilder<UserPlatformPreference> entity)
    {
        entity.ToTable("user_platform_preferences");
        entity.HasKey(e => new { e.UserId, e.PlatformId });
        entity.Property(e => e.UserId).HasColumnName("user_id");
        entity.Property(e => e.PlatformId).HasColumnName("platform_id");
        entity.Property(e => e.IsPreferred).HasColumnName("is_preferred").HasDefaultValue(false);
        entity.HasIndex(e => e.UserId).HasDatabaseName("idx_user_platform_preferences_user_id");
        entity.HasOne(e => e.User)
            .WithMany(u => u.PlatformPreferences)
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Platform)
            .WithMany(p => p.UserPreferences)
            .HasForeignKey(e => e.PlatformId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
