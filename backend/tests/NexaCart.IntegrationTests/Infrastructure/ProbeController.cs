using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Controllers;
using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.IntegrationTests.Infrastructure;

public sealed record ProbeItem(int UnitPrice);

public sealed record ProbeRequest(string? FullName, IReadOnlyList<ProbeItem>? Items);

public sealed class ProbeRequestValidator : AbstractValidator<ProbeRequest>
{
    public ProbeRequestValidator()
    {
        RuleFor(r => r.FullName).NotEmpty();
        RuleForEach(r => r.Items).ChildRules(item => item.RuleFor(i => i.UnitPrice).GreaterThan(0));
    }
}

/// <summary>Endpoints that fail on purpose, to test the error pipeline.</summary>
[AllowAnonymous]
[ApiVersion(1.0)]
public sealed class ProbeController : ApiControllerBase
{
    [HttpPost]
    public IActionResult Post(ProbeRequest request) => Success(request.FullName, "Accepted");

    [HttpGet("{failure}")]
    public IActionResult Fail(string failure) => throw (failure switch
    {
        "unauthorized" => new UnauthorizedException("probe_code", "Probe message"),
        "forbidden" => new ForbiddenException("probe_code", "Probe message"),
        "not-found" => new NotFoundException("probe_code", "Probe message"),
        "conflict" => new ConflictException("probe_code", "Probe message"),
        "invalid-state" => new InvalidStateException("probe_code", "Probe message"),
        "business-rule" => new BusinessRuleException("probe_code", "Probe message"),
        _ => (Exception)new InvalidOperationException("secret internal detail")
    });
}
