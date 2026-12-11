namespace ProofCV.Infrastructure.Identity;

// ======[ UserRoleService ]=========
public sealed class UserRoleService(UserManager<ApplicationUser> users) : IUserRoleService
{
    public async Task<Result> AddToRoleAsync(Guid userId, string role, CancellationToken ct = default)
    {
        if (!RoleNames.All.Contains(role)) return Result.Fail(ErrorCodes.Validation, "Unknown role.");
        var u = await users.FindByIdAsync(userId.ToString());
        if (u is null) return Result.Fail(ErrorCodes.NotFound, "User not found.");
        if (await users.IsInRoleAsync(u, role)) return Result.Ok();                       // idempotent
        var r = await users.AddToRoleAsync(u, role);
        if (!r.Succeeded) return Result.Fail(ErrorCodes.Validation, "Could not add the role.");
        await users.UpdateSecurityStampAsync(u);                                          // cookies pick up the new role within a minute
        return Result.Ok();
    }

    public async Task<Result> RemoveFromRoleAsync(Guid userId, string role, CancellationToken ct = default)
    {
        if (!RoleNames.All.Contains(role)) return Result.Fail(ErrorCodes.Validation, "Unknown role.");
        var u = await users.FindByIdAsync(userId.ToString());
        if (u is null) return Result.Fail(ErrorCodes.NotFound, "User not found.");
        if (!await users.IsInRoleAsync(u, role)) return Result.Ok();
        var r = await users.RemoveFromRoleAsync(u, role);
        if (!r.Succeeded) return Result.Fail(ErrorCodes.Validation, "Could not remove the role.");
        await users.UpdateSecurityStampAsync(u);
        return Result.Ok();
    }

    public async Task<IReadOnlyList<string>> GetRolesAsync(Guid userId, CancellationToken ct = default)
    {
        var u = await users.FindByIdAsync(userId.ToString());
        return u is null ? [] : (await users.GetRolesAsync(u)).OrderBy(x => x).ToList();
    }
}
