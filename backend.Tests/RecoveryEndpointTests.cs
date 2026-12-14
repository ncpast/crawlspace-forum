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
public class RecoveryEndpointTests(PostgresFixture pg)
{
    private readonly PostgresFixture _pg = pg;
    
    [Fact]
    public async Task Recover_ValidCode_ChangesPasswordAndRevokesSessions()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true
            });

        // Register account
        var signupResponse = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("RecoveryTester", "OldPassword123!")
        );

        Assert.Equal(HttpStatusCode.Created, signupResponse.StatusCode);

        var signup = await signupResponse.Content
            .ReadFromJsonAsync<SignupResponse>();

        Assert.NotNull(signup);

        var originalRecoveryCode = signup.RecoveryCode;

        // Create an additional session
        var loginResponse = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("RecoveryTester", "OldPassword123!")
        );

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            Assert.Equal(2, await db.Sessions.CountAsync());
        }

        // Recover account
        var recoveryResponse = await client.PostAsJsonAsync(
            "/auth/recover",
            new RecoverRequest(
                "RecoveryTester",
                originalRecoveryCode,
                "NewPassword123!"
            )
        );

        Assert.Equal(HttpStatusCode.OK, recoveryResponse.StatusCode);

        var recovery = await recoveryResponse.Content
            .ReadFromJsonAsync<RecoveryCodeResponse>();

        Assert.NotNull(recovery);

        Assert.False(string.IsNullOrWhiteSpace(recovery.RecoveryCode));
        Assert.NotEqual(originalRecoveryCode, recovery.RecoveryCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            Assert.Equal(0, await db.Sessions.CountAsync());
        }

        // Old password must fail
        var oldLogin = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("RecoveryTester", "OldPassword123!")
        );

        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        var newLogin = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("RecoveryTester", "NewPassword123!")
        );

        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task Recover_OldRecoveryCode_CannotBeReused()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var signupResponse = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("RecoveryTester", "Password123!")
        );

        Assert.Equal(HttpStatusCode.Created, signupResponse.StatusCode);

        var signup = await signupResponse.Content
            .ReadFromJsonAsync<SignupResponse>();

        Assert.NotNull(signup);

        var originalCode = signup.RecoveryCode;

        // First recovery succeeds
        var firstRecovery = await client.PostAsJsonAsync(
            "/auth/recover",
            new RecoverRequest(
                "RecoveryTester",
                originalCode,
                "NewPassword123!"
            )
        );

        Assert.Equal(HttpStatusCode.OK, firstRecovery.StatusCode);

        // Attempt to reuse the original recovery code
        var secondRecovery = await client.PostAsJsonAsync(
            "/auth/recover",
            new RecoverRequest(
                "RecoveryTester",
                originalCode,
                "AnotherPassword123!"
            )
        );

        Assert.Equal(HttpStatusCode.Unauthorized, secondRecovery.StatusCode);
    }

    [Fact]
    public async Task Recover_InvalidCredentials_ReturnSameGenericError()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var signupResponse = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest("RecoveryTester", "Password123!")
        );

        Assert.Equal(HttpStatusCode.Created, signupResponse.StatusCode);

        var wrongCode = await client.PostAsJsonAsync(
            "/auth/recover",
            new RecoverRequest(
                "RecoveryTester",
                "WrongRecoveryCode",
                "NewPassword123!"
            )
        );

        var unknownUser = await client.PostAsJsonAsync(
            "/auth/recover",
            new RecoverRequest(
                "UnknownUser",
                "WrongRecoveryCode",
                "NewPassword123!"
            )
        );

        Assert.Equal(HttpStatusCode.Unauthorized, wrongCode.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);

        var wrongCodeBody = await wrongCode.Content.ReadAsStringAsync();
        var unknownUserBody = await unknownUser.Content.ReadAsStringAsync();

        Assert.Equal(wrongCodeBody, unknownUserBody);
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("1234567")]
    [InlineData(null)]
    public async Task Recover_InvalidNewPassword_Returns400(
        string? newPassword)
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/recover",
            new RecoverRequest(
                "RecoveryTester",
                "SomeRecoveryCode",
                newPassword
            )
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Recover_TooLongNewPassword_Returns400()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var config = factory.Services.GetRequiredService<IConfiguration>();
        var maxPasswordLen = config.GetValue<int>("SizeConstraints:Passwords:max", 128);

        var response = await client.PostAsJsonAsync(
            "/auth/recover",
            new RecoverRequest(
                "RecoveryTester",
                "SomeRecoveryCode",
                new string('a', maxPasswordLen + 1)
            )
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}