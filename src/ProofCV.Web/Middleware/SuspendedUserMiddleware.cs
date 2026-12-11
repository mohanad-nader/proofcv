using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;

namespace ProofCV.Web.Middleware;

// ======[ SuspendedUserMiddleware ]=========  signs out signed-in users whose account is no longer Active (next request after a suspension)
public sealed class SuspendedUserMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx, IAppDbContext db, SignInManager<ProofCV.Domain.Entities.Platform.ApplicationUser> signIn)
    {
        if (ctx.User.Identity?.IsAuthenticated == true && Guid.TryParse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var id)
            && !(ctx.Request.Path.StartsWithSegments("/account/login") || ctx.Request.Path.StartsWithSegments("/account/logout")))
        {
            var status = await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => (AccountStatus?)u.Status).FirstOrDefaultAsync(ctx.RequestAborted);
            if (status is null || status != AccountStatus.Active)
            {
                await signIn.SignOutAsync();
                ctx.Response.Redirect("/account/login");
                return;
            }
        }
        await next(ctx);
    }
}
