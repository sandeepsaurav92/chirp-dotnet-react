using Chirp.Core;
using Chirp.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Chirp.Tests;

/// <summary>
/// EF Core store tests against a real relational provider (SQLite
/// in-memory), so keys, foreign keys, unique indexes and check
/// constraints are actually enforced. Each test gets a fresh database;
/// "restart" is simulated by building a second EfChirpStore over the
/// same connection.
/// </summary>
public sealed class EfChirpStoreTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<ChirpDbContext> _options;

    public EfChirpStoreTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<ChirpDbContext>()
            .UseSqlite(_connection)
            .Options;
    }

    public void Dispose() => _connection.Dispose();

    private EfChirpStore NewStore() => new(_options);

    [Fact]
    public void EmptyDatabase_IsSeededWithDemoData()
    {
        var store = NewStore();

        Assert.Equal(9, store.Users.Count);
        Assert.Equal(18, store.Posts.Count(p => p.CommunityId is null && p.PageId is null));
        Assert.Equal(4, store.Communities.Count);
        Assert.Equal(4, store.Pages.Count);
        Assert.Equal(6, store.Trends.Count);
        Assert.Equal(5, store.Notifications.Count);
        Assert.NotNull(store.FindUserByEmail("demo@chirp.io"));
        Assert.True(store.IsFollowing("user-1", "user-2"));

        using var db = new ChirpDbContext(_options);
        Assert.Equal(9, db.Users.Count());
        Assert.Equal(29, db.Posts.Count());
        Assert.Equal(3, db.Follows.Count());
        Assert.True(db.CommunityMembers.Any(m => m.Role == "Admin"));
        Assert.True(db.CommunityMembers.Any(m => m.Role == "Moderator"));
    }

    [Fact]
    public void RegisteredUser_SurvivesRestart()
    {
        var store = NewStore();
        var auth = new AuthService(store);
        var user = auth.Register("Test Person", "testperson", "test@example.com", "secret123");

        var restarted = NewStore();
        var loaded = restarted.FindUserByHandle("@testperson");
        Assert.NotNull(loaded);
        Assert.Equal(user.Id, loaded!.Id);
        Assert.NotNull(new AuthService(restarted)
            .ValidateCredentials("test@example.com", "secret123"));
    }

    [Fact]
    public void PostLikeAndReply_SurviveRestart()
    {
        var store = NewStore();
        var posts = new PostService(store);
        var created = posts.CreatePost("user-1", "Persisted post from the EF store test.");
        posts.ToggleLike(created.Id, "user-2");
        var reply = posts.CreateReply(created.Id, "user-3", "A persisted reply.");

        var restarted = NewStore();
        var loaded = restarted.FindPost(created.Id);
        Assert.NotNull(loaded);
        Assert.Equal(1, loaded!.Likes);
        Assert.Contains("user-2", loaded.LikedBy);
        Assert.Equal(1, loaded.Replies);
        Assert.Equal(created.Id, restarted.FindPost(reply.Id)!.ReplyToId);

        // Unlike removes the join-table row, not just the counter.
        new PostService(restarted).ToggleLike(created.Id, "user-2");
        using var db = new ChirpDbContext(_options);
        Assert.Empty(db.PostLikes.Where(l => l.PostId == created.Id));
        Assert.Equal(0, NewStore().FindPost(created.Id)!.Likes);
    }

    [Fact]
    public void FollowToggle_SurvivesRestart()
    {
        var store = NewStore();
        var users = new UserService(store);
        var result = users.ToggleFollow("alexbuilds", "user-1");
        Assert.True(result.FollowedByMe);

        var restarted = NewStore();
        Assert.True(restarted.IsFollowing("user-1", "user-3"));

        new UserService(restarted).ToggleFollow("alexbuilds", "user-1");
        Assert.False(NewStore().IsFollowing("user-1", "user-3"));
    }

    [Fact]
    public void CommunityJoinPostAndModerator_SurviveRestart()
    {
        var store = NewStore();
        var communities = new CommunityService(store);
        // user-5 is not a seeded member of community-1.
        communities.JoinCommunity("community-1", "user-5");
        var post = communities.CreateCommunityPost(
            "community-1", "user-5", "Hello from a persisted community post.");
        communities.PromoteModerator("community-1", "user-4", "tombeckerdev");

        var restarted = NewStore();
        var community = restarted.FindCommunity("community-1");
        Assert.NotNull(community);
        Assert.Contains("user-5", community!.MemberIds);
        Assert.Contains("user-5", community.ModeratorIds);
        Assert.Equal("community-1", restarted.FindPost(post.Id)!.CommunityId);

        using var db = new ChirpDbContext(_options);
        Assert.Equal("Moderator", db.CommunityMembers
            .Single(m => m.CommunityId == "community-1" && m.UserId == "user-5").Role);

        // Leaving removes the membership row.
        new CommunityService(restarted)
            .LeaveCommunity("community-1", "user-5");
        Assert.DoesNotContain("user-5",
            NewStore().FindCommunity("community-1")!.MemberIds);
    }

    [Fact]
    public void PageCreateFollowAndPost_SurviveRestart()
    {
        var store = NewStore();
        var pages = new PageService(store);
        var page = pages.CreatePage(
            "user-1", "Persisted Page", "persistedpage", "Creator", "Bio here.");
        pages.ToggleFollowPage("persistedpage", "user-2");
        var post = pages.CreatePagePost(
            "persistedpage", "user-1", "First persisted page post.");

        var restarted = NewStore();
        var loaded = restarted.FindPageByHandle("@persistedpage");
        Assert.NotNull(loaded);
        Assert.Equal(page.Id, loaded!.Id);
        Assert.Contains("user-2", loaded.FollowerIds);
        Assert.Equal(page.Id, restarted.FindPost(post.Id)!.PageId);
    }

    [Fact]
    public void PasswordReset_PersistsNewHash()
    {
        var store = NewStore();
        var auth = new AuthService(store);
        var token = auth.CreatePasswordResetToken("demo@chirp.io");
        Assert.NotNull(token);
        auth.ResetPassword("demo@chirp.io", token, "newsecret123");

        var restartedAuth = new AuthService(NewStore());
        Assert.NotNull(restartedAuth.ValidateCredentials("demo@chirp.io", "newsecret123"));
        Assert.Null(restartedAuth.ValidateCredentials("demo@chirp.io", "demo1234"));
    }

    [Fact]
    public void Database_EnforcesUniqueHandleAndPostLength()
    {
        _ = NewStore(); // seed
        using var db = new ChirpDbContext(_options);

        db.Users.Add(new UserRow
        {
            Id = "dup-1",
            Name = "Duplicate",
            Handle = "sandeepsaurav92",
            Email = "dup@example.com",
            PasswordHash = "",
            AvatarColor = "#000000",
            Bio = "",
        });
        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();

        db.Posts.Add(new PostRow
        {
            Id = "toolong-1",
            AuthorId = "user-1",
            Text = new string('x', 281),
            CreatedAt = DateTimeOffset.UtcNow,
        });
        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void DatabaseUrl_UriForm_IsConvertedToNpgsqlConnectionString()
    {
        var resolved = ChirpDatabase.ResolveConnectionString(
            "postgresql://chirp_user:s3cret@ep-example.aws.neon.tech:5432/chirpdb?sslmode=require",
            null);

        Assert.NotNull(resolved);
        Assert.Contains("Host=ep-example.aws.neon.tech", resolved);
        Assert.Contains("Database=chirpdb", resolved);
        Assert.Contains("Username=chirp_user", resolved);
        Assert.Contains("SSL Mode=Require", resolved);

        Assert.Null(ChirpDatabase.ResolveConnectionString(null, null));

        // The configured string is only a fallback: DATABASE_URL is the
        // platform-provided canonical value and wins when both are set,
        // so a stale hand-written workaround cannot shadow it.
        Assert.Equal(
            "Host=db;Database=chirp",
            ChirpDatabase.ResolveConnectionString(null, "Host=db;Database=chirp"));
        var both = ChirpDatabase.ResolveConnectionString(
            "postgresql://chirp_user:s3cret@ep-example.aws.neon.tech:5432/chirpdb?sslmode=require",
            "Host=stale-workaround;Database=chirp");
        Assert.Contains("Host=ep-example.aws.neon.tech", both);
        Assert.DoesNotContain("stale-workaround", both);
    }

    [Fact]
    public void DemoLogin_SurvivesSeedAndRestart()
    {
        var store = NewStore(); // seeds the empty database
        Assert.NotNull(new AuthService(store)
            .ValidateCredentials("demo@chirp.io", "demo1234"));

        var restarted = NewStore();
        var user = new AuthService(restarted)
            .ValidateCredentials("demo@chirp.io", "demo1234");
        Assert.NotNull(user);
        Assert.Equal("sandeepsaurav92", user!.Handle);
        Assert.Null(new AuthService(restarted)
            .ValidateCredentials("demo@chirp.io", "wrong-password"));
    }

    [Fact]
    public void UploadedAvatar_SurvivesRestart()
    {
        var store = NewStore();
        var service = new UserService(store);
        var dataUrl = "data:image/jpeg;base64," + new string('B', 20000);
        service.UpdateAvatar("user-1", dataUrl);

        var restarted = NewStore();
        Assert.Equal(dataUrl, restarted.FindUserById("user-1")!.AvatarUrl);

        new UserService(restarted).UpdateAvatar("user-1", null);
        Assert.Null(NewStore().FindUserById("user-1")!.AvatarUrl);
    }

    [Fact]
    public void ProfileFields_SurviveRestart()
    {
        var store = NewStore();
        new UserService(store).UpdateProfile(
            "user-1", "Sandeep Kumar", "New bio", "Bengaluru, India", "https://example.com");
        var user = NewStore().FindUserById("user-1")!;
        Assert.Equal("Sandeep Kumar", user.Name);
        Assert.Equal("New bio", user.Bio);
        Assert.Equal("Bengaluru, India", user.Location);
        Assert.Equal("https://example.com", user.Website);
    }

    [Fact]
    public void DatabaseUrl_RenderInternalNoPort_DefaultsTo5432()
    {
        var resolved = ChirpDatabase.ResolveConnectionString(
            "postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb", null);
        Assert.NotNull(resolved);
        Assert.Contains("Host=dpg-abc123-a", resolved);
        Assert.Contains("Port=5432", resolved);
        Assert.Contains("Database=chirpdb", resolved);
        Assert.Contains("Username=chirp_user", resolved);

        // Render internal URLs are private-network addresses whose
        // server offers no SSL; requiring TLS there broke every login
        // on the live deployment while /health stayed ok.
        Assert.Contains("SSL Mode=Disable", resolved);
    }

    [Fact]
    public void DatabaseUrl_SslModeQueryParam_IsRespected()
    {
        var external = ChirpDatabase.ResolveConnectionString(
            "postgres://chirp_user:s3cret@dpg-abc123-a.oregon-postgres.render.com/chirpdb?sslmode=require",
            null);
        Assert.Contains("SSL Mode=Require", external);

        var explicitDisable = ChirpDatabase.ResolveConnectionString(
            "postgres://chirp_user:s3cret@db.example.com/chirpdb?sslmode=disable",
            null);
        Assert.Contains("SSL Mode=Disable", explicitDisable);
    }
}
