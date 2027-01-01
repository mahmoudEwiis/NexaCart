using NexaCart.Domain.Common;

namespace NexaCart.Domain.Reviews;

/// <summary>What a customer thinks of a product they received. Everybody has at most one for each product.</summary>
public sealed class ProductReview : IAuditable
{
    public const int MinRating = 1;
    public const int MaxRating = 5;

    private ProductReview()
    {
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private init; }
    public Guid UserId { get; private init; }

    /// <summary>In stars, from 1 to 5.</summary>
    public int Rating { get; private set; }

    public string? Comment { get; private set; }
    public ReviewStatus Status { get; private set; }

    /// <summary>Why the store doesn't show it. Only the customer reads it.</summary>
    public string? Answer { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>Changes with every save, so an employee can't approve words they haven't read.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public static ProductReview Write(Guid productId, Guid userId, int rating, string? comment)
    {
        var review = new ProductReview { ProductId = productId, UserId = userId };
        review.Set(rating, comment);
        return review;
    }

    /// <summary>Waits for an employee again, unless nothing is different.</summary>
    public void Edit(int rating, string? comment)
    {
        if (rating != Rating || comment != Comment)
        {
            Set(rating, comment);
        }
    }

    public void Approve() => Move(ReviewStatus.Approved, null);

    /// <summary>Also takes an approved one out of the store.</summary>
    public void Reject(string? answer) => Move(ReviewStatus.Rejected, answer);

    private void Set(int rating, string? comment)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rating, MinRating);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rating, MaxRating);
        Rating = rating;
        Comment = comment;
        Status = ReviewStatus.Pending;
        Answer = null;
    }

    private void Move(ReviewStatus status, string? answer)
    {
        if (Status == status)
        {
            throw new InvalidStateException("review_status_not_allowed", $"The review is already {status}");
        }

        Status = status;
        Answer = answer;
    }
}
