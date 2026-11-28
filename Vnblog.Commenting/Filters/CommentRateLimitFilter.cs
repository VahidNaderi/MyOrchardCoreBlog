
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Globalization;
using System.Threading.RateLimiting;
using Vnblog.Commenting.Services;

namespace Vnblog.Commenting.Filters;

public sealed class CommentRateLimitFilter : IAsyncResourceFilter
{
    private readonly CommentRateLimiter _rateLimiter;

    public CommentRateLimitFilter(CommentRateLimiter rateLimiter)
    {
        _rateLimiter = rateLimiter;
    }

    public async Task OnResourceExecutionAsync(
        ResourceExecutingContext context,
        ResourceExecutionDelegate next)
    {
        using var lease = await _rateLimiter.AcquireAsync(
            context.HttpContext,
            context.HttpContext.RequestAborted);

        if (!lease.IsAcquired)
        {
            if (lease.TryGetMetadata(
                MetadataName.RetryAfter, out var retryAfter))
            {
                context.HttpContext.Response.Headers["Retry-After"] =
                    Math.Ceiling(retryAfter.TotalSeconds)
                        .ToString(CultureInfo.InvariantCulture);
            }

            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many comment submissions",
                Detail = "Please wait before submitting another comment."
            })
            {
                StatusCode = StatusCodes.Status429TooManyRequests
            };

            return;
        }

        await next();
    }
}
