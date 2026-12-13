using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Backend.Tests;

[Collection("Postgres")]
public class PostReplyNumberTests(PostgresFixture pg)
{
    private readonly PostgresFixture _pg = pg;

    [Fact]
    public async Task PostsAndRepliesShareOneNumberSequence()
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

        var newPost = new Models.Post()
        {
            BoardId  = 1,
            PublicId = "first",
            Title    = "do you know who else shares the same number sequence",
            Content  = "my mom"
        };

        db.Posts.Add(newPost);
        await db.SaveChangesAsync();

        var newReply = new Models.Reply()
        {
            PostId      = newPost.Id,
            Content = "oh no bro"
        };

        db.Replies.Add(newReply);
        await db.SaveChangesAsync();

        var newerPost = new Models.Post()
        {
            BoardId  = 1,
            PublicId = "second",
            Title    = "SECOND POST",
            Content  = "YES I WRITE THESE BY HAND"
        };

        db.Posts.Add(newerPost);
        await db.SaveChangesAsync();

        long[] arrayOfIds = [newPost.Id, newReply.Id, newerPost.Id];
        Assert.Distinct(arrayOfIds);
    }
}