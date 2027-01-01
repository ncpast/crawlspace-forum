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
    int ReplyCount,
    bool IsDeleted
);

public record ReplyResponse(
    long Id,
    string Content,
    string Author,
    DateTime CreatedAt,
    bool IsDeleted
);

public record ThreadResponse(
    long Id,
    string PublicId,
    string Title,
    string Content,
    string Author,
    DateTime CreatedAt,
    DateTime BumpedAt,
    IReadOnlyList<ReplyResponse> Replies,
    bool IsDeleted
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