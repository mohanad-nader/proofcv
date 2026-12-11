using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ProofCV.Infrastructure.Persistence;

// ======[ DbInitializer ]=========
// Database:Strategy = Migrate (main, prod) or EnsureCreated (feature branches, tests). --reset-db drops the database in Development.
public static class DbInitializer
{
    public static async Task RunAsync(WebApplication app, string[] args)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider; var cfg = sp.GetRequiredService<IConfiguration>();
        var db = sp.GetRequiredService<AppDbContext>();
        if (args.Contains("--reset-db") && app.Environment.IsDevelopment()) await db.Database.EnsureDeletedAsync();
        if (cfg["Database:Strategy"] == "Migrate") await db.Database.MigrateAsync(); else await db.Database.EnsureCreatedAsync();
        foreach (var seeder in sp.GetServices<IModuleSeeder>().OrderBy(s => s.Order)) await seeder.SeedAsync(sp, CancellationToken.None);
    }
}
