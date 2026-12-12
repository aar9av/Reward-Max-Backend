using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RewardMax.Api.Models;

namespace RewardMax.Api.Data.Configurations;

public sealed class UserCardConfiguration : IEntityTypeConfiguration<UserCard>
{
    public void Configure(EntityTypeBuilder<UserCard> entity)
    {
        entity.ToTable("user_cards");
        entity.HasKey(e => new { e.UserId, e.CardId });
        entity.Property(e => e.UserId).HasColumnName("user_id");
        entity.Property(e => e.CardId).HasColumnName("card_id");
        entity.Property(e => e.CreditLimit).HasColumnName("credit_limit").HasPrecision(15, 2);
        entity.HasIndex(e => e.UserId).HasDatabaseName("idx_user_cards_user_id");
        entity.HasOne(e => e.User)
            .WithMany(u => u.UserCards)
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Card)
            .WithMany(c => c.UserCards)
            .HasForeignKey(e => e.CardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
