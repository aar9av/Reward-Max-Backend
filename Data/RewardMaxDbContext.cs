using Microsoft.EntityFrameworkCore;
using RewardMax.Api.Models;

namespace RewardMax.Api.Data;

public sealed class RewardMaxDbContext(DbContextOptions<RewardMaxDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Bank> Banks => Set<Bank>();
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<UserCard> UserCards => Set<UserCard>();
    public DbSet<Platform> Platforms => Set<Platform>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<PlatformCategory> PlatformCategories => Set<PlatformCategory>();
    public DbSet<UserPlatformPreference> UserPlatformPreferences => Set<UserPlatformPreference>();
    public DbSet<Offer> Offers => Set<Offer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RewardMaxDbContext).Assembly);
    }
}
