using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ProofCV.Application.Platform;

namespace ProofCV.Tests.Platform;

public class UserAdminServiceTests
{
    [Fact]
    public async Task CannotSuspendSelf_AndCannotRemoveLastAdmin()
    {
        using var t = new TestServices(); using var scope = t.Provider.CreateScope();
        var admin = await t.AddUserAsync(scope, "admin@x.test", RoleNames.Admin);
        var svc = scope.ServiceProvider.GetRequiredService<IUserAdminService>();

        Assert.Equal(ErrorCodes.Forbidden, (await svc.SuspendAsync(admin.Id, admin.Id, "testing note")).ErrorCode);
        var other = await t.AddUserAsync(scope, "other@x.test", RoleNames.Candidate);
        Assert.Equal(ErrorCodes.Conflict, (await svc.RemoveRoleAsync(other.Id, admin.Id, RoleNames.Admin)).ErrorCode);   // last admin
        Assert.Equal(ErrorCodes.Forbidden, (await svc.RemoveRoleAsync(admin.Id, admin.Id, RoleNames.Admin)).ErrorCode);   // self
    }

    [Fact]
    public async Task Suspend_SetsStatus_AndNeedsNote()
    {
        using var t = new TestServices(); using var scope = t.Provider.CreateScope();
        var admin = await t.AddUserAsync(scope, "admin@x.test", RoleNames.Admin);
        var victim = await t.AddUserAsync(scope, "v@x.test", RoleNames.Candidate);
        var svc = scope.ServiceProvider.GetRequiredService<IUserAdminService>();

        Assert.False((await svc.SuspendAsync(admin.Id, victim.Id, "x")).Succeeded);
        Assert.True((await svc.SuspendAsync(admin.Id, victim.Id, "abuse reported")).Succeeded);
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal(AccountStatus.Suspended, (await um.FindByIdAsync(victim.Id.ToString()))!.Status);
    }
}
