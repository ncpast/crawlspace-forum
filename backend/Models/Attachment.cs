using System.ComponentModel.DataAnnotations;

namespace Backend.Models;
public class Attachment
{
    public long Id { get; set; }
    public long PostId { get; set; }
    public Post Post { get; set; } = null!;
    public int Position { get; set; }
    [Required] public string StoragePath { get; set; } = "";
    [Required] public string OriginalFileName { get; set; } = "";
    [Required] public string MimeType { get; set; } = "";
    [Required] public string Sha256 { get; set; } = "";
    public long SizeBytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}