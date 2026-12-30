using System.Reflection;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Common.Models;

namespace NexaCart.API.Controllers;

public sealed record ApiStatus(string Name, string Version);

[ApiVersion(1.0)]
public sealed class StatusController : ApiControllerBase
{
    private static readonly ApiStatus Current = new(
        "NexaCart API",
        typeof(StatusController).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion);

    /// <summary>Returns the API name and version.</summary>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType<ApiResponse<ApiStatus>>(StatusCodes.Status200OK)]
    public IActionResult Get() => Success(Current, "The API is running");
}
