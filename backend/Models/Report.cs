using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

public class Report
{
    public long Id { get; set; }
    public long? PostId { get; set; }
    public Post? Post { get; set; }
    public long? ReplyId { get; set; }
    public Reply? Reply { get; set; }
    // null = anonymous reporter
    public long? ReporterId { get; set; }
    public Account? Reporter { get; set; }
    [Required]
    public string Reason { get; set; } = "";
    public ReportStatus Status { get; set; } = ReportStatus.Open;
    public long? ResolvedBy { get; set; }           // Account ID
    public Account? ResolvedByAccount { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}