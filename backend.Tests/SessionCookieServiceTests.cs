using Backend.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Backend.Tests;

public class SessionCookieServiceTests
{
    [Fact]
    public void SetCookie_UsesSecureSettings()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:SessionLifetimeDays"] = "7"
            })
            .Build();

        var service = new SessionCookieService(configuration);
        var context = new DefaultHttpContext();

        service.SetCookie(context, "test-token");

        var cookieHeader = context.Response.Headers.SetCookie.ToString();

        Assert.Contains("session=test-token", cookieHeader);
        Assert.Contains("httponly", cookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookieHeader, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ClearCookie_ExpiresSessionCookie()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:SessionLifetimeDays"] = "7"
            })
            .Build();

        var service = new SessionCookieService(configuration);
        var context = new DefaultHttpContext();

        service.ClearCookie(context);

        var cookieHeader = context.Response.Headers.SetCookie.ToString();

        Assert.Contains("session=", cookieHeader);
        Assert.Contains("expires=", cookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookieHeader, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SetCookie_UsesConfiguredLifetime()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:SessionLifetimeDays"] = "14"
            })
            .Build();

        var service = new SessionCookieService(configuration);
        var context = new DefaultHttpContext();

        var before = DateTimeOffset.UtcNow;

        service.SetCookie(context, "test-token");

        var after = DateTimeOffset.UtcNow;

        var cookieHeader = context.Response.Headers.SetCookie.ToString();

        Assert.True(
            Microsoft.Net.Http.Headers.SetCookieHeaderValue.TryParse(
                cookieHeader,
                out var parsedCookie));

        Assert.NotNull(parsedCookie);

        var expires = parsedCookie.Expires;

        Assert.NotNull(expires);

        Assert.InRange(
            expires.Value,
            before.AddDays(14).AddSeconds(-1),
            after.AddDays(14).AddSeconds(1)
        );
    }
    }