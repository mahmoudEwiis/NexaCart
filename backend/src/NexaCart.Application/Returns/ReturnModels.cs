using System.Text.Json.Serialization;
using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Application.Orders;
using NexaCart.Domain.Returns;

namespace NexaCart.Application.Returns;

public static class ReturnRules
{
    public const int CommentMaxLength = 1000;
    public const int AnswerMaxLength = 500;
    public const int MaxItems = 200;
}

public sealed record ReturnItemRequest(
    [property: JsonRequired] Guid OrderItemId, [property: JsonRequired] int Quantity);

/// <param name="OrderId">One of the customer's delivered orders.</param>
/// <param name="Reason">Why.</param>
/// <param name="Items">What to give back, each item once.</param>
/// <param name="Comment">Needed when the reason is Other.</param>
public sealed record CreateReturnRequest(
    [property: JsonRequired] Guid OrderId,
    [property: JsonRequired] ReturnReason Reason,
    IReadOnlyList<ReturnItemRequest> Items,
    string? Comment = null);

public sealed class CreateReturnRequestValidator : AbstractValidator<CreateReturnRequest>
{
    public CreateReturnRequestValidator()
    {
        RuleFor(request => request.Reason).IsInEnum();
        RuleFor(request => request.Comment).MaximumLength(ReturnRules.CommentMaxLength);
        RuleFor(request => request.Comment).NotEmpty().When(request => request.Reason == ReturnReason.Other);
        RuleFor(request => request.Items).NotEmpty();
        RuleFor(request => request.Items)
            .Must(items => items.Count <= ReturnRules.MaxItems
                && items.All(item => item is { Quantity: > 0 })
                && items.DistinctBy(item => item.OrderItemId).Count() == items.Count)
            .WithErrorCode("return_items")
            .WithMessage("Each item can only be there once, with at least one piece")
            .When(request => request.Items is { Count: > 0 });
    }
}

/// <summary>Newest first.</summary>
public sealed record MyReturnsQuery : PageRequest
{
    public Guid? OrderId { get; init; }
}

public sealed class MyReturnsQueryValidator : PageRequestValidator<MyReturnsQuery>;

/// <summary>Newest first.</summary>
public sealed record AdminReturnsQuery : PageRequest
{
    /// <summary>A part of the order's number, or of the customer's name, email or phone number.</summary>
    public string? Search { get; init; }

    public ReturnStatus? Status { get; init; }

    /// <summary>Whether the store has the items but gave nothing back yet, of an order that was paid.</summary>
    public bool? RefundDue { get; init; }

    public Guid? OrderId { get; init; }
}

public sealed class AdminReturnsQueryValidator : PageRequestValidator<AdminReturnsQuery>
{
    public AdminReturnsQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(OrderRules.SearchMaxLength);
        RuleFor(query => query.Status).IsInEnum();
    }
}

public sealed record AdminReturnCountsQuery(string? Search = null);

public sealed class AdminReturnCountsQueryValidator : AbstractValidator<AdminReturnCountsQuery>
{
    public AdminReturnCountsQueryValidator() =>
        RuleFor(query => query.Search).MaximumLength(OrderRules.SearchMaxLength);
}

/// <summary>How many returns wait for each step.</summary>
/// <param name="Requested">The customer waits for an answer.</param>
/// <param name="Approved">The items are on their way to the store.</param>
/// <param name="RefundDue">The store has the items but gave nothing back yet.</param>
public sealed record AdminReturnCounts(int Requested, int Approved, int RefundDue);

/// <param name="Version">The version that the employee saw.</param>
/// <param name="Answer">What the customer reads, such as where to send it.</param>
public sealed record ApproveReturnRequest(byte[] Version, string? Answer = null);

public sealed class ApproveReturnRequestValidator : AbstractValidator<ApproveReturnRequest>
{
    public ApproveReturnRequestValidator()
    {
        RuleFor(request => request.Version).NotEmpty();
        RuleFor(request => request.Answer).MaximumLength(ReturnRules.AnswerMaxLength);
    }
}

/// <param name="Version">The version that the employee saw.</param>
/// <param name="Answer">Why. The customer reads it.</param>
public sealed record RejectReturnRequest(byte[] Version, string Answer);

