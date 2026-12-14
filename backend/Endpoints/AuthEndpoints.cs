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
        var minPasswordLen = app.Configuration.GetValue<int>("SizeConstraints:Passwords:min");
        var maxPasswordLen = app.Configuration.GetValue<int>("SizeConstraints:Passwords:max");
        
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
            request.Password.Length < minPasswordLen)
        {
            return Results.BadRequest(new
            {
                message = "Password must contain at least " + minPasswordLen + " characters."
            });
        }

        if (request.Password.Length > maxPasswordLen)
        {
            return Results.BadRequest(new
            {
                message = "Password must contain at most " + maxPasswordLen + " characters."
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
    }).RequireRateLimiting("signup");

    app.MapPost("/auth/login", async (
        LoginRequest request,
        AppDbContext db,
        PasswordService passwords,
        SessionService sessions,
        SessionCookieService cookies,
        HttpContext context) =>
    {
        // Check that credentials were provided
        if (string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrEmpty(request.Password))
        {
            return Results.BadRequest(new
            {
                message = "Username and password are required."
            });
        }

        // Omitting min check since users who signed up with an 8 character password
        // will not be able to log in if the constraint changes 

        if (request.Password.Length > maxPasswordLen)
        {
            return Results.Json(new
            {
                message = "Invalid username or password."
            }, statusCode: StatusCodes.Status401Unauthorized);
        }

        var normalizedUsername = request.Username.ToUpperInvariant();

        var account = await db.Accounts
            .FirstOrDefaultAsync(a =>
                a.NormalizedUsername == normalizedUsername);

        // Reject unknown or deleted accounts
        if (account is null || account.DeletedAt is not null)
        {
            return Results.Json(
                new { message = "Invalid username or password." },
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        if (!passwords.VerifyPassword(account, request.Password))
        {
            return Results.Json(
                new { message = "Invalid username or password." },
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        var token = await sessions.CreateSessionAsync(account.Id);

        cookies.SetCookie(context, token);

        return Results.Ok(new AuthResponse(
            account.Username,
            account.Role.ToString()
        ));
    }).RequireRateLimiting("login");

    app.MapPost("/auth/logout", async (
        HttpContext context,
        SessionService sessions,
        SessionCookieService cookies) =>
    {
        if (context.Request.Cookies.TryGetValue(
            SessionCookieService.CookieName,
            out var token))
        {
            await sessions.RevokeSessionAsync(token);
        }

        cookies.ClearCookie(context);

        return Results.NoContent();
    });

    app.MapPost("/auth/recover", async (
        RecoverRequest request,
        AppDbContext db,
        PasswordService passwords,
        CancellationToken cancellationToken) =>
    {
        // Validate the new password.
        if (string.IsNullOrEmpty(request.NewPassword) ||
            request.NewPassword.Length < minPasswordLen)
        {
            return Results.BadRequest(new
            {
                message = "New password must contain at least " + minPasswordLen + " characters."
            });
        }
        
        if (request.NewPassword.Length > maxPasswordLen)
        {
            return Results.BadRequest(new
            {
                message = "New password must contain at most " + maxPasswordLen + " characters."
            });
        }

        IResult InvalidRecovery() => Results.Json(
            new { message = "Invalid recovery credentials." },
            statusCode: StatusCodes.Status401Unauthorized
        );

        if (string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrWhiteSpace(request.RecoveryCode))
        {
            return InvalidRecovery();
        }

        var normalizedUsername = request.Username.ToUpperInvariant();

        var account = await db.Accounts.FirstOrDefaultAsync(
            a => a.NormalizedUsername == normalizedUsername,
            cancellationToken
        );

        // Reject unknown or deleted accounts.
        if (account is null || account.DeletedAt is not null)
        {
            return InvalidRecovery();
        }

        if (!passwords.VerifyRecoveryCode(account, request.RecoveryCode))
        {
            return InvalidRecovery();
        }

        account.PasswordHash = passwords.HashPassword(
            account,
            request.NewPassword
        );

        // Rotate the recovery code.
        var newRecoveryCode = passwords.GenerateRecoveryCode();

        account.RecoveryCodeHash = passwords.HashRecoveryCode(
            account,
            newRecoveryCode
        );

        // Revoke all sessions belonging to this account.
        var existingSessions = await db.Sessions
            .Where(s => s.AccountId == account.Id)
            .ToListAsync(cancellationToken);

        db.Sessions.RemoveRange(existingSessions);

        await db.SaveChangesAsync(cancellationToken);
        
        return Results.Ok(new RecoveryCodeResponse(newRecoveryCode));
    }).RequireRateLimiting("recover");

    }

    private static bool IsValidUsername(string? username)
    {
        return username is not null &&
            Regex.IsMatch(username, @"^[a-zA-Z0-9_]{3,30}$");
    }
}