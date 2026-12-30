using FluentValidation;

namespace NexaCart.Application.Common.Models;

/// <summary>Which page of a list to return. Requests with filters inherit from it.</summary>
public abstract record PageRequest
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}

public abstract class PageRequestValidator<T> : AbstractValidator<T>
    where T : PageRequest
{
    private const int MaxPage = 100_000;
    private const int MaxPageSize = 100;

    protected PageRequestValidator()
    {
        RuleFor(request => request.Page).InclusiveBetween(1, MaxPage);
        RuleFor(request => request.PageSize).InclusiveBetween(1, MaxPageSize);
    }
}
