using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Dtos;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Backend.Tests;

[Collection("Postgres")]
public class LoginEndpointTests(PostgresFixture pg)
{
    private readonly PostgresFixture _pg = pg;

    private static async Task CreateTestAccountAsync(
        ForumTestFactory factory,
        string username = "Tester123",
        string password = "Password123!")
    {
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwords = scope.ServiceProvider.GetRequiredService<PasswordService>();

        var account = new Account
        {
            Username = username,
            NormalizedUsername = username.ToUpperInvariant()
        };

        account.PasswordHash = passwords.HashPassword(account, password);

        db.Accounts.Add(account);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Login_ValidCredentials_Returns200AndCreatesSession()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);

        await CreateTestAccountAsync(factory);

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });

        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("Tester123", "Password123!")
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<AuthResponse>();

        Assert.NotNull(result);
        Assert.Equal("Tester123", result.Username);
        Assert.Equal("User", result.Role);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var session = await db.Sessions.SingleAsync();
        var account = await db.Accounts.SingleAsync();

        Assert.Equal(account.Id, session.AccountId);

        Assert.True(
            response.Headers.TryGetValues("Set-Cookie", out var cookieHeaders)
        );

        var cookie = Assert.Single(cookieHeaders!);

        Assert.Contains("session=", cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_UsernameIsCaseInsensitive()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);

        await CreateTestAccountAsync(factory);

        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("tester123", "Password123!")
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_InvalidCredentials_ReturnSameGenericError()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);

        await CreateTestAccountAsync(factory);

        using var client = factory.CreateClient();

        var wrongPassword = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("Tester123", "WrongPassword!")
        );

        var unknownUser = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("Unknown123", "WrongPassword!")
        );

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);

        var wrongPasswordBody = await wrongPassword.Content.ReadAsStringAsync();
        var unknownUserBody = await unknownUser.Content.ReadAsStringAsync();

        Assert.Equal(wrongPasswordBody, unknownUserBody);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(db.Sessions);
    }

    [Fact]
    public async Task Login_DeletedAccount_Returns401()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);

        await CreateTestAccountAsync(factory);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var account = await db.Accounts.SingleAsync();

            account.DeletedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();
        }

        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("Tester123", "Password123!")
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("", "Password123!")]
    [InlineData("Tester123", "")]
    [InlineData(null, "Password123!")]
    [InlineData("Tester123", null)]
    public async Task Login_MissingCredentials_Returns400(
        string? username,
        string? password)
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(username, password)
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_TooLongPassword_Returns401()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);

        var config = factory.Services.GetRequiredService<IConfiguration>();
        var maxPasswordLen = config.GetValue<int>("SizeConstraints:Passwords:max", 128);
        var longPassword = new string('a', maxPasswordLen + 1);

        await CreateTestAccountAsync(factory, "Tester123", longPassword);

        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("Tester123", longPassword)
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(db.Sessions);
    }
}