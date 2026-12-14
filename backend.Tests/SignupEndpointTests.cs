using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Dtos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Backend.Tests;

[Collection("Postgres")]
public class SignupEndpointTests(PostgresFixture pg)
{
    private readonly PostgresFixture _pg = pg;
    
    [Fact]
    public async Task Signup_ValidInput_CreatesAccountAndSession()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });

        var response = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("Tester123", "Password123!")
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content
            .ReadFromJsonAsync<SignupResponse>();

        Assert.NotNull(result);
        Assert.Equal("Tester123", result.Username);
        Assert.Equal("User", result.Role);
        Assert.False(string.IsNullOrWhiteSpace(result.RecoveryCode));

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var account = await db.Accounts.SingleAsync();

        Assert.Equal("Tester123", account.Username);
        Assert.Equal("TESTER123", account.NormalizedUsername);

        Assert.NotEqual("Password123!", account.PasswordHash);
        Assert.NotEqual(result.RecoveryCode, account.RecoveryCodeHash);

        Assert.False(string.IsNullOrWhiteSpace(account.PasswordHash));
        Assert.False(string.IsNullOrWhiteSpace(account.RecoveryCodeHash));

        var session = await db.Sessions.SingleAsync();

        Assert.Equal(account.Id, session.AccountId);

        Assert.True(
            response.Headers.TryGetValues("Set-Cookie", out var cookies)
        );

        var cookieHeader = Assert.Single(cookies!);

        Assert.Contains("session=", cookieHeader);
        Assert.Contains("httponly", cookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookieHeader, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("user-name")]
    [InlineData("user name")]
    [InlineData("user!")]
    [InlineData("")]
    public async Task Signup_InvalidUsername_Returns400(string username)
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest(username, "Password123!")
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Signup_ShortPassword_Returns400()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("Tester123", "short")
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Signup_TooLongPassword_Returns400()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var config = factory.Services.GetRequiredService<IConfiguration>();
        var maxPasswordLen = config.GetValue<int>("SizeConstraints:Passwords:max", 128);

        var response = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("Tester123", new string('a', maxPasswordLen + 1))
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }


    [Fact]
    public async Task Password_Boundary()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();
        
        var config = factory.Services.GetRequiredService<IConfiguration>();
        var maxPasswordLen = config.GetValue<int>("SizeConstraints:Passwords:max", 128);

        var response = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("Tester123", new string('a', maxPasswordLen))
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Signup_DuplicateUsername_Returns409()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });

        var firstResponse = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("Tester123", "Password123!")
        );

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var secondResponse = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("tester123", "AnotherPassword123!")
        );

        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Accounts.CountAsync());
    }
}