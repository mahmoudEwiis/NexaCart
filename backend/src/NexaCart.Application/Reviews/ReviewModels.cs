using System.Text.Json.Serialization;
using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Domain.Reviews;

namespace NexaCart.Application.Reviews;

public static class ReviewRules
{
    public const int CommentMaxLength = 1000;
    public const int AnswerMaxLength = 500;
    public const int SearchMaxLength = 200;

    /// <summary>As many as a page of the list can have.</summary>
    public const int MaxAtOnce = 100;
}

/// <param name="Rating">In stars, from 1 to 5.</param>
/// <param name="Comment">Optional.</param>
public sealed record SaveReviewRequest([property: JsonRequired] int Rating, string? Comment = null);

public sealed class SaveReviewRequestValidator : AbstractValidator<SaveReviewRequest>
{
    public SaveReviewRequestValidator()
    {
        RuleFor(request => request.Rating).InclusiveBetween(ProductReview.MinRating, ProductReview.MaxRating);
        RuleFor(request => request.Comment).MaximumLength(ReviewRules.CommentMaxLength);
    }
}

/// <summary>Newest first.</summary>
public sealed record ProductReviewsQuery : PageRequest;

public sealed class ProductReviewsQueryValidator : PageRequestValidator<ProductReviewsQuery>;

/// <param name="Id">Of the review.</param>
/// <param name="AuthorName">Only the first name of the customer.</param>
/// <param name="Rating">In stars, from 1 to 5.</param>
/// <param name="Comment">What the customer wrote, if anything.</param>
/// <param name="CreatedAt">When the customer wrote it first.</param>
public sealed record ReviewResponse(
    Guid Id, string AuthorName, int Rating, string? Comment, DateTimeOffset CreatedAt);

/// <param name="Rating">In stars, from 1 to 5.</param>
/// <param name="Comment">What the customer wrote, if anything.</param>
/// <param name="Status">Whether everybody can read it.</param>
/// <param name="Answer">Why the store doesn't show it, if it said so.</param>
public sealed record OwnReviewResponse(int Rating, string? Comment, ReviewStatus Status, string? Answer);

/// <param name="CanReview">Whether the customer received the product.</param>
/// <param name="Review">What the customer wrote, or null.</param>
public sealed record MyReviewResponse(bool CanReview, OwnReviewResponse? Review);

/// <summary>Newest first.</summary>
public sealed record AdminReviewsQuery : PageRequest
{
    /// <summary>A part of the product's name, the customer's name or the comment.</summary>
    public string? Search { get; init; }

    public ReviewStatus? Status { get; init; }

    /// <summary>Only the ones with this many stars.</summary>
    public int? Rating { get; init; }
}

public sealed class AdminReviewsQueryValidator : PageRequestValidator<AdminReviewsQuery>
{
    public AdminReviewsQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(ReviewRules.SearchMaxLength);
        RuleFor(query => query.Status).IsInEnum();
        RuleFor(query => query.Rating).InclusiveBetween(ProductReview.MinRating, ProductReview.MaxRating);
    }
}

/// <param name="Search">A part of the product's name, the customer's name or the comment.</param>
/// <param name="Rating">Only the ones with this many stars.</param>
public sealed record AdminReviewCountsQuery(string? Search = null, int? Rating = null);

public sealed class AdminReviewCountsQueryValidator : AbstractValidator<AdminReviewCountsQuery>
{
    public AdminReviewCountsQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(ReviewRules.SearchMaxLength);
        RuleFor(query => query.Rating).InclusiveBetween(ProductReview.MinRating, ProductReview.MaxRating);
    }
}

/// <param name="Pending">How many wait for an employee.</param>
/// <param name="Approved">How many are in the store.</param>
/// <param name="Rejected">How many the store doesn't show.</param>
public sealed record AdminReviewCounts(int Pending, int Approved, int Rejected);

/// <param name="Version">The version that the employee read.</param>
public sealed record ApproveReviewRequest(byte[] Version);

public sealed class ApproveReviewRequestValidator : AbstractValidator<ApproveReviewRequest>
{
    public ApproveReviewRequestValidator() => RuleFor(request => request.Version).NotEmpty();
}

