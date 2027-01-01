namespace Backend.Dtos;

public record CreatePostRequest(
    string Title,
    string Content,
    string? Author,
    string? DeletePassword = null
);

public record CreateReplyRequest(
    string Content,
    string? Author,
    string? DeletePassword = null
);

public record SignupRequest(string? Username, string? Password);

public record LoginRequest(string? Username, string? Password);

public record RecoverRequest(
    string? Username,
    string? RecoveryCode,
    string? NewPassword
);

public record DeleteContentRequest(string? Password);
public record ModDeleteRequest(string? Reason);
public record UpdateRoleRequest(string? Role);
