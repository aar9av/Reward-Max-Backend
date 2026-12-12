using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RewardMax.Api.Models;

namespace RewardMax.Api.Data.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> entity)
    {
        entity.ToTable("categories");
        entity.HasKey(e => e.CategoryId);
        entity.Property(e => e.CategoryId).HasColumnName("category_id").UseIdentityAlwaysColumn();
        entity.Property(e => e.CategoryName).HasColumnName("category_name").HasMaxLength(150).IsRequired();
        entity.Property(e => e.CategoryImageUrl).HasColumnName("category_image_url").HasMaxLength(2048);
        entity.HasIndex(e => e.CategoryName).IsUnique();
    }
}
