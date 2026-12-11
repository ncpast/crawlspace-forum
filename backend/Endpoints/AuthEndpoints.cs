using Backend.Data;
using Backend.Dtos;
using Backend.Models;
using Backend.Services;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace Backend.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/auth/signup", async (
        SignupRequest request,
        AppDbContext db,
        PasswordService passwords,
        SessionService sessions,
        SessionCookieService cookies,
        HttpContext context) =>
    {
        // Validate
        if (!IsValidUsername(request.Username))
        {
            return Results.BadRequest(new
            {
                message = "Username must be 3-30 characters and contain only letters, digits or underscores."
            });
        }

        if (string.IsNullOrEmpty(request.Password) ||
            request.Password.Length < 8)
        {
            return Results.BadRequest(new
            {
                message = "Password must contain at least 8 characters."
            });
        }

        var username = request.Username!;
        var normalizedUsername = username.ToUpperInvariant();

        // Check username availability
        var usernameExists = await db.Accounts
            .AnyAsync(a => a.NormalizedUsername == normalizedUsername);

        if (usernameExists)
        {
            return Results.Conflict(new
            {
                message = "Username is already taken."
            });
        }

        var account = new Account
        {
            Username = username,
            NormalizedUsername = normalizedUsername,
            Role = Role.User,
            CreatedAt = DateTime.UtcNow
        };

        // Hash password
        account.PasswordHash = passwords.HashPassword(
            account,
            request.Password
        );

        // Generate and hash recovery code
        var recoveryCode = passwords.GenerateRecoveryCode();

        account.RecoveryCodeHash = passwords.HashRecoveryCode(
            account,
            recoveryCode
        );

        db.Accounts.Add(account);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is Npgsql.PostgresException pg &&
            pg.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation &&
            pg.ConstraintName == "IX_Accounts_NormalizedUsername")
        {
            return Results.Conflict(new
            {
                message = "Username is already taken."
            });
        }

        var token = await sessions.CreateSessionAsync(account.Id);

        cookies.SetCookie(context, token);

        return Results.Created("/auth/me", new SignupResponse(
            account.Username,
            account.Role.ToString(),
            recoveryCode
        ));
    });
    }

    private static bool IsValidUsername(string? username)
    {
        return username is not null &&
            Regex.IsMatch(username, @"^[a-zA-Z0-9_]{3,30}$");
    }
}