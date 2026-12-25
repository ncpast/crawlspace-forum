using Backend.Data;
using Backend.Models;
using Microsoft.AspNetCore.Identity;

namespace Backend.Services;

public static class AdminSeeder
{
    public static void SeedAdmin(
        AppDbContext db,
        IConfiguration configuration,
        IPasswordHasher<Account> passwordHasher)
    {
        var rawUsername = configuration["ADMIN_USERNAME"];
        var password = configuration["ADMIN_PASSWORD"];

        if (string.IsNullOrWhiteSpace(rawUsername) || string.IsNullOrWhiteSpace(password))
            return;

        var username = rawUsername.Trim();
        var normalized = username.ToUpperInvariant();

        var admin = db.Accounts.SingleOrDefault(a => a.NormalizedUsername == normalized);
        if (admin is null)
        {
            admin = new Account
            {
                Username = username,
                NormalizedUsername = normalized
            };
            db.Accounts.Add(admin);
        }

        admin.Role = Role.Admin;
        admin.DeletedAt = null;
        admin.PasswordHash = passwordHasher.HashPassword(admin, password);

        db.SaveChanges();
    }
}
