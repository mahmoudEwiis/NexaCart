namespace NexaCart.Application.Common.Models;

/// <summary>One invalid field in a request.</summary>
public sealed record ApiError(string Field, string Code, string Message);
