using Microsoft.AspNetCore.Http;

namespace Backend.Services;

public class SessionCookieService
{
    public const string CookieName = "session";

    public void SetCookie(HttpContext context, string token)
    {
        context.Response.Cookies.Append(
            CookieName,
            token,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                Expires = DateTimeOffset.UtcNow.AddDays(_sessionLifetimeDays)
            }
        );
    }

    public void ClearCookie(HttpContext context)
    {
        context.Response.Cookies.Delete(
            CookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Path = "/"
            }
        );
    }

    private readonly int _sessionLifetimeDays;

    public SessionCookieService(IConfiguration configuration)
    {
        _sessionLifetimeDays = configuration.GetValue<int>(
            "Authentication:SessionLifetimeDays", 7);
    }
}