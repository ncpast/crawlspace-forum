using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Data;
using Backend.Dtos;
using Backend.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Backend.Tests;

[Collection("Postgres")]
public class ModerationEndpointsTests(PostgresFixture pg)
{
    private readonly PostgresFixture _pg = pg;

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });

    private static async Task SignupAndSetRoleAsync(
        ForumTestFactory factory,
        HttpClient client,
        string username,
        string password,
        Role role = Role.User)
    {
        var signup = await client.PostAsJsonAsync(
            "/auth/signup",
            new SignupRequest(username, password));

        Assert.Equal(HttpStatusCode.Created, signup.StatusCode);

        if (role != Role.User)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var normalized = username.ToUpperInvariant();
            var account = await db.Accounts.SingleAsync(a => a.NormalizedUsername == normalized);
            account.Role = role;
            await db.SaveChangesAsync();
        }
    }

    private static async Task<HttpClient> CreateLoggedInClientAsync(
        ForumTestFactory factory,
        string username,
        string password,
        Role role = Role.User)
    {
        var client = CreateClient(factory);
        await SignupAndSetRoleAsync(factory, client, username, password, role);
        return client;
    }

    private static async Task<PostResponse> CreatePostAsync(
        HttpClient client,
        string board = "tech",
        string title = "Sample Thread",
        string content = "Thread content",
        string? author = "Poster")
    {
        var response = await client.PostAsJsonAsync(
            $"/boards/{board}/posts",
            new CreatePostRequest(title, content, author, "delete-password"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var post = await response.Content.ReadFromJsonAsync<PostResponse>();
        Assert.NotNull(post);
        return post;
    }

    private static async Task<ReplyResponse> CreateReplyAsync(
        HttpClient client,
        string publicId,
        string board = "tech",
        string content = "Sample reply",
        string? author = "Replier")
    {
        var response = await client.PostAsJsonAsync(
            $"/boards/{board}/posts/{publicId}/replies",
            new CreateReplyRequest(content, author, "delete-password"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reply = await response.Content.ReadFromJsonAsync<ReplyResponse>();
        Assert.NotNull(reply);
        return reply;
    }

    [Fact]
    public async Task AdminSeed_FromConfig_CreatesAdminWhoCanLogin()
    {
        using var baseFactory = new ForumTestFactory(_pg.ConnectionString);
        using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ADMIN_USERNAME", "RootAdmin");
            builder.UseSetting("ADMIN_PASSWORD", "StrongPass123!");
        });

        using var client = CreateClient(factory);

        var loginResponse = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("rootadmin", "StrongPass123!"));

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        Assert.Equal("RootAdmin", auth.Username);
        Assert.Equal("Admin", auth.Role);
    }

    [Fact]
    public async Task AdminSeed_OnRestart_UpdatesPasswordWithoutDuplicating()
    {
        var sharedConnectionString = new NpgsqlConnectionStringBuilder(_pg.ConnectionString)
        {
            Database = "test_" + Guid.NewGuid().ToString("N")
        }.ConnectionString;

        using (var baseFactory1 = new ForumTestFactory(_pg.ConnectionString))
        using (var factory1 = baseFactory1.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Default", sharedConnectionString);
            builder.UseSetting("ADMIN_USERNAME", "RootAdmin");
            builder.UseSetting("ADMIN_PASSWORD", "InitialPass123!");
        }))
        {
            using var client1 = CreateClient(factory1);
            var res = await client1.PostAsJsonAsync(
                "/auth/login",
                new LoginRequest("RootAdmin", "InitialPass123!"));
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        }

        using (var baseFactory2 = new ForumTestFactory(_pg.ConnectionString))
        using (var factory2 = baseFactory2.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Default", sharedConnectionString);
            builder.UseSetting("ADMIN_USERNAME", "RootAdmin");
            builder.UseSetting("ADMIN_PASSWORD", "UpdatedPass456!");
        }))
        {
            using var client2 = CreateClient(factory2);

            var oldLogin = await client2.PostAsJsonAsync(
                "/auth/login",
                new LoginRequest("RootAdmin", "InitialPass123!"));
            Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

            var newLogin = await client2.PostAsJsonAsync(
                "/auth/login",
                new LoginRequest("RootAdmin", "UpdatedPass456!"));
            Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);

            using var scope = factory2.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.Accounts.CountAsync());
        }
    }

    [Fact]
    public async Task ModAndAdminEndpoints_Unauthenticated_Return401()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = CreateClient(factory);

        var deletePostWithBody = await client.PostAsJsonAsync(
            "/mod/posts/1/delete",
            new ModDeleteRequest("spam"));
        var deletePostNoBody = await client.PostAsync("/mod/posts/1/delete", null);
        var deleteReply = await client.PostAsJsonAsync(
            "/mod/replies/1/delete",
            new ModDeleteRequest("spam"));
        var modLog = await client.GetAsync("/mod/log");
        var updateRole = await client.PutAsJsonAsync(
            "/admin/accounts/someone/role",
            new UpdateRoleRequest("Mod"));

        Assert.Equal(HttpStatusCode.Unauthorized, deletePostWithBody.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deletePostNoBody.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deleteReply.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, modLog.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, updateRole.StatusCode);
    }

    [Fact]
    public async Task ModAndAdminEndpoints_RegularUser_Return403()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var userClient = await CreateLoggedInClientAsync(factory, "RegularUser", "Password123!", Role.User);

        var deletePost = await userClient.PostAsJsonAsync(
            "/mod/posts/1/delete",
            new ModDeleteRequest("spam"));
        var deleteReply = await userClient.PostAsJsonAsync(
            "/mod/replies/1/delete",
            new ModDeleteRequest("spam"));
        var modLog = await userClient.GetAsync("/mod/log");
        var updateRole = await userClient.PutAsJsonAsync(
            "/admin/accounts/RegularUser/role",
            new UpdateRoleRequest("Mod"));

        Assert.Equal(HttpStatusCode.Forbidden, deletePost.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deleteReply.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, modLog.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, updateRole.StatusCode);
    }

    [Fact]
    public async Task UpdateRole_ModUser_Returns403()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModUser", "Password123!", Role.Mod);

        var response = await modClient.PutAsJsonAsync(
            "/admin/accounts/ModUser/role",
            new UpdateRoleRequest("Admin"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ModDeletePost_SoftDeletesPost_ShowsDeletedText_AndLogsAction()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModAlice", "Password123!", Role.Mod);

        var post = await CreatePostAsync(anonClient, title: "To Delete", content: "Bye");

        var deleteRes = await modClient.PostAsJsonAsync(
            $"/mod/posts/{post.Id}/delete",
            new ModDeleteRequest("  spam content  "));

        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        // Still in the board list and thread GET, with the text replaced
        var boardPosts = await anonClient.GetFromJsonAsync<List<PostResponse>>("/boards/tech/posts");
        Assert.NotNull(boardPosts);
        var summary = Assert.Single(boardPosts, p => p.Id == post.Id);
        Assert.Equal("[ content deleted ]", summary.Title);
        Assert.Equal("[ content deleted ]", summary.Content);

        var thread = await anonClient.GetFromJsonAsync<ThreadResponse>($"/boards/tech/posts/{post.PublicId}");
        Assert.NotNull(thread);
        Assert.Equal("[ content deleted ]", thread.Title);
        Assert.Equal("[ content deleted ]", thread.Content);

        // A deleted thread takes no new replies
        var replyRes = await anonClient.PostAsJsonAsync(
            $"/boards/tech/posts/{post.PublicId}/replies",
            new CreateReplyRequest("Too late", "Anon", "delete-password"));
        Assert.Equal(HttpStatusCode.NotFound, replyRes.StatusCode);

        // Verified in DB
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var dbPost = await db.Posts.SingleAsync(p => p.Id == post.Id);
        Assert.NotNull(dbPost.DeletedAt);
        Assert.Equal(DeleteActor.Mod, dbPost.DeletedBy);
        Assert.Equal("[ content deleted ]", dbPost.Title);
        Assert.Equal("[ content deleted ]", dbPost.Content);

        var modAccount = await db.Accounts.SingleAsync(a => a.NormalizedUsername == "MODALICE");
        var log = await db.ModerationLogs.SingleAsync();
        Assert.Equal(modAccount.Id, log.ModeratorId);
        Assert.Equal(ModerationAction.DeletePost, log.Action);
        Assert.Equal(post.Id, log.PostId);
        Assert.Null(log.ReplyId);
        Assert.Null(log.TargetAccountId);
        Assert.Equal("spam content", log.Reason);
    }

    [Fact]
    public async Task AdminDeletePost_Succeeds_AndLogsAction()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var adminClient = await CreateLoggedInClientAsync(factory, "AdminBob", "Password123!", Role.Admin);

        var post = await CreatePostAsync(anonClient, title: "Admin Target", content: "Remove me");

        var deleteRes = await adminClient.PostAsJsonAsync(
            $"/mod/posts/{post.Id}/delete",
            new ModDeleteRequest("rule violation"));

        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var dbPost = await db.Posts.SingleAsync(p => p.Id == post.Id);
        Assert.NotNull(dbPost.DeletedAt);
        Assert.Equal(DeleteActor.Mod, dbPost.DeletedBy);

        var log = await db.ModerationLogs.SingleAsync();
        Assert.Equal(ModerationAction.DeletePost, log.Action);
        Assert.Equal(post.Id, log.PostId);
        Assert.Equal("rule violation", log.Reason);
    }

    [Fact]
    public async Task ModDeleteReply_SoftDeletesReply_ShowsDeletedText_AndLogsAction()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModCarol", "Password123!", Role.Mod);

        var post = await CreatePostAsync(anonClient, title: "Thread With Bad Reply", content: "OP");
        var reply = await CreateReplyAsync(anonClient, post.PublicId, content: "Bad reply");

        var deleteRes = await modClient.PostAsJsonAsync(
            $"/mod/replies/{reply.Id}/delete",
            new ModDeleteRequest("off-topic spam"));

        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        // Reply is still in the thread and the reply count, with the text replaced
        var thread = await anonClient.GetFromJsonAsync<ThreadResponse>($"/boards/tech/posts/{post.PublicId}");
        Assert.NotNull(thread);
        var threadReply = Assert.Single(thread.Replies);
        Assert.Equal(reply.Id, threadReply.Id);
        Assert.Equal("[ content deleted ]", threadReply.Content);

        var boardPosts = await anonClient.GetFromJsonAsync<List<PostResponse>>("/boards/tech/posts");
        Assert.NotNull(boardPosts);
        var summary = Assert.Single(boardPosts, p => p.Id == post.Id);
        Assert.Equal(1, summary.ReplyCount);

        // Verified in DB
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var dbReply = await db.Replies.SingleAsync(r => r.Id == reply.Id);
        Assert.NotNull(dbReply.DeletedAt);
        Assert.Equal(DeleteActor.Mod, dbReply.DeletedBy);
        Assert.Equal("[ content deleted ]", dbReply.Content);

        var modAccount = await db.Accounts.SingleAsync(a => a.NormalizedUsername == "MODCAROL");
        var log = await db.ModerationLogs.SingleAsync();
        Assert.Equal(modAccount.Id, log.ModeratorId);
        Assert.Equal(ModerationAction.DeleteReply, log.Action);
        Assert.Null(log.PostId);
        Assert.Equal(reply.Id, log.ReplyId);
        Assert.Null(log.TargetAccountId);
        Assert.Equal("off-topic spam", log.Reason);
    }

    [Fact]
    public async Task ModDelete_UnknownOrAlreadyDeleted_Returns404And409_WithoutExtraLogs()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModDave", "Password123!", Role.Mod);

        var unknownPost = await modClient.PostAsJsonAsync("/mod/posts/999999/delete", new ModDeleteRequest("missing"));
        var unknownReply = await modClient.PostAsJsonAsync("/mod/replies/999999/delete", new ModDeleteRequest("missing"));
        Assert.Equal(HttpStatusCode.NotFound, unknownPost.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownReply.StatusCode);

        var post = await CreatePostAsync(anonClient, title: "Double Delete", content: "Body");
        var reply = await CreateReplyAsync(anonClient, post.PublicId, content: "Reply body");

        Assert.Equal(HttpStatusCode.NoContent, (await modClient.PostAsJsonAsync($"/mod/replies/{reply.Id}/delete", new ModDeleteRequest("first"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await modClient.PostAsJsonAsync($"/mod/replies/{reply.Id}/delete", new ModDeleteRequest("second"))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await modClient.PostAsJsonAsync($"/mod/posts/{post.Id}/delete", new ModDeleteRequest("first"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await modClient.PostAsJsonAsync($"/mod/posts/{post.Id}/delete", new ModDeleteRequest("second"))).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await db.ModerationLogs.CountAsync());
    }

    [Fact]
    public async Task ModDelete_InvalidReason_Returns400()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModEve", "Password123!", Role.Mod);

        var post = await CreatePostAsync(anonClient, title: "Keep Me", content: "Safe");
        var reply = await CreateReplyAsync(anonClient, post.PublicId, content: "Keep reply");

        var tooLong = new string('x', 501);

        Assert.Equal(HttpStatusCode.BadRequest, (await modClient.PostAsync($"/mod/posts/{post.Id}/delete", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await modClient.PostAsJsonAsync($"/mod/posts/{post.Id}/delete", new ModDeleteRequest(""))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await modClient.PostAsJsonAsync($"/mod/posts/{post.Id}/delete", new ModDeleteRequest("   "))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await modClient.PostAsJsonAsync($"/mod/posts/{post.Id}/delete", new ModDeleteRequest(tooLong))).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await modClient.PostAsync($"/mod/replies/{reply.Id}/delete", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await modClient.PostAsJsonAsync($"/mod/replies/{reply.Id}/delete", new ModDeleteRequest("   "))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await modClient.PostAsJsonAsync($"/mod/replies/{reply.Id}/delete", new ModDeleteRequest(tooLong))).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Null((await db.Posts.SingleAsync(p => p.Id == post.Id)).DeletedAt);
        Assert.Null((await db.Replies.SingleAsync(r => r.Id == reply.Id)).DeletedAt);
        Assert.Empty(db.ModerationLogs);
    }

    [Fact]
    public async Task GetModLog_ReturnsEntriesNewestFirst_WithExpectedJsonShape()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModFrank", "Password123!", Role.Mod);
        using var adminClient = await CreateLoggedInClientAsync(factory, "AdminGrace", "Password123!", Role.Admin);

        var post = await CreatePostAsync(anonClient, title: "Thread", content: "Body");
        var reply = await CreateReplyAsync(anonClient, post.PublicId, content: "Reply");

        Assert.Equal(HttpStatusCode.NoContent, (await modClient.PostAsJsonAsync($"/mod/replies/{reply.Id}/delete", new ModDeleteRequest("first action"))).StatusCode);
        await Task.Delay(20);
        Assert.Equal(HttpStatusCode.NoContent, (await adminClient.PostAsJsonAsync($"/mod/posts/{post.Id}/delete", new ModDeleteRequest("second action"))).StatusCode);

        var rawJson = await modClient.GetStringAsync("/mod/log");
        using var doc = JsonDocument.Parse(rawJson);
        Assert.Equal(2, doc.RootElement.GetArrayLength());

        var first = doc.RootElement[0];
        Assert.Equal(
            ["id", "moderator", "action", "postId", "replyId", "targetUsername", "reason", "createdAt"],
            first.EnumerateObject().Select(p => p.Name).ToArray());

        Assert.Equal("AdminGrace", first.GetProperty("moderator").GetString());
        Assert.Equal("DeletePost", first.GetProperty("action").GetString());
        Assert.Equal(post.Id, first.GetProperty("postId").GetInt64());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("replyId").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("targetUsername").ValueKind);
        Assert.Equal("second action", first.GetProperty("reason").GetString());

        var second = doc.RootElement[1];
        Assert.Equal("ModFrank", second.GetProperty("moderator").GetString());
        Assert.Equal("DeleteReply", second.GetProperty("action").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("postId").ValueKind);
        Assert.Equal(reply.Id, second.GetProperty("replyId").GetInt64());
        Assert.Equal("first action", second.GetProperty("reason").GetString());

        // Admin can also read the log
        var adminLogs = await adminClient.GetFromJsonAsync<List<ModerationLogResponse>>("/mod/log");
        Assert.NotNull(adminLogs);
        Assert.Equal(2, adminLogs.Count);
    }

    [Fact]
    public async Task UpdateRole_AdminPromotesUserToMod_AndDemotesBackToUser()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var adminClient = await CreateLoggedInClientAsync(factory, "AdminBoss", "Password123!", Role.Admin);
        using var userClient = await CreateLoggedInClientAsync(factory, "TargetUser", "Password123!", Role.User);
        using var anonClient = CreateClient(factory);

        // Before promotion, user cannot read mod log
        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.GetAsync("/mod/log")).StatusCode);

        // Promote to Mod (case-insensitive username and role)
        var promoteRes = await adminClient.PutAsJsonAsync(
            "/admin/accounts/targetuser/role",
            new UpdateRoleRequest("mod"));

        Assert.Equal(HttpStatusCode.OK, promoteRes.StatusCode);
        var promoted = await promoteRes.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(promoted);
        Assert.Equal("TargetUser", promoted.Username);
        Assert.Equal("Mod", promoted.Role);

        // Now user can access mod log and delete posts
        Assert.Equal(HttpStatusCode.OK, (await userClient.GetAsync("/mod/log")).StatusCode);
        var post = await CreatePostAsync(anonClient, title: "Mod Test", content: "Body");
        Assert.Equal(HttpStatusCode.NoContent, (await userClient.PostAsJsonAsync($"/mod/posts/{post.Id}/delete", new ModDeleteRequest("spam"))).StatusCode);

        // Demote back to User
        var demoteRes = await adminClient.PutAsJsonAsync(
            "/admin/accounts/TargetUser/role",
            new UpdateRoleRequest("User"));

        Assert.Equal(HttpStatusCode.OK, demoteRes.StatusCode);
        var demoted = await demoteRes.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(demoted);
        Assert.Equal("User", demoted.Role);

        // Mod endpoints now return 403 again
        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.GetAsync("/mod/log")).StatusCode);
    }

    [Fact]
    public async Task UpdateRole_ValidationAndEdgeCases()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var adminClient = await CreateLoggedInClientAsync(factory, "AdminOnly", "Password123!", Role.Admin);
        using var _ = await CreateLoggedInClientAsync(factory, "SomeUser", "Password123!", Role.User);

        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.PutAsJsonAsync("/admin/accounts/SomeUser/role", new UpdateRoleRequest("SuperAdmin"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.PutAsJsonAsync("/admin/accounts/SomeUser/role", new UpdateRoleRequest("1"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.PutAsJsonAsync("/admin/accounts/SomeUser/role", new UpdateRoleRequest(""))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.PutAsync("/admin/accounts/SomeUser/role", null)).StatusCode);

        // Prevent self-demotion
        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.PutAsJsonAsync("/admin/accounts/AdminOnly/role", new UpdateRoleRequest("User"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.PutAsJsonAsync("/admin/accounts/adminonly/role", new UpdateRoleRequest("Mod"))).StatusCode);

        // Unknown username
        Assert.Equal(HttpStatusCode.NotFound, (await adminClient.PutAsJsonAsync("/admin/accounts/NoSuchUser/role", new UpdateRoleRequest("Mod"))).StatusCode);
    }

    [Fact]
    public async Task UpdateRole_LogsChangeOnce_WithOldAndNewRole()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var adminClient = await CreateLoggedInClientAsync(factory, "AdminLog", "Password123!", Role.Admin);
        using var _ = await CreateLoggedInClientAsync(factory, "LogTarget", "Password123!", Role.User);

        Assert.Equal(HttpStatusCode.OK, (await adminClient.PutAsJsonAsync("/admin/accounts/LogTarget/role", new UpdateRoleRequest("Mod"))).StatusCode);

        // Same role again: nothing changes, so no second log entry
        Assert.Equal(HttpStatusCode.OK, (await adminClient.PutAsJsonAsync("/admin/accounts/LogTarget/role", new UpdateRoleRequest("Mod"))).StatusCode);

        var logs = await adminClient.GetFromJsonAsync<List<ModerationLogResponse>>("/mod/log");
        Assert.NotNull(logs);
        var log = Assert.Single(logs);
        Assert.Equal("AdminLog", log.Moderator);
        Assert.Equal("ChangeRole", log.Action);
        Assert.Equal("LogTarget", log.TargetUsername);
        Assert.Equal("User -> Mod", log.Reason);
        Assert.Null(log.PostId);
        Assert.Null(log.ReplyId);
    }
}
