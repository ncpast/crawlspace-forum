using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Data;
using Backend.Dtos;
using Backend.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

[Collection("Postgres")]
public class ReportEndpointsTests(PostgresFixture pg)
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
            new CreatePostRequest(title, content, author));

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
            new CreateReplyRequest(content, author));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reply = await response.Content.ReadFromJsonAsync<ReplyResponse>();
        Assert.NotNull(reply);
        return reply;
    }

    [Fact]
    public async Task CreateReport_Anonymous_ForPost_Returns201_WithNullReporterId()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = CreateClient(factory);

        var post = await CreatePostAsync(client, title: "Reportable", content: "Bad post");

        var response = await client.PostAsJsonAsync(
            "/reports",
            new CreateReportRequest(post.Id, null, "  spam post  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ReportCreatedResponse>();
        Assert.NotNull(created);
        Assert.True(created.Id > 0);
        Assert.Equal(post.Id, created.PostId);
        Assert.Null(created.ReplyId);
        Assert.Equal("spam post", created.Reason);
        Assert.Equal("Open", created.Status);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbReport = await db.Reports.SingleAsync(r => r.Id == created.Id);
        Assert.Null(dbReport.ReporterId);
        Assert.Equal(ReportStatus.Open, dbReport.Status);
    }

    [Fact]
    public async Task CreateReport_LoggedInUser_ForReply_SavesReporterId()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var userClient = await CreateLoggedInClientAsync(factory, "ReporterAlice", "Password123!", Role.User);

        var post = await CreatePostAsync(anonClient, title: "Thread", content: "OP");
        var reply = await CreateReplyAsync(anonClient, post.PublicId, content: "Bad reply");

        var response = await userClient.PostAsJsonAsync(
            "/reports",
            new CreateReportRequest(null, reply.Id, "harassment"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ReportCreatedResponse>();
        Assert.NotNull(created);
        Assert.Null(created.PostId);
        Assert.Equal(reply.Id, created.ReplyId);
        Assert.Equal("Open", created.Status);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var alice = await db.Accounts.SingleAsync(a => a.NormalizedUsername == "REPORTERALICE");
        var dbReport = await db.Reports.SingleAsync(r => r.Id == created.Id);
        Assert.Equal(alice.Id, dbReport.ReporterId);
    }

    [Fact]
    public async Task CreateReport_ValidationErrors_Return400()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = CreateClient(factory);

        var post = await CreatePostAsync(client, title: "Target", content: "Body");
        var reply = await CreateReplyAsync(client, post.PublicId, content: "Reply");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/reports", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/reports", new CreateReportRequest(null, null, "spam"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/reports", new CreateReportRequest(post.Id, reply.Id, "spam"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/reports", new CreateReportRequest(post.Id, null, ""))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/reports", new CreateReportRequest(post.Id, null, "   "))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/reports", new CreateReportRequest(post.Id, null, new string('x', 501)))).StatusCode);

        // Boundary: exactly 500 chars is allowed
        var okRes = await client.PostAsJsonAsync(
            "/reports",
            new CreateReportRequest(post.Id, null, new string('x', 500)));
        Assert.Equal(HttpStatusCode.Created, okRes.StatusCode);
    }

    [Fact]
    public async Task CreateReport_UnknownTarget_Returns404()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = CreateClient(factory);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync("/reports", new CreateReportRequest(999999, null, "spam"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync("/reports", new CreateReportRequest(null, 999999, "spam"))).StatusCode);
    }

    [Fact]
    public async Task ModReportEndpoints_Unauthenticated_Return401()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var client = CreateClient(factory);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/mod/reports?status=Open")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/mod/reports/1/resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/mod/reports/1/dismiss", null)).StatusCode);
    }

    [Fact]
    public async Task ModReportEndpoints_RegularUser_Return403()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var userClient = await CreateLoggedInClientAsync(factory, "NormalBob", "Password123!", Role.User);

        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.GetAsync("/mod/reports?status=Open")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.PostAsync("/mod/reports/1/resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.PostAsync("/mod/reports/1/dismiss", null)).StatusCode);
    }

    [Fact]
    public async Task GetModReports_ReturnsOpenReportsOldestFirst_WithReportedText_AndFilters()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var userClient = await CreateLoggedInClientAsync(factory, "RegCarol", "Password123!", Role.User);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModDave", "Password123!", Role.Mod);
        using var adminClient = await CreateLoggedInClientAsync(factory, "AdminEve", "Password123!", Role.Admin);

        var post = await CreatePostAsync(anonClient, title: "Reported Title", content: "Reported post body", author: "OPUser");
        var reply = await CreateReplyAsync(anonClient, post.PublicId, content: "Reported reply body", author: null);

        var firstRes = await anonClient.PostAsJsonAsync("/reports", new CreateReportRequest(post.Id, null, "first report"));
        Assert.Equal(HttpStatusCode.Created, firstRes.StatusCode);
        await Task.Delay(20);
        var secondRes = await userClient.PostAsJsonAsync("/reports", new CreateReportRequest(null, reply.Id, "second report"));
        Assert.Equal(HttpStatusCode.Created, secondRes.StatusCode);

        var rawJson = await modClient.GetStringAsync("/mod/reports?status=Open");
        using var doc = JsonDocument.Parse(rawJson);
        Assert.Equal(2, doc.RootElement.GetArrayLength());

        var first = doc.RootElement[0];
        Assert.Equal(
            [
                "id", "postId", "replyId", "reportedTitle", "reportedContent",
                "reportedAuthor", "boardSlug", "postPublicId", "reporterUsername",
                "reason", "status", "resolvedBy", "resolvedAt", "createdAt"
            ],
            first.EnumerateObject().Select(p => p.Name).ToArray());

        Assert.Equal(post.Id, first.GetProperty("postId").GetInt64());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("replyId").ValueKind);
        Assert.Equal("Reported Title", first.GetProperty("reportedTitle").GetString());
        Assert.Equal("Reported post body", first.GetProperty("reportedContent").GetString());
        Assert.Equal("OPUser", first.GetProperty("reportedAuthor").GetString());
        Assert.Equal("tech", first.GetProperty("boardSlug").GetString());
        Assert.Equal(post.PublicId, first.GetProperty("postPublicId").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("reporterUsername").ValueKind);
        Assert.Equal("first report", first.GetProperty("reason").GetString());
        Assert.Equal("Open", first.GetProperty("status").GetString());

        var second = doc.RootElement[1];
        Assert.Equal(JsonValueKind.Null, second.GetProperty("postId").ValueKind);
        Assert.Equal(reply.Id, second.GetProperty("replyId").GetInt64());
        Assert.Equal("Reported Title", second.GetProperty("reportedTitle").GetString());
        Assert.Equal("Reported reply body", second.GetProperty("reportedContent").GetString());
        Assert.Equal("Anonymous", second.GetProperty("reportedAuthor").GetString());
        Assert.Equal("RegCarol", second.GetProperty("reporterUsername").GetString());
        Assert.Equal("second report", second.GetProperty("reason").GetString());

        // Filter registered reporters only
        var registeredOnly = await adminClient.GetFromJsonAsync<List<ModReportResponse>>("/mod/reports?status=Open&registeredOnly=true");
        Assert.NotNull(registeredOnly);
        var only = Assert.Single(registeredOnly);
        Assert.Equal("RegCarol", only.ReporterUsername);

        // Invalid status returns 400
        Assert.Equal(HttpStatusCode.BadRequest, (await modClient.GetAsync("/mod/reports?status=Invalid")).StatusCode);
    }

    [Fact]
    public async Task ResolveReport_ChangesStatus_LogsAction_AndDoesNotDeleteTarget()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModFrank", "Password123!", Role.Mod);

        var post = await CreatePostAsync(anonClient, title: "Keep Post", content: "Still here");
        var reportRes = await anonClient.PostAsJsonAsync("/reports", new CreateReportRequest(post.Id, null, "possible spam"));
        var report = await reportRes.Content.ReadFromJsonAsync<ReportCreatedResponse>();
        Assert.NotNull(report);

        var resolveRes = await modClient.PostAsync($"/mod/reports/{report.Id}/resolve", null);
        Assert.Equal(HttpStatusCode.NoContent, resolveRes.StatusCode);

        // Open queue is now empty, Resolved queue has it
        var open = await modClient.GetFromJsonAsync<List<ModReportResponse>>("/mod/reports?status=Open");
        var resolved = await modClient.GetFromJsonAsync<List<ModReportResponse>>("/mod/reports?status=Resolved");
        Assert.Empty(open!);
        var item = Assert.Single(resolved!);
        Assert.Equal("Resolved", item.Status);
        Assert.Equal("ModFrank", item.ResolvedBy);
        Assert.NotNull(item.ResolvedAt);

        // Target post is NOT deleted
        var threadRes = await anonClient.GetAsync($"/boards/tech/posts/{post.PublicId}");
        Assert.Equal(HttpStatusCode.OK, threadRes.StatusCode);

        // Moderation log entry recorded
        var logs = await modClient.GetFromJsonAsync<List<ModerationLogResponse>>("/mod/log");
        var log = Assert.Single(logs!);
        Assert.Equal("ModFrank", log.Moderator);
        Assert.Equal("ResolveReport", log.Action);
        Assert.Equal(post.Id, log.PostId);
        Assert.Null(log.ReplyId);
        Assert.Contains("possible spam", log.Reason);
    }

    [Fact]
    public async Task DismissReport_ChangesStatus_LogsAction_AndDoesNotDeleteTarget()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModGrace", "Password123!", Role.Mod);

        var post = await CreatePostAsync(anonClient, title: "Thread", content: "Body");
        var reply = await CreateReplyAsync(anonClient, post.PublicId, content: "Harmless reply");
        var reportRes = await anonClient.PostAsJsonAsync("/reports", new CreateReportRequest(null, reply.Id, "false alarm"));
        var report = await reportRes.Content.ReadFromJsonAsync<ReportCreatedResponse>();
        Assert.NotNull(report);

        var dismissRes = await modClient.PostAsJsonAsync(
            $"/mod/reports/{report.Id}/dismiss",
            new ModReportActionRequest("Does not break rules"));
        Assert.Equal(HttpStatusCode.NoContent, dismissRes.StatusCode);

        var dismissed = await modClient.GetFromJsonAsync<List<ModReportResponse>>("/mod/reports?status=Dismissed");
        var item = Assert.Single(dismissed!);
        Assert.Equal("Dismissed", item.Status);
        Assert.Equal("ModGrace", item.ResolvedBy);

        // Reply still exists
        var thread = await anonClient.GetFromJsonAsync<ThreadResponse>($"/boards/tech/posts/{post.PublicId}");
        Assert.Single(thread!.Replies);

        // Moderation log entry recorded
        var logs = await modClient.GetFromJsonAsync<List<ModerationLogResponse>>("/mod/log");
        var log = Assert.Single(logs!);
        Assert.Equal("ModGrace", log.Moderator);
        Assert.Equal("DismissReport", log.Action);
        Assert.Null(log.PostId);
        Assert.Equal(reply.Id, log.ReplyId);
        Assert.Equal("Does not break rules", log.Reason);
    }

    [Fact]
    public async Task ResolveOrDismiss_UnknownOrAlreadyClosed_Returns404And409()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModHeidi", "Password123!", Role.Mod);

        Assert.Equal(HttpStatusCode.NotFound, (await modClient.PostAsync("/mod/reports/999999/resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await modClient.PostAsync("/mod/reports/999999/dismiss", null)).StatusCode);

        var post = await CreatePostAsync(anonClient, title: "Thread", content: "Body");
        var reportRes = await anonClient.PostAsJsonAsync("/reports", new CreateReportRequest(post.Id, null, "check"));
        var report = await reportRes.Content.ReadFromJsonAsync<ReportCreatedResponse>();

        // Optional mod reason over 500 chars returns 400
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await modClient.PostAsJsonAsync($"/mod/reports/{report!.Id}/resolve", new ModReportActionRequest(new string('z', 501)))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await modClient.PostAsync($"/mod/reports/{report.Id}/resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await modClient.PostAsync($"/mod/reports/{report.Id}/resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await modClient.PostAsync($"/mod/reports/{report.Id}/dismiss", null)).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Single(await db.ModerationLogs.ToListAsync());
    }

    [Fact]
    public async Task ModDeletePost_DoesNotCloseOpenReportsAutomatically()
    {
        using var factory = new ForumTestFactory(_pg.ConnectionString);
        using var anonClient = CreateClient(factory);
        using var modClient = await CreateLoggedInClientAsync(factory, "ModIvan", "Password123!", Role.Mod);

        var post = await CreatePostAsync(anonClient, title: "Rule Breaker", content: "Bad stuff");
        var reportRes = await anonClient.PostAsJsonAsync("/reports", new CreateReportRequest(post.Id, null, "breaks rules"));
        var report = await reportRes.Content.ReadFromJsonAsync<ReportCreatedResponse>();

        // Deleting the post must NOT auto-close the report
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await modClient.PostAsJsonAsync($"/mod/posts/{post.Id}/delete", new ModDeleteRequest("confirmed spam"))).StatusCode);

        var open = await modClient.GetFromJsonAsync<List<ModReportResponse>>("/mod/reports?status=Open");
        Assert.NotNull(open);
        Assert.Contains(open, r => r.Id == report!.Id && r.Status == "Open");

        // Mod manually resolves it afterward
        Assert.Equal(HttpStatusCode.NoContent, (await modClient.PostAsync($"/mod/reports/{report!.Id}/resolve", null)).StatusCode);
        var openAfter = await modClient.GetFromJsonAsync<List<ModReportResponse>>("/mod/reports?status=Open");
        Assert.Empty(openAfter!);
    }
}
