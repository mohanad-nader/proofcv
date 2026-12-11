namespace ProofCV.Application.Platform;

public sealed record AdminUserRow(Guid Id, string Email, string DisplayName, AccountStatus Status, DateTime CreatedAt, DateTime? LastLoginAt, IReadOnlyList<string> Roles);
public sealed record AdminUserDetail(AdminUserRow User, bool EmailConfirmed, IReadOnlyList<AuditLogEntry> RecentAudit);

// ======[ UserAdminService ]=========
public sealed class UserAdminService(IAppDbContext db, UserManager<ApplicationUser> users, IUserRoleService roles, IAuditLogger audit) : IUserAdminService
{
    public async Task<PagedResult<AdminUserRow>> SearchAsync(string? q, string? role, AccountStatus? status, int page, int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var query = db.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(u => (u.Email != null && u.Email.ToLower().Contains(term)) || u.DisplayName.ToLower().Contains(term));
        }
        if (status is not null) query = query.Where(u => u.Status == status);
        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == u.Id && r.Name == role select ur.UserId).Any());

        var total = await query.CountAsync(ct);
        var page1 = await query.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new { u.Id, u.Email, u.DisplayName, u.Status, u.CreatedAt, u.LastLoginAt }).ToListAsync(ct);
        var ids = page1.Select(u => u.Id).ToList();
        var roleRows = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ids.Contains(ur.UserId) select new { ur.UserId, r.Name }).ToListAsync(ct);
        var rows = page1.Select(u => new AdminUserRow(u.Id, u.Email ?? "", u.DisplayName, u.Status, u.CreatedAt, u.LastLoginAt,
            roleRows.Where(r => r.UserId == u.Id).Select(r => r.Name!).OrderBy(n => n).ToList())).ToList();
        return new PagedResult<AdminUserRow>(rows, page, pageSize, total);
    }

    public async Task<AdminUserDetail?> GetAsync(Guid id, CancellationToken ct = default)
    {
        var u = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (u is null) return null;
        var userRoles = await roles.GetRolesAsync(id, ct);
        var idText = id.ToString();
        var audit20 = await db.AuditLogEntries.AsNoTracking()
            .Where(a => a.ActorUserId == id || (a.TargetType == "User" && a.TargetId == idText))
            .OrderByDescending(a => a.OccurredAt).Take(20).ToListAsync(ct);
        return new AdminUserDetail(new AdminUserRow(u.Id, u.Email ?? "", u.DisplayName, u.Status, u.CreatedAt, u.LastLoginAt, userRoles), u.EmailConfirmed, audit20);
    }

    public async Task<Result> SuspendAsync(Guid adminId, Guid userId, string note, CancellationToken ct = default)
    {
        if (adminId == userId) return Result.Fail(ErrorCodes.Forbidden, "You cannot suspend your own account.");
        return await SetStatusAsync(adminId, userId, AccountStatus.Suspended, AuditActions.UserSuspended, note);
    }

    public Task<Result> ReactivateAsync(Guid adminId, Guid userId, string note, CancellationToken ct = default)
        => SetStatusAsync(adminId, userId, AccountStatus.Active, AuditActions.UserReactivated, note);

    public async Task<Result> AddRoleAsync(Guid adminId, Guid userId, string role, CancellationToken ct = default)
    {
        var res = await roles.AddToRoleAsync(userId, role, ct);
        if (res.Succeeded) await audit.LogAsync(AuditActions.UserRoleAdded, "User", userId.ToString(), new { role }, ct: ct);
        return res;
    }

    public async Task<Result> RemoveRoleAsync(Guid adminId, Guid userId, string role, CancellationToken ct = default)
    {
        if (role == RoleNames.Admin)
        {
            if (adminId == userId) return Result.Fail(ErrorCodes.Forbidden, "You cannot remove your own Admin role.");
            var admins = (await users.GetUsersInRoleAsync(RoleNames.Admin)).Count;
            if (admins <= 1) return Result.Fail(ErrorCodes.Conflict, "The last administrator cannot be removed.");
        }
        var res = await roles.RemoveFromRoleAsync(userId, role, ct);
        if (res.Succeeded) await audit.LogAsync(AuditActions.UserRoleRemoved, "User", userId.ToString(), new { role }, ct: ct);
        return res;
    }

    private async Task<Result> SetStatusAsync(Guid adminId, Guid userId, AccountStatus status, string action, string note)
    {
        note = note?.Trim() ?? "";
        if (note.Length is < 3 or > 500) return Result.Fail(ErrorCodes.Validation, "A note of 3 to 500 characters is required.");
        var u = await users.FindByIdAsync(userId.ToString());
        if (u is null) return Result.Fail(ErrorCodes.NotFound, "User not found.");
        u.Status = status;
        var upd = await users.UpdateAsync(u);
        if (!upd.Succeeded) return Result.Fail(ErrorCodes.Validation, "Could not update the user.");
        await users.UpdateSecurityStampAsync(u);      // existing cookies die within the validation interval
        await audit.LogAsync(action, "User", userId.ToString(), new { note });
        return Result.Ok();
    }
}

public interface IUserAdminService
{
    Task<PagedResult<AdminUserRow>> SearchAsync(string? q, string? role, AccountStatus? status, int page, int pageSize = 20, CancellationToken ct = default);
    Task<AdminUserDetail?> GetAsync(Guid id, CancellationToken ct = default);
    Task<Result> SuspendAsync(Guid adminId, Guid userId, string note, CancellationToken ct = default);
    Task<Result> ReactivateAsync(Guid adminId, Guid userId, string note, CancellationToken ct = default);
    Task<Result> AddRoleAsync(Guid adminId, Guid userId, string role, CancellationToken ct = default);
    Task<Result> RemoveRoleAsync(Guid adminId, Guid userId, string role, CancellationToken ct = default);
}
