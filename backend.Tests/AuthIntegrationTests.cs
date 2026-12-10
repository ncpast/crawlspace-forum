using System.Net;
using System.Net.Http.Json;
using Backend.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Backend.Data;

namespace Backend.Tests;

public class AuthIntegrationTests
{
    [Fact]
    public async Task SessionCookie_AuthenticatesSubsequentRequest()
    {
        using var baseFactory = new ForumTestFactory();

        using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddTransient<IStartupFilter, AuthTestStartupFilter>();
            });
        });

        // Seed the database used by this test application
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            db.Accounts.Add(new Account
            {
                Username = "Tester",
                NormalizedUsername = "TESTER"
            });

            await db.SaveChangesAsync();
        }

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true
            });

        // Before login, the request should be unauthenticated
        var beforeLogin = await client.GetAsync("/__test/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            beforeLogin.StatusCode
        );

        // Create a session and issue a cookie
        var loginResponse = await client.PostAsync(
            "/__test/auth/login",
            null
        );

        Assert.Equal(
            HttpStatusCode.NoContent,
            loginResponse.StatusCode
        );

        // The browser sends the cookie with the next request
        var afterLogin = await client.GetAsync("/__test/auth/me");

        Assert.Equal(
            HttpStatusCode.OK,
            afterLogin.StatusCode
        );

        var account = await afterLogin.Content
            .ReadFromJsonAsync<Account>();

        Assert.NotNull(account);
        Assert.Equal("Tester", account.Username);

        // Save the session cookie so we can test the old token later.
        var cookieHeader = loginResponse.Headers
            .GetValues("Set-Cookie")
            .Single();

        var oldSessionCookie = cookieHeader.Split(';')[0];

        // Logout
        var logoutResponse = await client.PostAsync(
            "/__test/auth/logout",
            null
        );

        Assert.Equal(
            HttpStatusCode.NoContent,
            logoutResponse.StatusCode
        );

        // The browser should no longer be authenticated.
        var afterLogout = await client.GetAsync("/__test/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            afterLogout.StatusCode
        );

    // Create a separate client without automatic cookie handling.
    using var attackerClient = factory.CreateClient(
        new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });

    // Attempt to reuse the previously valid session token.
    using var request = new HttpRequestMessage(
        HttpMethod.Get,
        "/__test/auth/me"
    );

    request.Headers.Add("Cookie", oldSessionCookie);

    using var response = await attackerClient.SendAsync(request);

    Assert.Equal(
        HttpStatusCode.Unauthorized,
        response.StatusCode
    );

    var logoutCookieHeader = logoutResponse.Headers
        .GetValues("Set-Cookie")
        .Single();

    Assert.Contains("session=", logoutCookieHeader);
    Assert.Contains(
        "expires=",
        logoutCookieHeader,
        StringComparison.OrdinalIgnoreCase
    );
    }
}