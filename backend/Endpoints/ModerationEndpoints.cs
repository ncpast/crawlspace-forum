using Backend.Data;
using Backend.Dtos;
using Backend.Models;
using Backend.Services;
using Microsoft.EntityFrameworkCore;

namespace Backend.Endpoints;

public static class ModerationEndpoints
{
    private const int    MaxReasonLength = 500;
    private const int    MaxLogEntries   = 100;
    private const string DeletedText     = "[ content deleted ]";

    public static void MapModerationEndpoints(this WebApplication app)
    {
        app.MapPost("/mod/posts/{id:long}/delete", async (
            long id,
            ModDeleteRequest? req,
            HttpContext context,
            CurrentAccountService currentAccountService,
            AppDbContext db) =>
        {
            var (moderator, authError) = await RequireRoleAsync(
                context,
                currentAccountService,
                Role.Mod,
                Role.Admin);

            if (authError is not null)
                return authError;

            var (reason, reasonError) = ValidateReason(req);
            if (reasonError is not null)
                return reasonError;

            var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == id);
            if (post is null)
                return Results.NotFound(new { message = "Post not found." });

            if (post.DeletedAt is not null)
                return Results.Conflict(new { message = "Post is already deleted." });

            var now = DateTime.UtcNow;
            post.DeletedAt = now;
            post.DeletedBy = DeleteActor.Mod;
            post.Title     = DeletedText;
            post.Content   = DeletedText;

            db.ModerationLogs.Add(new ModerationLog
            {
                ModeratorId = moderator!.Id,
                Action = ModerationAction.DeletePost,
                PostId = post.Id,
                Reason = reason,
                CreatedAt = now
            });

            await db.SaveChangesAsync();

            return Results.NoContent();
        });

        app.MapPost("/mod/replies/{id:long}/delete", async (
            long id,
            ModDeleteRequest? req,
            HttpContext context,
            CurrentAccountService currentAccountService,
            AppDbContext db) =>
        {
            var (moderator, authError) = await RequireRoleAsync(
                context,
                currentAccountService,
                Role.Mod,
                Role.Admin);

            if (authError is not null)
                return authError;

            var (reason, reasonError) = ValidateReason(req);
            if (reasonError is not null)
                return reasonError;

            var reply = await db.Replies.FirstOrDefaultAsync(r => r.Id == id);
            if (reply is null)
                return Results.NotFound(new { message = "Reply not found." });

            if (reply.DeletedAt is not null)
                return Results.Conflict(new { message = "Reply is already deleted." });

            var now = DateTime.UtcNow;
            reply.DeletedAt = now;
            reply.DeletedBy = DeleteActor.Mod;
            reply.Content   = DeletedText;

            db.ModerationLogs.Add(new ModerationLog
            {
                ModeratorId = moderator!.Id,
                Action = ModerationAction.DeleteReply,
                ReplyId = reply.Id,
                Reason = reason,
                CreatedAt = now
            });

            await db.SaveChangesAsync();

            return Results.NoContent();
        });

        app.MapGet("/mod/log", async (
            HttpContext context,
            CurrentAccountService currentAccountService,
            AppDbContext db) =>
        {
            var (_, authError) = await RequireRoleAsync(
                context,
                currentAccountService,
                Role.Mod,
                Role.Admin);

            if (authError is not null)
                return authError;

            var logs = await db.ModerationLogs
                .AsNoTracking()
                .OrderByDescending(l => l.CreatedAt)
                .ThenByDescending(l => l.Id)
                .Take(MaxLogEntries)
                .Select(l => new ModerationLogResponse(
                    l.Id,
                    l.Moderator.Username,
                    l.Action.ToString(),
                    l.PostId,
                    l.ReplyId,
                    l.TargetAccount != null ? l.TargetAccount.Username : null,
                    l.Reason,
                    l.CreatedAt
                ))
                .ToListAsync();

            return Results.Ok(logs);
        }).RequireRateLimiting("read");

        app.MapPut("/admin/accounts/{username}/role", async (
            string username,
            UpdateRoleRequest? req,
            HttpContext context,
            CurrentAccountService currentAccountService,
            AppDbContext db) =>
        {
            var (admin, authError) = await RequireRoleAsync(
                context,
                currentAccountService,
                Role.Admin);

            if (authError is not null)
                return authError;

            var roleText = req?.Role?.Trim();
            if (string.IsNullOrWhiteSpace(roleText) ||
                int.TryParse(roleText, out _) ||
                !Enum.TryParse<Role>(roleText, ignoreCase: true, out var newRole) ||
                !Enum.IsDefined(newRole))
            {
                return Results.BadRequest(new { message = "Role must be User, Mod, or Admin." });
            }

            var normalized = username.Trim().ToUpperInvariant();
            var target = await db.Accounts
                .FirstOrDefaultAsync(a => a.NormalizedUsername == normalized && a.DeletedAt == null);

            if (target is null)
                return Results.NotFound(new { message = "Account not found." });

            if (target.Id == admin!.Id && newRole != Role.Admin)
                return Results.BadRequest(new { message = "You cannot demote your own admin account." });

            var oldRole = target.Role;

            if (oldRole == newRole)
                return Results.Ok(new AuthResponse(target.Username, target.Role.ToString()));

            db.ModerationLogs.Add(new ModerationLog
            {
                ModeratorId     = admin!.Id,
                Action          = ModerationAction.ChangeRole,
                TargetAccountId = target.Id,
                Reason          = $"{oldRole} -> {newRole}",
                CreatedAt       = DateTime.UtcNow
            });

            target.Role = newRole;
            await db.SaveChangesAsync();

            return Results.Ok(new AuthResponse(target.Username, target.Role.ToString()));
        });
    }

    internal static async Task<(Account? Account, IResult? Error)> RequireRoleAsync(
        HttpContext context,
        CurrentAccountService currentAccountService,
        params Role[] allowedRoles)
    {
        var account = await currentAccountService.GetCurrentAccountAsync(context);
        if (account is null)
            return (null, Results.Unauthorized());

        if (!allowedRoles.Contains(account.Role))
        {
            return (null, Results.Json(
                new { message = "Forbidden." },
                statusCode: StatusCodes.Status403Forbidden));
        }

        return (account, null);
    }

    private static (string? Reason, IResult? Error) ValidateReason(ModDeleteRequest? req)
    {
        var reason = req?.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason))
            return (null, Results.BadRequest(new { message = "Reason is required." }));

        if (reason.Length > MaxReasonLength)
            return (null, Results.BadRequest(new { message = $"Reason cannot exceed {MaxReasonLength} characters." }));

        return (reason, null);
    }
}
