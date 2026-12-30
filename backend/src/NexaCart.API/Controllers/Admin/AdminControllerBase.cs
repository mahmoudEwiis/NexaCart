using Microsoft.AspNetCore.Mvc;

namespace NexaCart.API.Controllers.Admin;

/// <summary>Every action below /admin needs a <see cref="Authorization.HasPermissionAttribute"/>; a test checks it.</summary>
[Route("api/v{version:apiVersion}/admin/[controller]")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public abstract class AdminControllerBase : ApiControllerBase;
