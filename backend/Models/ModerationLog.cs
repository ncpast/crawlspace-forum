namespace Backend.Models;

public class ModerationLog
{
    public long Id { get; set; }
    public long ModeratorId { get; set; }
    public Account Moderator { get; set; } = null!;
    public ModerationAction Action { get; set; }
    public long? PostId { get; set; }
    public Post? Post { get; set; }
    public long? ReplyId { get; set; }
    public Reply? Reply { get; set; }
    public long? TargetAccountId { get; set; }
    public Account? TargetAccount { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}