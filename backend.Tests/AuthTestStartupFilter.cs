using Backend.Data;
using Backend.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class AuthTestStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(
        Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                if (context.Request.Path == "/__test/auth/login"
                    && HttpMethods.IsPost(context.Request.Method))
                {
                    var db = context.RequestServices
                        .GetRequiredService<AppDbContext>();

                    var sessions = context.RequestServices
                        .GetRequiredService<SessionService>();

                    var cookies = context.RequestServices
                        .GetRequiredService<SessionCookieService>();

                    var account = await db.Accounts
                        .SingleAsync(a => a.Username == "Tester");

                    var token = await sessions.CreateSessionAsync(account.Id);

                    cookies.SetCookie(context, token);

                    context.Response.StatusCode = 204;
                    return;
                }

                if (context.Request.Path == "/__test/auth/me"
                    && HttpMethods.IsGet(context.Request.Method))
                {
                    var currentAccount = context.RequestServices
                        .GetRequiredService<CurrentAccountService>();

                    var account = await currentAccount
                        .GetCurrentAccountAsync(context);

                    if (account is null)
                    {
                        context.Response.StatusCode = 401;
                        return;
                    }

                    await context.Response.WriteAsJsonAsync(new
                    {
                        account.Id,
                        account.Username
                    });

                    return;
                }

                if (context.Request.Path == "/__test/auth/logout"
                    && HttpMethods.IsPost(context.Request.Method))
                {
                    var sessions = context.RequestServices
                        .GetRequiredService<SessionService>();

                    var cookies = context.RequestServices
                        .GetRequiredService<SessionCookieService>();

                    if (context.Request.Cookies.TryGetValue(
                        SessionCookieService.CookieName,
                        out var token))
                    {
                        await sessions.RevokeSessionAsync(token);
                    }

                    cookies.ClearCookie(context);

                    context.Response.StatusCode = 204;
                    return;
                }

                await nextMiddleware();
            });

            next(app);
        };
    }
}