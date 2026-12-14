using Microsoft.EntityFrameworkCore;
using PetID.Models;

namespace PetID.Data;

public class PetIdDbContext(DbContextOptions<PetIdDbContext> options) : DbContext(options)
{
    public DbSet<PetUser> Users => Set<PetUser>();
    public DbSet<PetProfile> Pets => Set<PetProfile>();
    public DbSet<NfcIdentifier> NfcIdentifiers => Set<NfcIdentifier>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PetUser>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Email).HasMaxLength(256).IsRequired();
            entity.Property(user => user.NormalizedEmail).HasMaxLength(256).IsRequired();
            entity.Property(user => user.PasswordHash).IsRequired();
            entity.HasIndex(user => user.NormalizedEmail).IsUnique();
        });

        modelBuilder.Entity<PetProfile>(entity =>
        {
            entity.ToTable("Pets");
            entity.HasKey(pet => pet.Id);
            entity.HasAlternateKey(pet => new { pet.Id, pet.OwnerId });
            entity.Property(pet => pet.Name).HasMaxLength(100).IsRequired();
            entity.Property(pet => pet.Species).HasMaxLength(50).IsRequired();
            entity.Property(pet => pet.Breed).HasMaxLength(100);
            entity.Property(pet => pet.Description).HasMaxLength(1000);
            entity.Property(pet => pet.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(pet => pet.OwnerId);
            entity.HasOne(pet => pet.Owner)
                .WithMany(user => user.Pets)
                .HasForeignKey(pet => pet.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NfcIdentifier>(entity =>
        {
            entity.ToTable("NfcIdentifiers");
            entity.HasKey(identifier => identifier.Id);
            entity.Property(identifier => identifier.PublicId).HasDefaultValueSql("NEWID()");
            entity.Property(identifier => identifier.NfcUid).HasMaxLength(128);
            entity.Property(identifier => identifier.IsActive).HasDefaultValue(true);
            entity.Property(identifier => identifier.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(identifier => identifier.PublicId).IsUnique();
            entity.HasIndex(identifier => identifier.OwnerId);
            entity.HasOne(identifier => identifier.Owner)
                .WithMany(user => user.NfcIdentifiers)
                .HasForeignKey(identifier => identifier.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(identifier => identifier.Pet)
                .WithMany(pet => pet.NfcIdentifiers)
                .HasForeignKey(identifier => new { identifier.PetId, identifier.OwnerId })
                .HasPrincipalKey(pet => new { pet.Id, pet.OwnerId })
                .OnDelete(DeleteBehavior.NoAction);
        });
    }
}
