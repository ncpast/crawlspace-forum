using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

// Each ban is a new row, so history is kept
// An account is banned while it has a ban with RevokedAt null
public class Ban
{
    public long Id { get; set; }
    public long AccountId { get; set; }
    public Account Account { get; set; } = null!;
    public long ModeratorId { get; set; }
    public Account Moderator { get; set; } = null!;
    [Required]
    public string Reason { get; set; } = "";
    public DateTime? ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public long? RevokedBy { get; set; }            // Account ID
    public Account? RevokedByAccount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}