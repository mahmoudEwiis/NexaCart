using NexaCart.Domain.Common;

namespace NexaCart.Application.Common.Exceptions;

/// <summary>Maps to 401.</summary>
public sealed class UnauthorizedException(string code, string message) : ExpectedException(code, message);

/// <summary>Maps to 403.</summary>
public sealed class ForbiddenException(string code, string message) : ExpectedException(code, message);

/// <summary>Maps to 404.</summary>
public sealed class NotFoundException(string code, string message) : ExpectedException(code, message);

/// <summary>Somebody else's service that the request needs doesn't work. Maps to 503.</summary>
public sealed class ServiceUnavailableException(string code, string message, Exception? innerException = null)
    : ExpectedException(code, message, innerException);

/// <summary>The request clashes with the current state of the data. Maps to 409.</summary>
public sealed class ConflictException(string code, string message, Exception? innerException = null)
    : ExpectedException(code, message, innerException)
{
    /// <summary>The names of the request's fields that clash, when they are known.</summary>
    public IReadOnlyList<string> Fields { get; init; } = [];
}
