using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace Backend.Tests;

public class PasswordServiceTests
{

    [Fact]
    public void HashPassword_ReturnsHashInsteadOfPlaintext()
    {
        var hasher = new PasswordHasher<Account>();
        var service = new PasswordService(hasher);

        var account = new Account { Username = "Tester" };
        var password = "TestPassword123!";

        var hash = service.HashPassword(account, password);

        Assert.NotNull(hash);
        Assert.NotEqual(password, hash);
    }

    [Fact]
    public void VerifyPassword_CorrectPassword_ReturnsTrue()
    {
        var service = new PasswordService(new PasswordHasher<Account>());

        var account = new Account { Username = "Tester" };
        var password = "TestPassword123!";

        account.PasswordHash = service.HashPassword(account, password);

        var result = service.VerifyPassword(account, password);

        Assert.True(result);
    }

    [Fact]
    public void VerifyPassword_IncorrectPassword_ReturnsFalse()
    {
        var service = new PasswordService(new PasswordHasher<Account>());

        var account = new Account { Username = "Tester" };

        account.PasswordHash = service.HashPassword(
            account,
            "CorrectPassword123!"
        );

        var result = service.VerifyPassword(
            account,
            "WrongPassword123!"
        );

        Assert.False(result);
    }

    [Fact]
    public void VerifyPassword_NoStoredHash_ReturnsFalse()
    {
        var service = new PasswordService(new PasswordHasher<Account>());

        var account = new Account
        {
            Username = "Tester",
            PasswordHash = null
        };

        var result = service.VerifyPassword(account, "AnyPassword123!");

        Assert.False(result);
    }

    [Fact]
    public void VerifyPassword_MalformedHash_ReturnsFalse()
    {
        var service = new PasswordService(new PasswordHasher<Account>());

        var account = new Account
        {
            Username = "Tester",
            PasswordHash = "not-a-valid-base64-hash!!!"
        };

        var result = service.VerifyPassword(
            account,
            "TestPassword123!"
        );

        Assert.False(result);
    }
}