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

    /// <param name="maxPageSize">Higher only where somebody needs the whole list at once.</param>
    protected PageRequestValidator(int maxPageSize = 100)
    {
        RuleFor(request => request.Page).InclusiveBetween(1, MaxPage);
        RuleFor(request => request.PageSize).InclusiveBetween(1, maxPageSize);
    }
}
