using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

public class Account
{
    public long Id { get; set; }
    [Required, MaxLength(30)]
    public string Username { get; set; } = "";
    [Required, MaxLength(30)]
    public string NormalizedUsername { get; set; } = "";
    public string? PasswordHash { get; set; }
    public string? RecoveryCodeHash { get; set; }
    public Role Role { get; set; } = Role.User;
    public DateTime? DeletedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}