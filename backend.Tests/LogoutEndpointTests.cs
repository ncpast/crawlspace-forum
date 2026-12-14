using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Dtos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

[Collection("Postgres")]
public class LogoutEndpointTests(PostgresFixture pg)
{
    private readonly PostgresFixture _pg = pg;
    
    [Fact]
    public async Task Logout_ValidSession_RevokesSession()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true
            });

        var signup = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("LogoutTester", "Password123!")
        );

        Assert.Equal(HttpStatusCode.Created, signup.StatusCode);

        // Verify that the session works
        var beforeLogout = await client.GetAsync("/auth/me");

        Assert.Equal(HttpStatusCode.OK, beforeLogout.StatusCode);

        var logout = await client.PostAsync("/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        // The account should no longer be authenticated
        var afterLogout = await client.GetAsync("/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(0, await db.Sessions.CountAsync());
    }

    [Fact]
    public async Task Logout_WithoutSession_Returns204()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}