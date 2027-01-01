namespace Backend.Dtos;

public record CreatePostRequest(string Title, string Content, string? Author);

public record CreateReplyRequest(string Content, string? Author);

public record SignupRequest(string? Username, string? Password);

public record LoginRequest(string? Username, string? Password);

public record RecoverRequest(
    string? Username,
    string? RecoveryCode,
    string? NewPassword
);

public record ModDeleteRequest(string? Reason);

public record UpdateRoleRequest(string? Role);

public record CreateReportRequest(long? PostId, long? ReplyId, string? Reason);

public record ModReportActionRequest(string? Reason);