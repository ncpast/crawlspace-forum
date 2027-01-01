using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Backend.Extensions;

public static class RateLimitingExtensions
{
    private static void AddIpPolicy(
    RateLimiterOptions options,
    string policyName,
    int permitLimit,
    TimeSpan window)
    {
        options.AddPolicy(policyName, context =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = window,
                    QueueLimit = 0,
                    AutoReplenishment = true
                }
            )
        );
    }

    public static IServiceCollection AddForumRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            AddIpPolicy(
                options,
                "create-post",
                configuration.GetValue<int?>("RateLimiting:CreatePostLimit") ?? 3,
                TimeSpan.FromMinutes(1)
            );

            AddIpPolicy(
                options,
                "create-reply",
                configuration.GetValue<int?>("RateLimiting:CreateReplyLimit") ?? 10,
                TimeSpan.FromMinutes(1)
            );

            AddIpPolicy(
                options,
                "read",
                configuration.GetValue<int?>("RateLimiting:ReadLimit") ?? 120,
                TimeSpan.FromMinutes(1)
            );

            AddIpPolicy(
                options,
                "signup",
                configuration.GetValue<int?>("RateLimiting:SignupLimit") ?? 3,
                TimeSpan.FromHours(1)
            );

            AddIpPolicy(
                options,
                "login",
                configuration.GetValue<int?>("RateLimiting:LoginLimit") ?? 10,
                TimeSpan.FromMinutes(1)
            );

            AddIpPolicy(
                options,
                "recover",
                configuration.GetValue<int?>("RateLimiting:RecoverLimit") ?? 5,
                TimeSpan.FromHours(1)
            );

            AddIpPolicy(
                options,
                "create-report",
                configuration.GetValue<int?>("RateLimiting:CreateReportLimit") ?? 5,
                TimeSpan.FromMinutes(10)
            );
        });

        return services;
    }
}

