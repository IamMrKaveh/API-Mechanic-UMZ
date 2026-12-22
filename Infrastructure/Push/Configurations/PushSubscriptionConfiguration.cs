using Domain.Notification.Aggregates;

namespace Infrastructure.Push.Configurations;

public sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("PushSubscriptions");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Endpoint).HasMaxLength(2048).IsRequired();
        builder.Property(e => e.P256dh).HasMaxLength(512).IsRequired();
        builder.Property(e => e.Auth).HasMaxLength(256).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();

        builder.HasOne<Domain.User.Aggregates.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => e.Endpoint).IsUnique();
        builder.HasIndex(e => e.UserId);
    }
}
