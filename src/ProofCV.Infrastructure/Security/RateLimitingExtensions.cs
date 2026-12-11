using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace ProofCV.Infrastructure.Security;

// ======[ RateLimitingExtensions ]=========
public static class RateLimitingExtensions
{
    public static IServiceCollection AddRateLimitPolicies(this IServiceCollection services)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(RateLimitPolicies.Auth, ctx => ByIp(ctx, 10, TimeSpan.FromMinutes(5)));
            o.AddPolicy(RateLimitPolicies.Referee, ctx => ByIp(ctx, 20, TimeSpan.FromMinutes(10)));
            o.AddPolicy(RateLimitPolicies.PublicLookup, ctx => ByIp(ctx, 60, TimeSpan.FromMinutes(1)));
            o.AddPolicy(RateLimitPolicies.VerifyApi, ctx => ByUser(ctx, 10, TimeSpan.FromMinutes(1)));
            o.AddPolicy(RateLimitPolicies.ContactRequest, ctx => ByUser(ctx, 10, TimeSpan.FromHours(1)));
        });
        return services;
    }

    private static RateLimitPartition<string> ByIp(HttpContext ctx, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter("ip:" + ClientIp.Of(ctx), _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 });

    // per user id; anonymous callers fall back to the IP so the policy still protects the endpoint
    private static RateLimitPartition<string> ByUser(HttpContext ctx, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter("user:" + (ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ClientIp.Of(ctx)),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 });
}
