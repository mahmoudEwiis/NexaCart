using System.Text.Json;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using NexaCart.Application.Common.Models;

namespace NexaCart.API.Common;

/// <summary>Adds the API's own error fields (success, code, message, errors) to every ProblemDetails response.</summary>
public static class ApiProblemDetails
{
    private const string CodeKey = "code";
    private const string ErrorsKey = "errors";
    private const string ValidatorSuffix = "Validator";

    public static ProblemDetails Create(
        int status, string code, string message, IReadOnlyList<ApiError>? errors = null) => new()
        {
            Status = status,
            Detail = message,
            Extensions = { [CodeKey] = code, [ErrorsKey] = errors ?? [] }
        };

    public static void Customize(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        problem.Extensions["success"] = false;
        problem.Extensions["message"] = problem.Detail ?? problem.Title;
        problem.Extensions.TryAdd(CodeKey, DefaultCode(problem.Status ?? context.HttpContext.Response.StatusCode));
        problem.Extensions.TryAdd(ErrorsKey, Array.Empty<ApiError>());
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    }

    public static ApiError ToApiError(ValidationFailure failure) =>
        new(ToFieldPath(failure.PropertyName), ToErrorCode(failure.ErrorCode), failure.ErrorMessage);

    /// <summary>"Not Found" becomes "not_found".</summary>
    private static string DefaultCode(int status) =>
        ReasonPhrases.GetReasonPhrase(status).Replace(' ', '_').ToLowerInvariant();

    /// <summary>Uses the names the client sent: "Items[0].UnitPrice" and "$.items[0].unitPrice" match.</summary>
    private static string ToFieldPath(string? propertyName)
    {
        var path = propertyName ?? string.Empty;
        path = path.StartsWith("$.", StringComparison.Ordinal) ? path[2..] : path;
        return string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }

    /// <summary>"NotEmptyValidator" becomes "not_empty". Binding errors have no code.</summary>
    private static string ToErrorCode(string? errorCode)
    {
        if (string.IsNullOrEmpty(errorCode))
        {
            return "invalid";
        }

        var name = errorCode.EndsWith(ValidatorSuffix, StringComparison.Ordinal)
            ? errorCode[..^ValidatorSuffix.Length]
            : errorCode;
        return JsonNamingPolicy.SnakeCaseLower.ConvertName(name);
    }
}
