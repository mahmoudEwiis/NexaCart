using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.Application.Customers;

public static class CustomerRules
{
    public const int SearchMaxLength = 100;
}

public enum CustomerSort
{
    /// <summary>Whoever registered last comes first.</summary>
    Newest,

    /// <summary>Whoever paid the most comes first.</summary>
    HighestPaid,

    /// <summary>Whoever ordered last comes first, and those without orders at the end.</summary>
    LastOrder
}

public sealed record CustomersQuery : PageRequest
{
    /// <summary>A part of the name, the email or the phone number.</summary>
    public string? Search { get; init; }

    /// <summary>Whether the customer can sign in. Both when it is left out.</summary>
    public bool? IsActive { get; init; }

    public CustomerSort Sort { get; init; }
}

public sealed class CustomersQueryValidator : PageRequestValidator<CustomersQuery>
{
    public CustomersQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(CustomerRules.SearchMaxLength);
        RuleFor(query => query.Sort).IsInEnum();
    }
}

/// <param name="Search">A part of the name, the email or the phone number.</param>
public sealed record CustomerCountsQuery(string? Search = null);

public sealed class CustomerCountsQueryValidator : AbstractValidator<CustomerCountsQuery>
{
    public CustomerCountsQueryValidator() =>
        RuleFor(query => query.Search).MaximumLength(CustomerRules.SearchMaxLength);
}

/// <param name="Active">How many can sign in.</param>
/// <param name="Inactive">How many can't.</param>
public sealed record CustomerCounts(int Active, int Inactive);

/// <param name="Id">Of the account.</param>
/// <param name="FullName">What the customer is called.</param>
/// <param name="Email">What the customer signs in with.</param>
/// <param name="PhoneNumber">Written as +201xxxxxxxxx.</param>
/// <param name="IsActive">Whether the customer can sign in.</param>
/// <param name="IsEmployee">Employees can buy too, but their accounts aren't managed with the customers.</param>
/// <param name="OrderCount">All orders, also the cancelled ones.</param>
/// <param name="PaidTotal">What the store got for all orders, without what it gave back.</param>
/// <param name="LastOrderAt">When the last of all orders was placed. Null without orders.</param>
/// <param name="CreatedAt">When the account was made.</param>
public sealed record CustomerSummary(
    Guid Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    bool IsActive,
    bool IsEmployee,
    int OrderCount,
    decimal PaidTotal,
    DateTimeOffset? LastOrderAt,
    DateTimeOffset CreatedAt);

/// <param name="Customer">What the list shows too.</param>
/// <param name="EmailConfirmed">Whether the email is known to be right.</param>
/// <param name="Language">What the customer gets emails in.</param>
/// <param name="CancelledCount">Orders that somebody cancelled, or that weren't paid.</param>
/// <param name="ReturnedCount">Orders that came back, because the customer didn't take them.</param>
/// <param name="Deactivation">Why the customer can't sign in. Null for an active account.</param>
public sealed record CustomerResponse(
    CustomerSummary Customer,
    bool EmailConfirmed,
    string Language,
    int CancelledCount,
    int ReturnedCount,
    DeactivationResponse? Deactivation);
