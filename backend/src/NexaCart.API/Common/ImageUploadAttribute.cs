using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using NexaCart.Application.Images;

namespace NexaCart.API.Common;

/// <summary>Refuses a file that is too large before reading it.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ImageUploadAttribute : Attribute, IResourceFilter
{
    // The form around the file takes a little space too.
    private const long MaxRequestBytes = ImageRules.MaxFileBytes + (64 * 1024);

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (context.HttpContext.Request.ContentLength > MaxRequestBytes)
        {
            throw ImageErrors.TooLarge();
        }

        // For requests that don't say how long they are.
        if (context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = MaxRequestBytes;
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
