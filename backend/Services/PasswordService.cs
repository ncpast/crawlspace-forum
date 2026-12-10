using Backend.Models;
using Microsoft.AspNetCore.Identity;

namespace Backend.Services;

public class PasswordService
{
    private readonly IPasswordHasher<Account> _passwordHasher;

    public PasswordService(IPasswordHasher<Account> passwordHasher)
    {
        _passwordHasher = passwordHasher;
    }

    public string HashPassword(Account account, string password)
    {
        return _passwordHasher.HashPassword(account, password);
    }

    public bool VerifyPassword(Account account, string password)
    {
        if (string.IsNullOrEmpty(account.PasswordHash))
            return false;

        var result = _passwordHasher.VerifyHashedPassword(
            account,
            account.PasswordHash,
            password
        );

        return result != PasswordVerificationResult.Failed;
    }
}