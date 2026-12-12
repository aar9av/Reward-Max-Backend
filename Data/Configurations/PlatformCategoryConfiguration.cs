using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RewardMax.Api.Models;

namespace RewardMax.Api.Data.Configurations;

public sealed class PlatformCategoryConfiguration : IEntityTypeConfiguration<PlatformCategory>
{
    public void Configure(EntityTypeBuilder<PlatformCategory> entity)
    {
        entity.ToTable("platform_categories");
        entity.HasKey(e => new { e.PlatformId, e.CategoryId });
        entity.Property(e => e.PlatformId).HasColumnName("platform_id");
        entity.Property(e => e.CategoryId).HasColumnName("category_id");
        entity.HasOne(e => e.Platform)
            .WithMany(p => p.PlatformCategories)
            .HasForeignKey(e => e.PlatformId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Category)
            .WithMany(c => c.PlatformCategories)
            .HasForeignKey(e => e.CategoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
