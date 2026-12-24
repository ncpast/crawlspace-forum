using Backend.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Backend.Tests;

public class ForumTestFactory : WebApplicationFactory<Program>
{
    private readonly bool _useRealRateLimits;
    private readonly string _connectionString;

    public ForumTestFactory(string connectionString)
        : this(connectionString, useRealRateLimits: false) { }

    internal ForumTestFactory(string connectionString, bool useRealRateLimits)
    {
        _useRealRateLimits = useRealRateLimits;
        // a fresh, empty database per factory, inside the shared container
        _connectionString = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Database = "test_" + Guid.NewGuid().ToString("N"),
            Pooling = false
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", _connectionString);

        if (!_useRealRateLimits)
        {
            builder.ConfigureAppConfiguration((context, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RateLimiting:CreatePostLimit"] = "10000",
                    ["RateLimiting:CreateReplyLimit"] = "10000",
                    ["RateLimiting:ReadLimit"] = "10000",
                    ["RateLimiting:LoginLimit"] = "10000",
                    ["RateLimiting:SignupLimit"] = "10000",
                    ["RateLimiting:RecoverLimit"] = "10000",
                    ["RateLimiting:DelPostLimit"] = "10000",
                });
            });
        }
    }

    public void Seed(Action<AppDbContext> seedAction)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        seedAction(db);
        db.SaveChanges();
    }
}