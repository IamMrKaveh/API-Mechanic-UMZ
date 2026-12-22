using Domain.Security.Aggregates;

namespace Infrastructure.Security.Configurations;

public sealed class AdminPasskeyCredentialConfiguration : IEntityTypeConfiguration<AdminPasskeyCredential>
{
    public void Configure(EntityTypeBuilder<AdminPasskeyCredential> builder)
    {
        builder.ToTable("AdminPasskeyCredentials");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.CredentialId).HasMaxLength(512).IsRequired();
        builder.Property(e => e.PublicKey).IsRequired();
        builder.Property(e => e.SignCount).IsRequired();
        builder.Property(e => e.AaGuid).IsRequired();
        builder.Property(e => e.Name).HasMaxLength(100).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();

        builder.HasOne<Domain.User.Aggregates.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => e.CredentialId).IsUnique();
        builder.HasIndex(e => e.UserId);
    }
}
