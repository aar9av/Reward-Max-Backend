using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RewardMax.Api.Models;

namespace RewardMax.Api.Data.Configurations;

public sealed class CardConfiguration : IEntityTypeConfiguration<Card>
{
    public void Configure(EntityTypeBuilder<Card> entity)
    {
        entity.ToTable("cards");
        entity.HasKey(e => e.CardId);
        entity.Property(e => e.CardId).HasColumnName("card_id").UseIdentityAlwaysColumn();
        entity.Property(e => e.CardName).HasColumnName("card_name").HasMaxLength(150).IsRequired();
        entity.Property(e => e.BankId).HasColumnName("bank_id").IsRequired();
        entity.Property(e => e.CardThemeColor).HasColumnName("card_theme_color").HasMaxLength(16).HasDefaultValue("#1E1E2E");
        entity.HasIndex(e => new { e.BankId, e.CardName }).IsUnique();
        entity.HasOne(e => e.Bank)
            .WithMany(b => b.Cards)
            .HasForeignKey(e => e.BankId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
