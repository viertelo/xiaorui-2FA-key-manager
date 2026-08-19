using Microsoft.EntityFrameworkCore;
using SecureAuthenticator.Core.Models;

namespace SecureAuthenticator.Vault;

public class VaultDbContext : DbContext
{
    public DbSet<AuthenticatorEntry> Entries { get; set; } = null!;
    public DbSet<VaultConfig> Configs { get; set; } = null!;

    public VaultDbContext(DbContextOptions<VaultDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuthenticatorEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Issuer).IsRequired();
            entity.Property(e => e.AccountName).IsRequired();
            entity.Property(e => e.EncryptedSecret).IsRequired();
        });

        modelBuilder.Entity<VaultConfig>(entity =>
        {
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Value).IsRequired();
        });
    }
}
