using System.Security.Cryptography;
using System.Text;
using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public class SessionService
{
    public static string GenerateToken()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(32);

        return Convert.ToHexString(bytes);
    }

    public static string HashToken(string token)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(token);
        byte[] hash = SHA256.HashData(bytes);

        return Convert.ToHexString(hash);
    }

    private readonly AppDbContext _db;
    private readonly int _sessionLifetimeDays;

    public SessionService(AppDbContext db, IConfiguration configuration)
    {
        _db = db;
        _sessionLifetimeDays = SessionSettings.GetLifetimeDays(configuration);
    }

    public async Task<string> CreateSessionAsync(long accountId)
    {
        var token = GenerateToken();
        var tokenHash = HashToken(token);

        var now = DateTime.UtcNow;

        var session = new Session
        {
            AccountId = accountId,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(_sessionLifetimeDays)
        };

        _db.Sessions.Add(session);
        await _db.SaveChangesAsync();

        return token;
    }

    public async Task<Account?> ValidateSessionAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var tokenHash = HashToken(token);

        var session = await _db.Sessions
            .AsNoTracking()
            .Include(s => s.Account)
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash);

        if (session is null)
            return null;

        if (session.ExpiresAt <= DateTime.UtcNow)
            return null;

        if (session.Account.DeletedAt is not null)
            return null;

        return session.Account;
    }

    public async Task<bool> RevokeSessionAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return false;

        var tokenHash = HashToken(token);

        var session = await _db.Sessions
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash);

        if (session is null)
            return false;

        _db.Sessions.Remove(session);
        await _db.SaveChangesAsync();

        return true;
    }
}