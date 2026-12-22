using Domain.Product.ValueObjects;
using Domain.ProductQnA.Aggregates;
using Domain.ProductQnA.Entities;
using Domain.ProductQnA.ValueObjects;
using Domain.User.ValueObjects;

namespace Infrastructure.ProductQnA.Configurations;

public sealed class ProductQuestionConfiguration : IEntityTypeConfiguration<ProductQuestion>
{
    public void Configure(EntityTypeBuilder<ProductQuestion> builder)
    {
        builder.ToTable("ProductQuestions");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.ProductId).HasConversion(id => id.Value, v => ProductId.From(v)).IsRequired();
        builder.Property(e => e.UserId).HasConversion(id => id.Value, v => UserId.From(v)).IsRequired();
        builder.Property(e => e.Body).HasMaxLength(500).IsRequired();
        builder.Property(e => e.Status)
            .HasConversion(v => v.Value, v => QuestionStatus.From(v))
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.ApprovedAt);
        builder.Property(e => e.UpdatedAt);

        builder.HasOne<Domain.Product.Aggregates.Product>()
            .WithMany()
            .HasForeignKey(e => e.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Domain.User.Aggregates.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(e => e.Answers)
            .WithOne()
            .HasForeignKey(a => a.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Metadata
            .FindNavigation(nameof(ProductQuestion.Answers))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(e => new { e.ProductId, e.Status, e.CreatedAt });
        builder.HasIndex(e => new { e.UserId, e.Status, e.CreatedAt });
    }
}

public sealed class ProductAnswerConfiguration : IEntityTypeConfiguration<ProductAnswer>
{
    public void Configure(EntityTypeBuilder<ProductAnswer> builder)
    {
        builder.ToTable("ProductAnswers");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.QuestionId).HasConversion(id => id.Value, v => QuestionId.From(v)).IsRequired();
        builder.Property(e => e.AuthorUserId).HasConversion(id => id.Value, v => UserId.From(v)).IsRequired();
        builder.Property(e => e.AuthorKind).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.Body).HasMaxLength(1000).IsRequired();
        builder.Property(e => e.Status)
            .HasConversion(v => v.Value, v => QuestionStatus.From(v))
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.ApprovedAt);
        builder.Property(e => e.UpdatedAt);

        builder.HasOne<Domain.User.Aggregates.User>()
            .WithMany()
            .HasForeignKey(e => e.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.QuestionId, e.Status });
    }
}
