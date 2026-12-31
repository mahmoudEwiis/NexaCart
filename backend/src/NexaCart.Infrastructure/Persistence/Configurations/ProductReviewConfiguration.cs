using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Reviews;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Reviews;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class ProductReviewConfiguration : IEntityTypeConfiguration<ProductReview>
{
    public void Configure(EntityTypeBuilder<ProductReview> builder)
    {
        builder.ToTable("ProductReviews", table => table.HasCheckConstraint(
            "CK_ProductReviews_Rating",
            $"[Rating] BETWEEN {ProductReview.MinRating} AND {ProductReview.MaxRating}"));
        builder.Property(review => review.Status).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(review => review.Comment).HasMaxLength(ReviewRules.CommentMaxLength);
        builder.Property(review => review.Answer).HasMaxLength(ReviewRules.AnswerMaxLength);
        builder.Property(review => review.RowVersion).IsRowVersion();

        builder.HasIndex(review => new { review.UserId, review.ProductId }).IsUnique();
        // Every list of products reads the ratings.
        builder.HasIndex(review => new { review.ProductId, review.Status }).IncludeProperties(review => review.Rating);
        builder.HasIndex(review => review.Status);

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(review => review.UserId);
        builder.HasOne<Product>().WithMany().HasForeignKey(review => review.ProductId);
    }
}
