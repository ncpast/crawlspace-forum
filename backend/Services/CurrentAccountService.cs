using Backend.Models;
using Microsoft.AspNetCore.Http;

namespace Backend.Services;

public class CurrentAccountService
{
    private readonly SessionService _sessionService;

    public CurrentAccountService(SessionService sessionService)
    {
        _sessionService = sessionService;
    }

    public async Task<Account?> GetCurrentAccountAsync(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(
            SessionCookieService.CookieName,
            out var token))
        {
            return null;
        }

        return await _sessionService.ValidateSessionAsync(token);
    }
}