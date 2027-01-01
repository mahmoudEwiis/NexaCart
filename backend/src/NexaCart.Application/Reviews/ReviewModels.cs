using System.Text.Json.Serialization;
using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Domain.Reviews;

namespace NexaCart.Application.Reviews;

public static class ReviewRules
{
    public const int CommentMaxLength = 1000;
    public const int AnswerMaxLength = 500;
    public const int SearchMaxLength = 200;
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

public sealed record ReviewedProductResponse(Guid Id, string Name, string? NameAr, string Slug);

/// <param name="Id">Of the review.</param>
/// <param name="Product">What it is about.</param>
/// <param name="CustomerName">The full name of who wrote it.</param>
/// <param name="Rating">In stars, from 1 to 5.</param>
/// <param name="Comment">What the customer wrote, if anything.</param>
/// <param name="Status">Whether everybody can read it.</param>
/// <param name="Answer">Why the store doesn't show it.</param>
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
    DateTimeOffset CreatedAt,
    byte[] Version);
