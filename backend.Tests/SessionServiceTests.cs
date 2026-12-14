using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Microsoft.Extensions.Configuration;

namespace Backend.Tests;

public class SessionServiceTests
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

    [Fact]
    public void GenerateToken_ProducesUniqueTokens()
    {
        var token1 = SessionService.GenerateToken();
        var token2 = SessionService.GenerateToken();

        Assert.NotEqual(token1, token2);
        Assert.Equal(64, token1.Length);
        Assert.Equal(64, token2.Length);
    }

    [Fact]
    public void HashToken_ProducesConsistentHash()
    {
        var token = SessionService.GenerateToken();

        var hash1 = SessionService.HashToken(token);
        var hash2 = SessionService.HashToken(token);

        Assert.Equal(hash1, hash2);
        Assert.NotEqual(token, hash1);
    }

    [Fact]
    public async Task CreateSessionAsync_SavesHashedToken()
    {
        using var db = CreateDbContext();

        var account = new Account
        {
            Username = "Tester",
            NormalizedUsername = "TESTER"
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var service = new SessionService(db, CreateConfiguration());

        var before = DateTime.UtcNow;

        var token = await service.CreateSessionAsync(account.Id);

        var after = DateTime.UtcNow;

        var session = await db.Sessions.SingleAsync();

        Assert.Equal(account.Id, session.AccountId);

        Assert.Equal(
            SessionService.HashToken(token),
            session.TokenHash
        );

        Assert.NotEqual(token, session.TokenHash);

        Assert.InRange(
            session.CreatedAt,
            before,
            after
        );

        Assert.InRange(
            session.ExpiresAt,
            before.AddDays(14),
            after.AddDays(14)
        );
    }

    [Fact]
    public async Task ValidateSessionAsync_ValidToken_ReturnsAccount()
    {
        using var db = CreateDbContext();

        var account = new Account
        {
            Username = "Tester",
            NormalizedUsername = "TESTER"
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var service = new SessionService(db, CreateConfiguration());

        var token = await service.CreateSessionAsync(account.Id);

        var result = await service.ValidateSessionAsync(token);

        Assert.NotNull(result);
        Assert.Equal(account.Id, result.Id);
        Assert.Equal("Tester", result.Username);
    }

    [Fact]
    public async Task ValidateSessionAsync_ExpiredSession_ReturnsNull()
    {
        using var db = CreateDbContext();

        var account = new Account
        {
            Username = "Tester",
            NormalizedUsername = "TESTER"
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var service = new SessionService(db, CreateConfiguration());

        var token = await service.CreateSessionAsync(account.Id);

        var session = await db.Sessions.SingleAsync();

        session.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        var result = await service.ValidateSessionAsync(token);

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateSessionAsync_UnknownToken_ReturnsNull()
    {
        using var db = CreateDbContext();

        var service = new SessionService(db, CreateConfiguration());

        var result = await service.ValidateSessionAsync(
            SessionService.GenerateToken()
        );

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateSessionAsync_DeletedAccount_ReturnsNull()
    {
        using var db = CreateDbContext();

        var account = new Account
        {
            Username = "Tester",
            NormalizedUsername = "TESTER"
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var service = new SessionService(db, CreateConfiguration());

        var token = await service.CreateSessionAsync(account.Id);

        account.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var result = await service.ValidateSessionAsync(token);

        Assert.Null(result);
    }

    [Fact]
    public async Task RevokeSessionAsync_ValidToken_InvalidatesSession()
    {
        using var db = CreateDbContext();

        var account = new Account
        {
            Username = "Tester",
            NormalizedUsername = "TESTER"
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var service = new SessionService(db, CreateConfiguration());

        var token = await service.CreateSessionAsync(account.Id);

        var before = await service.ValidateSessionAsync(token);
        Assert.NotNull(before);

        var revoked = await service.RevokeSessionAsync(token);
        Assert.True(revoked);

        var after = await service.ValidateSessionAsync(token);
        Assert.Null(after);

        Assert.Empty(db.Sessions);
    }

    private static IConfiguration CreateConfiguration()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:SessionLifetimeDays"] = "14"
            })
            .Build();
    }
}