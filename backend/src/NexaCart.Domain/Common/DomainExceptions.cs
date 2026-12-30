namespace NexaCart.Domain.Common;

/// <summary>
/// Base for expected failures. The message is safe to show to the client, and the code lets the frontend
/// translate it.
/// </summary>
public abstract class ExpectedException(string code, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string Code { get; } = code;
}

/// <summary>The request breaks a business rule. Maps to 422.</summary>
public sealed class BusinessRuleException(string code, string message) : ExpectedException(code, message);

/// <summary>The record's current state doesn't allow the change. Maps to 409.</summary>
public sealed class InvalidStateException(string code, string message) : ExpectedException(code, message);
