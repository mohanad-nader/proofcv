using ProofCV.Infrastructure.Persistence;
using ProofCV.Infrastructure.Security;
using ProofCV.Web.Composition;
using ProofCV.Web.Middleware;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((ctx, lc) => lc.ReadFrom.Configuration(ctx.Configuration).WriteTo.Console().WriteTo.File("App_Data/logs/log-.txt", rollingInterval: RollingInterval.Day));

builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();

// ======[ Composition ]=========
builder.Services
    .AddClaimsModule(builder.Configuration)      // B
    .AddIssuerModule(builder.Configuration)      // C
    .AddPublicModule(builder.Configuration)      // D
    .AddPlatformCore(builder.Configuration);     // A

var app = builder.Build();

if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/error"); app.UseHsts(); }
app.UseForwardedHeaders();                          // no-op unless Proxy:KnownNetworks is configured
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseHttpsRedirection();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<SuspendedUserMiddleware>();       // signs out users whose Status != Active
app.UseAuthorization();
app.MapControllers();                               // attribute routing only (decision 1)

await DbInitializer.RunAsync(app, args);
app.Run();

public partial class Program;                       // for WebApplicationFactory<Program>
