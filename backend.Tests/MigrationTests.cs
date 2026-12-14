using Backend.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Backend.Tests;

[Collection("Postgres")]
public class MigrationTests
{
    private readonly PostgresFixture _pg;

    public MigrationTests(PostgresFixture pg)
    {
        _pg = pg;
    }

    [Fact]
    public async Task AllMigrationsApplyToEmptyDB()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(_pg.ConnectionString)
        {
            Database = "test_" + Guid.NewGuid().ToString("N")
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        using var db = new AppDbContext(options);

        await db.Database.MigrateAsync();

        var pendingMigrations = await db.Database.GetPendingMigrationsAsync();
        Assert.Empty(pendingMigrations);
    }
}