using NexaCart.Domain.Common;
using NexaCart.Domain.Reviews;

namespace NexaCart.UnitTests.Reviews;

public sealed class ProductReviewTests
{
    [Fact]
    public void Changed_review_waits_again()
    {
        var review = ProductReview.Write(Guid.NewGuid(), Guid.NewGuid(), 4, "Good");
        review.Reject("Too short");
        Assert.Equal((ReviewStatus.Rejected, "Too short"), (review.Status, review.Answer));

        review.Edit(4, "Good and soft");
        Assert.Equal((ReviewStatus.Pending, null), (review.Status, review.Answer));

        review.Approve();
        review.Edit(5, "Good and soft");
        Assert.Equal(ReviewStatus.Pending, review.Status);
    }

    [Fact]
    public void Saving_the_same_words_changes_nothing()
    {
        var review = ProductReview.Write(Guid.NewGuid(), Guid.NewGuid(), 4, null);
        review.Approve();

        review.Edit(4, null);

        Assert.Equal(ReviewStatus.Approved, review.Status);
    }

    [Fact]
    public void Decision_can_be_changed_but_not_repeated()
    {
        var review = ProductReview.Write(Guid.NewGuid(), Guid.NewGuid(), 4, null);
        review.Approve();
        Assert.Throws<InvalidStateException>(review.Approve);

        review.Reject(null);
        Assert.Throws<InvalidStateException>(() => review.Reject(null));
        review.Approve();
        Assert.Equal(ReviewStatus.Approved, review.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Rating_is_from_1_to_5(int rating) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ProductReview.Write(Guid.NewGuid(), Guid.NewGuid(), rating, null));
}
