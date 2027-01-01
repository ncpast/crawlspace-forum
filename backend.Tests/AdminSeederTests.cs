using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Backend.Tests;

public class AdminSeederTests
{
    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        return db;
    }

    private static IConfiguration CreateConfiguration(string? username, string? password)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ADMIN_USERNAME"] = username,
                ["ADMIN_PASSWORD"] = password
            })
            .Build();
    }

    private static void AddSession(AppDbContext db, Account account)
    {
        db.Sessions.Add(new Session
        {
            AccountId = account.Id,
            TokenHash = "gigatokenhash",
            ExpiresAt = DateTime.UtcNow.AddDays(1)
        });
        db.SaveChanges();
    }

    [Fact]
    public void SeedAdmin_CreatesAdminAccount_WhenMissing()
    {
        using var db = CreateDbContext();
        var hasher = new PasswordHasher<Account>();
        var config = CreateConfiguration("AdminUser", "SuperSecret123!");

        AdminSeeder.SeedAdmin(db, config, hasher);

        var admin = Assert.Single(db.Accounts);
        Assert.Equal("AdminUser", admin.Username);
        Assert.Equal("ADMINUSER", admin.NormalizedUsername);
        Assert.Equal(Role.Admin, admin.Role);
        Assert.Null(admin.DeletedAt);
        Assert.NotEqual(
            PasswordVerificationResult.Failed,
            hasher.VerifyHashedPassword(admin, admin.PasswordHash!, "SuperSecret123!"));
    }

    [Fact]
    public void SeedAdmin_UpdatesExistingAccount_WithoutCreatingDuplicate()
    {
        using var db = CreateDbContext();
        var hasher = new PasswordHasher<Account>();

        var existing = new Account
        {
            Username = "AdminUser",
            NormalizedUsername = "ADMINUSER",
            Role = Role.User,
            DeletedAt = DateTime.UtcNow,
            RecoveryCodeHash = "gigarecoveryhash"
        };
        existing.PasswordHash = hasher.HashPassword(existing, "OldPassword123!");
        db.Accounts.Add(existing);
        db.SaveChanges();
        AddSession(db, existing);

        var config = CreateConfiguration("adminuser", "NewPassword456!");

        AdminSeeder.SeedAdmin(db, config, hasher);

        var admin = Assert.Single(db.Accounts);
        Assert.Equal(Role.Admin, admin.Role);
        Assert.Null(admin.DeletedAt);
        Assert.Equal(
            PasswordVerificationResult.Failed,
            hasher.VerifyHashedPassword(admin, admin.PasswordHash!, "OldPassword123!"));
        Assert.NotEqual(
            PasswordVerificationResult.Failed,
            hasher.VerifyHashedPassword(admin, admin.PasswordHash!, "NewPassword456!"));
        Assert.Null(admin.RecoveryCodeHash);
        Assert.Empty(db.Sessions);
    }

    [Fact]
    public void SeedAdmin_KeepsSessionsAndRecoveryCode_WhenRunAgainWithSameConfig()
    {
        using var db = CreateDbContext();
        var hasher = new PasswordHasher<Account>();
        var config = CreateConfiguration("AdminUser", "SuperSecret123!");

        AdminSeeder.SeedAdmin(db, config, hasher);

        var admin = Assert.Single(db.Accounts);
        admin.RecoveryCodeHash = "gigarecoveryhash";
        db.SaveChanges();
        AddSession(db, admin);

        AdminSeeder.SeedAdmin(db, config, hasher);

        Assert.Equal("gigarecoveryhash", Assert.Single(db.Accounts).RecoveryCodeHash);
        Assert.Single(db.Sessions);
    }

    [Fact]
    public void SeedAdmin_RevokesSessionsAndRecoveryCode_WhenUserAlreadyHasAdminPassword()
    {
        using var db = CreateDbContext();
        var hasher = new PasswordHasher<Account>();

        var existing = new Account
        {
            Username = "AdminUser",
            NormalizedUsername = "ADMINUSER",
            Role = Role.User,
            RecoveryCodeHash = "gigarecoveryhash"
        };
        existing.PasswordHash = hasher.HashPassword(existing, "SuperSecret123!");
        db.Accounts.Add(existing);
        db.SaveChanges();
        AddSession(db, existing);

        var config = CreateConfiguration("AdminUser", "SuperSecret123!");

        AdminSeeder.SeedAdmin(db, config, hasher);

        var admin = Assert.Single(db.Accounts);
        Assert.Equal(Role.Admin, admin.Role);
        Assert.Null(admin.RecoveryCodeHash);
        Assert.Empty(db.Sessions);
    }

    [Theory]
    [InlineData(null, "Password123!")]
    [InlineData("", "Password123!")]
    [InlineData("   ", "Password123!")]
    [InlineData("AdminUser", null)]
    [InlineData("AdminUser", "")]
    [InlineData("AdminUser", "   ")]
    [InlineData(null, null)]
    public void SeedAdmin_DoesNothing_WhenCredentialsMissingOrEmpty(string? username, string? password)
    {
        using var db = CreateDbContext();
        var hasher = new PasswordHasher<Account>();
        var config = CreateConfiguration(username, password);

        AdminSeeder.SeedAdmin(db, config, hasher);

        Assert.Empty(db.Accounts);
    }
}
