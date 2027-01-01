using Backend.Data;
using Backend.Dtos;
using Backend.Models;
using Backend.Services;
using Microsoft.EntityFrameworkCore;

namespace Backend.Endpoints;

public static class ReportEndpoints
{
    private const int MaxReasonLength = 500;
    private const int MaxReportEntries = 100;

    public static void MapReportEndpoints(this WebApplication app)
    {
        app.MapPost("/reports", async (
            CreateReportRequest? req,
            HttpContext context,
            CurrentAccountService currentAccountService,
            AppDbContext db) =>
        {
            var (reason, errorMessage) = ValidateCreateRequest(req);
            if (errorMessage is not null)
                return Results.BadRequest(new { message = errorMessage });

            if (req!.PostId.HasValue)
            {
                if (!await db.Posts.AnyAsync(p => p.Id == req.PostId.Value))
                    return Results.NotFound(new { message = "Post not found." });
            }
            else
            {
                if (!await db.Replies.AnyAsync(r => r.Id == req.ReplyId!.Value))
                    return Results.NotFound(new { message = "Reply not found." });
            }

            var reporter = await currentAccountService.GetCurrentAccountAsync(context);

            var report = new Report
            {
                PostId = req.PostId,
                ReplyId = req.ReplyId,
                ReporterId = reporter?.Id,
                Reason = reason!,
                Status = ReportStatus.Open,
                CreatedAt = DateTime.UtcNow
            };

            db.Reports.Add(report);
            await db.SaveChangesAsync();

            var response = new ReportCreatedResponse(
                report.Id,
                report.PostId,
                report.ReplyId,
                report.Reason,
                report.Status.ToString(),
                report.CreatedAt);

            return Results.Created($"/mod/reports/{report.Id}", response);
        }).RequireRateLimiting("create-report");

        app.MapGet("/mod/reports", async (
            string? status,
            bool? registeredOnly,
            HttpContext context,
            CurrentAccountService currentAccountService,
            AppDbContext db) =>
        {
            var (_, authError) = await ModerationEndpoints.RequireRoleAsync(
                context,
                currentAccountService,
                Role.Mod,
                Role.Admin);

            if (authError is not null)
                return authError;

            if (!TryParseStatus(status, out var reportStatus))
                return Results.BadRequest(new { message = "Status must be Open, Resolved, or Dismissed." });

            var query = db.Reports
                .AsNoTracking()
                .Where(r => r.Status == reportStatus);

            if (registeredOnly == true)
                query = query.Where(r => r.ReporterId != null);

            var reports = await query
                .OrderBy(r => r.CreatedAt)
                .ThenBy(r => r.Id)
                .Take(MaxReportEntries)
                .Select(r => new ModReportResponse(
                    r.Id,
                    r.PostId,
                    r.ReplyId,
                    r.Post != null ? r.Post.Title : (r.Reply != null ? r.Reply.Post.Title : null),
                    r.Post != null ? r.Post.Content : (r.Reply != null ? r.Reply.Content : ""),
                    r.Post != null
                        ? r.Post.Author
                        : (r.Reply != null
                            ? (string.IsNullOrWhiteSpace(r.Reply.Author) ? "Anonymous" : r.Reply.Author)
                            : null),
                    r.Post != null ? r.Post.Board.Slug : (r.Reply != null ? r.Reply.Post.Board.Slug : null),
                    r.Post != null ? r.Post.PublicId : (r.Reply != null ? r.Reply.Post.PublicId : null),
                    r.Reporter != null ? r.Reporter.Username : null,
                    r.Reason,
                    r.Status.ToString(),
                    r.ResolvedByAccount != null ? r.ResolvedByAccount.Username : null,
                    r.ResolvedAt,
                    r.CreatedAt
                ))
                .ToListAsync();

            return Results.Ok(reports);
        }).RequireRateLimiting("read");

        app.MapPost("/mod/reports/{id:long}/resolve", (
            long id,
            ModReportActionRequest? req,
            HttpContext context,
            CurrentAccountService currentAccountService,
            AppDbContext db) =>
            HandleReportCloseAsync(
                id,
                req,
                ReportStatus.Resolved,
                ModerationAction.ResolveReport,
                context,
                currentAccountService,
                db));

        app.MapPost("/mod/reports/{id:long}/dismiss", (
            long id,
            ModReportActionRequest? req,
            HttpContext context,
            CurrentAccountService currentAccountService,
            AppDbContext db) =>
            HandleReportCloseAsync(
                id,
                req,
                ReportStatus.Dismissed,
                ModerationAction.DismissReport,
                context,
                currentAccountService,
                db));
    }

    public static (string? Reason, string? ErrorMessage) ValidateCreateRequest(CreateReportRequest? req)
    {
        if (req is null)
            return (null, "Request body is required.");

        if (req.PostId.HasValue == req.ReplyId.HasValue)
            return (null, "Specify exactly one of postId or replyId.");

        var reason = req.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason))
            return (null, "Reason is required.");

        if (reason.Length > MaxReasonLength)
            return (null, $"Reason cannot exceed {MaxReasonLength} characters.");

        return (reason, null);
    }

    public static bool TryParseStatus(string? rawStatus, out ReportStatus status)
    {
        if (string.IsNullOrWhiteSpace(rawStatus))
        {
            status = ReportStatus.Open;
            return true;
        }

        var trimmed = rawStatus.Trim();
        if (int.TryParse(trimmed, out _))
        {
            status = default;
            return false;
        }

        return Enum.TryParse(trimmed, ignoreCase: true, out status) && Enum.IsDefined(status);
    }

    private static async Task<IResult> HandleReportCloseAsync(
        long id,
        ModReportActionRequest? req,
        ReportStatus targetStatus,
        ModerationAction logAction,
        HttpContext context,
        CurrentAccountService currentAccountService,
        AppDbContext db)
    {
        var (moderator, authError) = await ModerationEndpoints.RequireRoleAsync(
            context,
            currentAccountService,
            Role.Mod,
            Role.Admin);

        if (authError is not null)
            return authError;

        var modReason = req?.Reason?.Trim();
        if (!string.IsNullOrEmpty(modReason) && modReason.Length > MaxReasonLength)
            return Results.BadRequest(new { message = $"Reason cannot exceed {MaxReasonLength} characters." });

        var report = await db.Reports.FirstOrDefaultAsync(r => r.Id == id);
        if (report is null)
            return Results.NotFound(new { message = "Report not found." });

        if (report.Status != ReportStatus.Open)
            return Results.Conflict(new { message = "Report is already closed." });

        var now = DateTime.UtcNow;
        report.Status = targetStatus;
        report.ResolvedBy = moderator!.Id;
        report.ResolvedAt = now;

        db.ModerationLogs.Add(new ModerationLog
        {
            ModeratorId = moderator.Id,
            Action = logAction,
            PostId = report.PostId,
            ReplyId = report.ReplyId,
            Reason = string.IsNullOrEmpty(modReason)
                ? $"Report #{report.Id}: {report.Reason}"
                : modReason,
            CreatedAt = now
        });

        await db.SaveChangesAsync();

        return Results.NoContent();
    }
}
