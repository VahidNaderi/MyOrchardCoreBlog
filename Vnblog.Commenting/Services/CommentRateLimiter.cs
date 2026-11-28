
using Microsoft.AspNetCore.Http;
using System.Threading.RateLimiting;

namespace Vnblog.Commenting.Services;

public sealed class CommentRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<HttpContext> _limiter =
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var ip = context.Connection.RemoteIpAddress;

            if (ip?.IsIPv4MappedToIPv6 == true)
            {
                ip = ip.MapToIPv4();
            }

            var partitionKey = ip?.ToString() ?? "unknown";

            return RateLimitPartition.GetSlidingWindowLimiter(
                partitionKey,
                _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = 3,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 6,
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        });

    public ValueTask<RateLimitLease> AcquireAsync(
        HttpContext context,
        CancellationToken cancellationToken = default)
    {
        return _limiter.AcquireAsync(
            context,
            permitCount: 1,
            cancellationToken);
    }

    public void Dispose()
    {
        _limiter.Dispose();
    }
}
