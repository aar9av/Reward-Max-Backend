using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RewardMax.Api.Models;

namespace RewardMax.Api.Data.Configurations;

public sealed class BankConfiguration : IEntityTypeConfiguration<Bank>
{
    public void Configure(EntityTypeBuilder<Bank> entity)
    {
        entity.ToTable("banks");
        entity.HasKey(e => e.BankId);
        entity.Property(e => e.BankId).HasColumnName("bank_id").UseIdentityAlwaysColumn();
        entity.Property(e => e.BankName).HasColumnName("bank_name").HasMaxLength(150).IsRequired();
        entity.Property(e => e.BankLogoUrl).HasColumnName("bank_logo_url").HasMaxLength(2048);
        entity.HasIndex(e => e.BankName).IsUnique();
    }
}
