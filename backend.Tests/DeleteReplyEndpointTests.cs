using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Dtos;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

[Collection("Postgres")]
public class DeleteReplyEndpointTests
{
    private readonly PostgresFixture _pg;

    public DeleteReplyEndpointTests(PostgresFixture pg)
    {
        _pg = pg;
    }

    private static async Task<(PostResponse Post, ReplyResponse Reply)>
        CreateTestReplyAsync(HttpClient client)
    {
        var postResponse = await client.PostAsJsonAsync(
            "/boards/tech/posts",
            new CreatePostRequest(
                "Thread for deletion test",
                "Original post content",
                "Anonymous",
                "post-password"
            )
        );

        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);

        var post = await postResponse.Content
            .ReadFromJsonAsync<PostResponse>();

        Assert.NotNull(post);

        var replyResponse = await client.PostAsJsonAsync(
            $"/boards/tech/posts/{post.PublicId}/replies",
            new CreateReplyRequest(
                "Original reply content",
                "Anonymous",
                "reply-password"
            )
        );

        Assert.Equal(HttpStatusCode.Created, replyResponse.StatusCode);

        var reply = await replyResponse.Content
            .ReadFromJsonAsync<ReplyResponse>();

        Assert.NotNull(reply);

        return (post, reply);
    }

    [Fact]
    public async Task DeleteReply_CorrectPassword_SoftDeletesReply()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var (post, reply) = await CreateTestReplyAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/replies/{reply.Id}/delete",
            new DeleteContentRequest("reply-password")
        );

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Verify the database state.
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var storedReply = await db.Replies
            .SingleAsync(r => r.Id == reply.Id);

        Assert.NotNull(storedReply.DeletedAt);
        Assert.Equal(DeleteActor.Self, storedReply.DeletedBy);
        Assert.Equal("[ content deleted ]", storedReply.Content);

        // Verify that the thread still contains the reply.
        var thread = await client.GetFromJsonAsync<ThreadResponse>(
            $"/boards/tech/posts/{post.PublicId}"
        );

        Assert.NotNull(thread);

        var deletedReply = Assert.Single(
            thread.Replies,
            r => r.Id == reply.Id
        );

        Assert.Equal("[ content deleted ]", deletedReply.Content);
    }

    [Fact]
    public async Task DeleteReply_WrongPassword_Returns403()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var (post, reply) = await CreateTestReplyAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/replies/{reply.Id}/delete",
            new DeleteContentRequest("wrong-password")
        );

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        // Verify the reply remains unchanged.
        var thread = await client.GetFromJsonAsync<ThreadResponse>(
            $"/boards/tech/posts/{post.PublicId}"
        );

        Assert.NotNull(thread);

        var storedReply = Assert.Single(
            thread.Replies,
            r => r.Id == reply.Id
        );

        Assert.Equal("Original reply content", storedReply.Content);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task DeleteReply_MissingPassword_Returns400(
        string? password)
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var (_, reply) = await CreateTestReplyAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/replies/{reply.Id}/delete",
            new DeleteContentRequest(password)
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteReply_AlreadyDeleted_Returns404()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var (_, reply) = await CreateTestReplyAsync(client);

        var url = $"/replies/{reply.Id}/delete";
        var request = new DeleteContentRequest("reply-password");

        var firstResponse = await client.PostAsJsonAsync(url, request);

        Assert.Equal(HttpStatusCode.NoContent, firstResponse.StatusCode);

        var secondResponse = await client.PostAsJsonAsync(url, request);

        Assert.Equal(HttpStatusCode.NotFound, secondResponse.StatusCode);
    }

    [Fact]
    public async Task DeleteReply_LegacyReplyWithoutPassword_Returns403()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var (_, reply) = await CreateTestReplyAsync(client);

        // Simulate an older reply without a deletion password.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var storedReply = await db.Replies
                .SingleAsync(r => r.Id == reply.Id);

            storedReply.DeletePasswordHash = null;

            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync(
            $"/replies/{reply.Id}/delete",
            new DeleteContentRequest("reply-password")
        );

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}