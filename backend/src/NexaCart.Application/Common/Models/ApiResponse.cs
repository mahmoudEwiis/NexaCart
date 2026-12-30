namespace NexaCart.Application.Common.Models;

/// <summary>The body of every successful response.</summary>
public sealed record ApiResponse<T>(bool Success, string Message, T Data);

public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string message) => new(true, message, data);
}
