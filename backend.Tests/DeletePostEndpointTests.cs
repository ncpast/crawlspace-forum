using System.Net;
using System.Net.Http.Json;
using Backend.Dtos;
using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

[Collection("Postgres")]
public class DeletePostEndpointTests
{
    private readonly PostgresFixture _pg;

    public DeletePostEndpointTests(PostgresFixture pg)
    {
        _pg = pg;
    }

    [Fact]
    public async Task DeletePost_CorrectPassword_SoftDeletesPost()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        // Create a post
        var createResponse = await client.PostAsJsonAsync(
            "/boards/tech/posts",
            new CreatePostRequest(
                "Test Post",
                "Original content",
                "Anonymous",
                "secret123"
            )
        );

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content
            .ReadFromJsonAsync<PostResponse>();

        Assert.NotNull(created);

        // Delete the post
        var deleteResponse = await client.PostAsJsonAsync(
            $"/boards/tech/posts/{created.PublicId}/delete",
            new DeleteContentRequest("secret123")
        );

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // Verify database state
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var post = await db.Posts
            .SingleAsync(p => p.Id == created.Id);

        Assert.NotNull(post.DeletedAt);
        Assert.Equal(DeleteActor.Self, post.DeletedBy);
        Assert.Equal("[ content deleted ]", post.Title);
        Assert.Equal("[ content deleted ]", post.Content);

        // Verify that the post is still accessible
        var threadResponse = await client.GetAsync(
            $"/boards/tech/posts/{created.PublicId}"
        );

        Assert.Equal(HttpStatusCode.OK, threadResponse.StatusCode);

        var thread = await threadResponse.Content
            .ReadFromJsonAsync<ThreadResponse>();

        Assert.NotNull(thread);
        Assert.Equal("[ content deleted ]", thread.Title);
        Assert.Equal("[ content deleted ]", thread.Content);
    }

    [Fact]
    public async Task DeletePost_WrongPassword_Returns403()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync(
            "/boards/tech/posts",
            new CreatePostRequest(
                "Protected post",
                "Original content",
                "Anonymous",
                "correct-password"
            )
        );

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var post = await createResponse.Content
            .ReadFromJsonAsync<PostResponse>();

        Assert.NotNull(post);

        var deleteResponse = await client.PostAsJsonAsync(
            $"/boards/tech/posts/{post.PublicId}/delete",
            new DeleteContentRequest("wrong-password")
        );

        Assert.Equal(HttpStatusCode.Forbidden, deleteResponse.StatusCode);

        // Verify that the post was not deleted.
        var thread = await client.GetFromJsonAsync<ThreadResponse>(
            $"/boards/tech/posts/{post.PublicId}"
        );

        Assert.NotNull(thread);
        Assert.Equal("Protected post", thread.Title);
        Assert.Equal("Original content", thread.Content);
    }

    [Fact]
    public async Task DeletePost_AlreadyDeleted_Returns404()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync(
            "/boards/tech/posts",
            new CreatePostRequest(
                "Post to delete",
                "Content",
                "Anonymous",
                "secret123"
            )
        );

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var post = await createResponse.Content
            .ReadFromJsonAsync<PostResponse>();

        Assert.NotNull(post);

        var url = $"/boards/tech/posts/{post.PublicId}/delete";
        var request = new DeleteContentRequest("secret123");

        var firstDelete = await client.PostAsJsonAsync(url, request);

        Assert.Equal(HttpStatusCode.NoContent, firstDelete.StatusCode);

        var secondDelete = await client.PostAsJsonAsync(url, request);

        Assert.Equal(HttpStatusCode.NotFound, secondDelete.StatusCode);
    }

    [Fact]
    public async Task DeletePost_LegacyPostWithoutPassword_Returns403()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync(
            "/boards/tech/posts",
            new CreatePostRequest(
                "Legacy post",
                "Original content",
                "Anonymous",
                "secret123"
            )
        );

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var post = await createResponse.Content
            .ReadFromJsonAsync<PostResponse>();

        Assert.NotNull(post);

        // Simulate content created before deletion passwords existed.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var existingPost = await db.Posts
                .SingleAsync(p => p.Id == post.Id);

            existingPost.DeletePasswordHash = null;

            await db.SaveChangesAsync();
        }

        var deleteResponse = await client.PostAsJsonAsync(
            $"/boards/tech/posts/{post.PublicId}/delete",
            new DeleteContentRequest("secret123")
        );

        Assert.Equal(HttpStatusCode.Forbidden, deleteResponse.StatusCode);
    }
}