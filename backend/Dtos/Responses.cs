namespace Backend.Dtos;

public record BoardResponse(int Id, string Slug, string Name, string Description);

public record PostResponse(
    long Id,
    string PublicId,
    string Title,
    string Content,
    string Author,
    DateTime CreatedAt,
    DateTime BumpedAt,
    int ReplyCount
);

public record ReplyResponse(
    long Id,
    string Content,
    string Author,
    DateTime CreatedAt
);

public record ThreadResponse(
    long Id,
    string PublicId,
    string Title,
    string Content,
    string Author,
    DateTime CreatedAt,
    DateTime BumpedAt,
    IReadOnlyList<ReplyResponse> Replies
);

public record AuthResponse(string Username, string Role);

public record RecoveryCodeResponse(string RecoveryCode);

public record SignupResponse(
    string Username,
    string Role,
    string RecoveryCode
);

public record ModerationLogResponse(
    long Id,
    string Moderator,
    string Action,
    long? PostId,
    long? ReplyId,
    string? TargetUsername,
    string? Reason,
    DateTime CreatedAt
);

public record ReportCreatedResponse(
    long Id,
    long? PostId,
    long? ReplyId,
    string Reason,
    string Status,
    DateTime CreatedAt
);

public record ModReportResponse(
    long Id,
    long? PostId,
    long? ReplyId,
    string? ReportedTitle,
    string ReportedContent,
    string? ReportedAuthor,
    string? BoardSlug,
    string? PostPublicId,
    string? ReporterUsername,
    string Reason,
    string Status,
    string? ResolvedBy,
    DateTime? ResolvedAt,
    DateTime CreatedAt
);