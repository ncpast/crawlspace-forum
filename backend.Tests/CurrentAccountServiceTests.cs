using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Backend.Tests;

public class CurrentAccountServiceTests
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

    private static IConfiguration CreateConfiguration()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:SessionLifetimeDays"] = "7"
            })
            .Build();
    }

    [Fact]
    public async Task GetCurrentAccountAsync_NoCookie_ReturnsNull()
    {
        using var db = CreateDbContext();

        var sessionService = new SessionService(db, CreateConfiguration());
        var currentAccountService = new CurrentAccountService(sessionService);

        var context = new DefaultHttpContext();

        var result = await currentAccountService.GetCurrentAccountAsync(context);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetCurrentAccountAsync_ValidCookie_ReturnsAccount()
    {
        using var db = CreateDbContext();

        var account = new Account
        {
            Username = "Tester",
            NormalizedUsername = "TESTER"
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var sessionService = new SessionService(db, CreateConfiguration());

        var token = await sessionService.CreateSessionAsync(account.Id);

        var currentAccountService = new CurrentAccountService(sessionService);

        var context = new DefaultHttpContext();

        context.Request.Headers.Cookie =
            $"{SessionCookieService.CookieName}={token}";

        var result = await currentAccountService.GetCurrentAccountAsync(context);

        Assert.NotNull(result);
        Assert.Equal(account.Id, result.Id);
        Assert.Equal("Tester", result.Username);
    }

    [Fact]
    public async Task GetCurrentAccountAsync_InvalidCookie_ReturnsNull()
    {
        using var db = CreateDbContext();

        var sessionService = new SessionService(db, CreateConfiguration());
        var currentAccountService = new CurrentAccountService(sessionService);

        var context = new DefaultHttpContext();

        context.Request.Headers.Cookie =
            $"{SessionCookieService.CookieName}=invalid-token";

        var result = await currentAccountService.GetCurrentAccountAsync(context);

        Assert.Null(result);
    }
}