/// <param name="Version">The version that the employee read.</param>
/// <param name="Answer">Why. Only the customer reads it.</param>
public sealed record RejectReviewRequest(byte[] Version, string? Answer = null);

public sealed class RejectReviewRequestValidator : AbstractValidator<RejectReviewRequest>
{
    public RejectReviewRequestValidator()
    {
        RuleFor(request => request.Version).NotEmpty();
        RuleFor(request => request.Answer).MaximumLength(ReviewRules.AnswerMaxLength);
    }
}

/// <param name="Id">Of the review.</param>
/// <param name="Version">The version that the employee read.</param>
public sealed record ReadReview(Guid Id, byte[] Version);

public sealed class ReadReviewValidator : AbstractValidator<ReadReview>
{
    public ReadReviewValidator()
    {
        RuleFor(review => review.Id).NotEmpty();
        RuleFor(review => review.Version).NotEmpty();
    }
}

public sealed record ApproveReviewsRequest(IReadOnlyList<ReadReview> Reviews);

public sealed class ApproveReviewsRequestValidator : AbstractValidator<ApproveReviewsRequest>
{
    public ApproveReviewsRequestValidator() => RuleFor(request => request.Reviews).AreReadReviews();
}

/// <param name="Reviews">Which ones.</param>
/// <param name="Answer">Why, the same for all. Only the customers read it.</param>
public sealed record RejectReviewsRequest(IReadOnlyList<ReadReview> Reviews, string? Answer = null);

public sealed class RejectReviewsRequestValidator : AbstractValidator<RejectReviewsRequest>
{
    public RejectReviewsRequestValidator()
    {
        RuleFor(request => request.Reviews).AreReadReviews();
        RuleFor(request => request.Answer).MaximumLength(ReviewRules.AnswerMaxLength);
    }
}

internal static class ReadReviewRules
{
    public static void AreReadReviews<T>(this IRuleBuilderInitial<T, IReadOnlyList<ReadReview>> rule) => rule
        .Cascade(CascadeMode.Stop)
        .NotEmpty()
        .Must(reviews => reviews.Count <= ReviewRules.MaxAtOnce)
        .WithErrorCode("too_many")
        .WithMessage($"Choose up to {ReviewRules.MaxAtOnce} reviews.")
        .Must(reviews => reviews.All(review => review is not null)
            && reviews.DistinctBy(review => review.Id).Count() == reviews.Count)
        .WithErrorCode("duplicate")
        .WithMessage("Every review can only be there once.")
        .ForEach(review => review.SetValidator(new ReadReviewValidator()));
}

/// <param name="Changed">How many were decided.</param>
/// <param name="Skipped">How many stayed as they were, because they were changed, decided or deleted meanwhile.</param>
public sealed record ReviewsDecidedResponse(int Changed, int Skipped);

/// <param name="Id">Of the product.</param>
/// <param name="Name">In English.</param>
/// <param name="NameAr">In Arabic.</param>
/// <param name="Slug">Its address in the store.</param>
/// <param name="Image">The main one.</param>
public sealed record ReviewedProductResponse(Guid Id, string Name, string? NameAr, string Slug, ImageResponse? Image);

/// <param name="Id">Of the review.</param>
/// <param name="Product">What it is about.</param>
/// <param name="CustomerName">The full name of who wrote it.</param>
/// <param name="Rating">In stars, from 1 to 5.</param>
/// <param name="Comment">What the customer wrote, if anything.</param>
/// <param name="Status">Whether everybody can read it.</param>
/// <param name="Answer">Why the store doesn't show it.</param>
/// <param name="OrderId">The last order that brought the customer the product.</param>
/// <param name="CreatedAt">When the customer wrote it first.</param>
/// <param name="Version">Send it back with every change.</param>
public sealed record AdminReviewResponse(
    Guid Id,
    ReviewedProductResponse Product,
    string CustomerName,
    int Rating,
    string? Comment,
    ReviewStatus Status,
    string? Answer,
    Guid? OrderId,
    DateTimeOffset CreatedAt,
    byte[] Version);
