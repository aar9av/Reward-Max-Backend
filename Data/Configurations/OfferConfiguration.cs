using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RewardMax.Api.Models;

namespace RewardMax.Api.Data.Configurations;

public sealed class OfferConfiguration : IEntityTypeConfiguration<Offer>
{
    public void Configure(EntityTypeBuilder<Offer> entity)
    {
        entity.ToTable("offers");
        entity.HasKey(e => e.OfferId);
        entity.Property(e => e.OfferId).HasColumnName("offer_id").UseIdentityAlwaysColumn();
        entity.Property(e => e.CategoryId).HasColumnName("category_id").IsRequired();
        entity.Property(e => e.PlatformId).HasColumnName("platform_id").IsRequired();
        entity.Property(e => e.CardId).HasColumnName("card_id").IsRequired();
        entity.Property(e => e.DiscountDetails).HasColumnName("discount_details").IsRequired();
        entity.Property(e => e.ExpiryDate).HasColumnName("expiry_date").IsRequired();
        entity.Property(e => e.SourceUrl).HasColumnName("source_url").HasMaxLength(2048);
        entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

        entity.HasIndex(e => new { e.CategoryId, e.PlatformId, e.ExpiryDate })
            .HasDatabaseName("idx_offers_category_platform_expiry");
        entity.HasIndex(e => e.ExpiryDate)
            .HasDatabaseName("idx_offers_expiry_date");
        entity.HasIndex(e => e.CardId)
            .HasDatabaseName("idx_offers_card_id");

        entity.HasOne(e => e.Category)
            .WithMany(c => c.Offers)
            .HasForeignKey(e => e.CategoryId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Platform)
            .WithMany(p => p.Offers)
            .HasForeignKey(e => e.PlatformId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Card)
            .WithMany(c => c.Offers)
            .HasForeignKey(e => e.CardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