public sealed class RejectReturnRequestValidator : AbstractValidator<RejectReturnRequest>
{
    public RejectReturnRequestValidator()
    {
        RuleFor(request => request.Version).NotEmpty();
        RuleFor(request => request.Answer).NotEmpty().MaximumLength(ReturnRules.AnswerMaxLength);
    }
}

/// <param name="Id">Of the item in the return.</param>
/// <param name="Quantity">How many pieces are good enough to sell again.</param>
public sealed record RestockItemRequest([property: JsonRequired] Guid Id, [property: JsonRequired] int Quantity);

/// <param name="Version">The version that the employee saw.</param>
/// <param name="Restock">What goes back into the stock. Items that aren't here are not sold again.</param>
public sealed record ReceiveReturnRequest(byte[] Version, IReadOnlyList<RestockItemRequest> Restock);

public sealed class ReceiveReturnRequestValidator : AbstractValidator<ReceiveReturnRequest>
{
    public ReceiveReturnRequestValidator()
    {
        RuleFor(request => request.Version).NotEmpty();
        RuleFor(request => request.Restock).NotNull();
        RuleFor(request => request.Restock)
            .Must(items => items.All(item => item is { Quantity: >= 0 })
                && items.DistinctBy(item => item.Id).Count() == items.Count)
            .WithErrorCode("return_items")
            .WithMessage("Each item can only be there once, and not with less than nothing")
            .When(request => request.Restock is not null);
    }
}

/// <param name="Id">Of the item in the return.</param>
/// <param name="OrderItemId">The item of the order.</param>
/// <param name="Sku">As it was ordered.</param>
/// <param name="ProductName">As it was ordered.</param>
/// <param name="ProductNameAr">As it was ordered.</param>
/// <param name="VariantDescription">As it was ordered.</param>
/// <param name="VariantDescriptionAr">As it was ordered.</param>
/// <param name="Image">Of the product as it is now. Null without one.</param>
/// <param name="Quantity">How many pieces the customer gives back.</param>
/// <param name="Value">What the customer paid for them, without the part that a coupon took off.</param>
/// <param name="RestockedQuantity">How many can be sold again. Null until the store has them.</param>
public sealed record ReturnItemResponse(
    Guid Id,
    Guid OrderItemId,
    string Sku,
    string ProductName,
    string? ProductNameAr,
    string? VariantDescription,
    string? VariantDescriptionAr,
    ImageResponse? Image,
    int Quantity,
    decimal Value,
    int? RestockedQuantity);

/// <param name="Id">Of the return.</param>
/// <param name="OrderId">What was ordered.</param>
/// <param name="OrderNumber">What people call the order.</param>
/// <param name="Status">Where it is.</param>
/// <param name="Reason">Why.</param>
/// <param name="Comment">What the customer wrote.</param>
/// <param name="Answer">What the store answered.</param>
/// <param name="Items">What goes back.</param>
/// <param name="ItemsValue">What the customer paid for the items. The refund can differ, such as by the delivery.</param>
/// <param name="RefundedAmount">What went back for this return, or is on its way.</param>
/// <param name="CanCancel">Whether the customer can still keep the items.</param>
/// <param name="CreatedAt">When the customer asked.</param>
public sealed record ReturnResponse(
    Guid Id,
    Guid OrderId,
    string OrderNumber,
    ReturnStatus Status,
    ReturnReason Reason,
    string? Comment,
    string? Answer,
    IReadOnlyList<ReturnItemResponse> Items,
    decimal ItemsValue,
    decimal RefundedAmount,
    bool CanCancel,
    DateTimeOffset CreatedAt);

/// <param name="Return">What the customer sees.</param>
/// <param name="Customer">Who ordered it.</param>
/// <param name="Owed">What the customer paid for items that the store has, and didn't get back.</param>
/// <param name="RefundDue">Whether nothing was given back yet, of an order that was paid.</param>
/// <param name="Version">Send it back with every change.</param>
public sealed record AdminReturnResponse(
    ReturnResponse Return, OrderCustomerResponse Customer, decimal Owed, bool RefundDue, byte[] Version);
