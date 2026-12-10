using Backend.Models;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;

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
        if (string.IsNullOrWhiteSpace(account.PasswordHash))
            return false;

        try
        {
            var result = _passwordHasher.VerifyHashedPassword(
                account,
                account.PasswordHash,
                password
            );

            return result != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public string GenerateRecoveryCode()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(32);

        return Convert.ToHexString(bytes);
    }

    public string HashRecoveryCode(Account account, string recoveryCode)
    {
        return _passwordHasher.HashPassword(account, recoveryCode);
    }

    public bool VerifyRecoveryCode(Account account, string recoveryCode)
    {
        if (string.IsNullOrWhiteSpace(account.RecoveryCodeHash))
            return false;

        try
        {
            var result = _passwordHasher.VerifyHashedPassword(
                account,
                account.RecoveryCodeHash,
                recoveryCode
            );

            return result != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}