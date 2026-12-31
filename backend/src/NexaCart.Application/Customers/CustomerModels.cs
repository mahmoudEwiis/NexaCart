using System.Text.Json.Serialization;
using FluentValidation;
using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Customers;

public static class CustomerRules
{
    public const int SearchMaxLength = 100;
    public const int ReasonMaxLength = 500;
}

/// <summary>Newest first.</summary>
public sealed record CustomersQuery : PageRequest
{
    /// <summary>A part of the name, the email or the phone number.</summary>
    public string? Search { get; init; }

    /// <summary>Whether the customer can sign in. Both when it is left out.</summary>
    public bool? IsActive { get; init; }
}

public sealed class CustomersQueryValidator : PageRequestValidator<CustomersQuery>
{
    public CustomersQueryValidator() =>
        RuleFor(query => query.Search).MaximumLength(CustomerRules.SearchMaxLength);
}

/// <param name="IsActive">Whether the customer can sign in.</param>
/// <param name="Reason">Needed to deactivate an account. Only employees read it.</param>
public sealed record CustomerStatusRequest([property: JsonRequired] bool IsActive, string? Reason = null);

public sealed class CustomerStatusRequestValidator : AbstractValidator<CustomerStatusRequest>
{
    public CustomerStatusRequestValidator() => RuleFor(request => request.Reason)
        .NotEmpty().When(request => !request.IsActive, ApplyConditionTo.CurrentValidator)
        .MaximumLength(CustomerRules.ReasonMaxLength);
}

/// <param name="Id">Of the account.</param>
/// <param name="FullName">What the customer is called.</param>
/// <param name="Email">What the customer signs in with.</param>
/// <param name="PhoneNumber">Written as +201xxxxxxxxx.</param>
/// <param name="IsActive">Whether the customer can sign in.</param>
/// <param name="OrderCount">All orders, also the cancelled ones.</param>
/// <param name="CreatedAt">When the account was made.</param>
public sealed record CustomerSummary(
    int Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    bool IsActive,
    int OrderCount,
    DateTimeOffset CreatedAt);

/// <param name="Reason">What the employee wrote.</param>
/// <param name="UserName">Who did it.</param>
/// <param name="CreatedAt">When it happened.</param>
public sealed record DeactivationResponse(string? Reason, string? UserName, DateTimeOffset CreatedAt);

/// <param name="Customer">What the list shows too.</param>
/// <param name="EmailConfirmed">Whether the email is known to be right.</param>
/// <param name="Language">What the customer gets emails in.</param>
/// <param name="IsEmployee">Employees can buy too, but their accounts aren't managed with the customers.</param>
/// <param name="CancelledCount">Orders that somebody cancelled, or that weren't paid.</param>
/// <param name="ReturnedCount">Orders that came back, because the customer didn't take them.</param>
/// <param name="PaidTotal">What the store got for all orders, without what it gave back.</param>
/// <param name="Deactivation">Why the customer can't sign in. Null for an active account.</param>
public sealed record CustomerResponse(
    CustomerSummary Customer,
    bool EmailConfirmed,
    string Language,
    bool IsEmployee,
    int CancelledCount,
    int ReturnedCount,
    decimal PaidTotal,
    DeactivationResponse? Deactivation);
