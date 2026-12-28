using Chirp.Core;
using Microsoft.EntityFrameworkCore;

namespace Chirp.Infrastructure;

/// <summary>
/// EF Core backed <see cref="IChirpStore"/>.
///
/// Design: services were written against a synchronous, lock-guarded,
/// collection-based store, and they mutate domain entities directly
/// (post.Likes++, community.MemberIds.Add(...)). To keep every service and
/// controller unchanged, this store loads the database into the same
/// in-memory shape at startup and writes the whole state back to the
/// database on <see cref="SaveChanges"/> — the unit-of-work commit each
/// mutating service method calls before returning. The write is a diff:
/// new rows are inserted, changed rows updated, and join-table rows
/// (likes, follows, memberships, ...) inserted/deleted to match the
/// domain HashSets. Everything runs under the same SyncRoot lock, in one
/// transaction, so a request either persists fully or not at all.
///
/// That snapshot sync is right-sized for this app's scale (a portfolio
/// demo with thousands of rows at most). A production system with many
/// concurrent writers would instead query per request with tracked
/// entities behind repository-style methods; the IChirpStore seam is
/// where that change would land, still without touching controllers.
///
/// On first run against an empty database the demo seed data is inserted,
/// so a fresh Neon/Render Postgres behaves exactly like the in-memory demo.
/// </summary>
public sealed class EfChirpStore : IChirpStore
{
    private readonly DbContextOptions<ChirpDbContext> _options;
    private readonly List<UserEntity> _users = new();
    private readonly List<PostEntity> _posts = new();
    private readonly List<TrendEntity> _trends = new();
    private readonly List<NotificationEntity> _notifications = new();
    private readonly List<CommunityEntity> _communities = new();
    private readonly List<PageEntity> _pages = new();
    private readonly HashSet<(string FollowerId, string FolloweeId)> _follows = new();

    public object SyncRoot { get; } = new();
    public IReadOnlyList<UserEntity> Users => _users;
    public IReadOnlyList<PostEntity> Posts => _posts;
    public IReadOnlyList<TrendEntity> Trends => _trends;
    public IReadOnlyList<NotificationEntity> Notifications => _notifications;
    public IReadOnlyList<CommunityEntity> Communities => _communities;
    public IReadOnlyList<PageEntity> Pages => _pages;

    public EfChirpStore(DbContextOptions<ChirpDbContext> options, Action<string>? log = null)
    {
        _options = options;
        using var db = new ChirpDbContext(_options);

        // Code First: PostgreSQL gets real EF Core migrations. Other
        // providers (SQLite in tests) use EnsureCreated, because the
        // checked-in migrations contain PostgreSQL-specific SQL.
        if (db.Database.ProviderName?.Contains("Npgsql", StringComparison.Ordinal) == true)
        {
            db.Database.Migrate();
        }
        else
        {
            db.Database.EnsureCreated();
        }

        if (!db.Users.Any())
        {
            log?.Invoke("Chirp database is empty; seeding demo data.");
            CopyFrom(new InMemoryChirpStore());
            SaveChanges();
        }
        else
        {
            Load(db);
            // Backfill the demo user's profile photo on databases seeded
            // before it existed.
            var demo = _users.FirstOrDefault(u => u.Handle == "sandeepsaurav92");
            if (demo is not null && string.IsNullOrEmpty(demo.AvatarUrl))
            {
                demo.AvatarUrl = "https://sandeepsaurav92.github.io/chirp-dotnet-react/sandeep-avatar.jpg";
                SaveChanges();
            }
            log?.Invoke(
                $"Chirp database loaded: {_users.Count} users, {_posts.Count} posts, " +
                $"{_communities.Count} communities, {_pages.Count} pages.");
        }
    }

    public UserEntity? FindUserById(string id) =>
        _users.FirstOrDefault(u => string.Equals(u.Id, id, StringComparison.Ordinal));

    public UserEntity? FindUserByHandle(string handle)
    {
        var normalized = InMemoryChirpStore.NormalizeHandle(handle);
        return _users.FirstOrDefault(u =>
            string.Equals(u.Handle, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public UserEntity? FindUserByEmail(string email) =>
        _users.FirstOrDefault(u =>
            string.Equals(u.Email, email.Trim(), StringComparison.OrdinalIgnoreCase));

    public PostEntity? FindPost(string id) =>
        _posts.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));

    public void AddPost(PostEntity post) => _posts.Add(post);

    public void AddUser(UserEntity user) => _users.Add(user);

    public CommunityEntity? FindCommunity(string id) =>
        _communities.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.Ordinal));

    public PageEntity? FindPageById(string id) =>
        _pages.FirstOrDefault(pg => string.Equals(pg.Id, id, StringComparison.Ordinal));

    public PageEntity? FindPageByHandle(string handle)
    {
        var normalized = InMemoryChirpStore.NormalizeHandle(handle);
        return _pages.FirstOrDefault(pg =>
            string.Equals(pg.Handle, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public void AddCommunity(CommunityEntity community) => _communities.Add(community);

    public void AddPage(PageEntity page) => _pages.Add(page);

    public bool IsFollowing(string followerId, string followeeId) =>
        _follows.Contains((followerId, followeeId));

    public void SetFollowing(string followerId, string followeeId, bool following)
    {
        if (following)
        {
            _follows.Add((followerId, followeeId));
        }
        else
        {
            _follows.Remove((followerId, followeeId));
        }
    }

    /// <summary>
    /// Persists the current in-memory state to the database in one
    /// transaction. Called by mutating service methods under SyncRoot.
    /// </summary>
    public void SaveChanges()
    {
        using var db = new ChirpDbContext(_options);
        using var transaction = db.Database.BeginTransaction();
        var now = DateTimeOffset.UtcNow;

        SyncUsers(db);
        SyncCommunities(db);
        SyncPages(db);
        db.SaveChanges();

        SyncPosts(db);
        db.SaveChanges();

        SyncJoinTables(db, now);
        SyncNotifications(db);
        SyncTrends(db);
        db.SaveChanges();

        transaction.Commit();
    }

    // ------------------------------------------------------------------ load

    private void CopyFrom(InMemoryChirpStore seed)
    {
        _users.AddRange(seed.Users);
        _posts.AddRange(seed.Posts);
        _trends.AddRange(seed.Trends);
        _notifications.AddRange(seed.Notifications);
        _communities.AddRange(seed.Communities);
        _pages.AddRange(seed.Pages);
        foreach (var user in seed.Users)
        {
            foreach (var other in seed.Users)
            {
                if (seed.IsFollowing(user.Id, other.Id))
                {
                    _follows.Add((user.Id, other.Id));
                }
            }
        }
    }

    private void Load(ChirpDbContext db)
    {
        _users.AddRange(db.Users.AsNoTracking().ToList().Select(row => new UserEntity
        {
            Id = row.Id,
            Name = row.Name,
            Handle = row.Handle,
            Email = row.Email,
            PasswordHash = row.PasswordHash,
            AvatarColor = row.AvatarColor,
            AvatarUrl = row.AvatarUrl,
            Bio = row.Bio,
            Verified = row.Verified,
            JoinedAt = row.JoinedAt,
            Followers = row.Followers,
            Following = row.Following,
        }));

        var likes = db.PostLikes.AsNoTracking().ToList()
            .GroupBy(l => l.PostId)
            .ToDictionary(g => g.Key, g => g.Select(l => l.UserId).ToList());
        var reposts = db.PostReposts.AsNoTracking().ToList()
            .GroupBy(r => r.PostId)
            .ToDictionary(g => g.Key, g => g.Select(r => r.UserId).ToList());

        foreach (var row in db.Posts.AsNoTracking().ToList())
        {
            var post = new PostEntity
            {
                Id = row.Id,
                AuthorId = row.AuthorId,
                Text = row.Text,
                CreatedAt = row.CreatedAt,
                Likes = row.Likes,
                Reposts = row.Reposts,
                Replies = row.Replies,
                ReplyToId = row.ReplyToId,
                CommunityId = row.CommunityId,
                PageId = row.PageId,
            };
            if (likes.TryGetValue(row.Id, out var likedBy))
            {
                foreach (var userId in likedBy) post.LikedBy.Add(userId);
            }

            if (reposts.TryGetValue(row.Id, out var repostedBy))
            {
                foreach (var userId in repostedBy) post.RepostedBy.Add(userId);
            }

            _posts.Add(post);
        }

        var members = db.CommunityMembers.AsNoTracking().ToList()
            .GroupBy(m => m.CommunityId)
            .ToDictionary(g => g.Key, g => g.ToList());
        foreach (var row in db.Communities.AsNoTracking().ToList())
        {
            var community = new CommunityEntity
            {
                Id = row.Id,
                Name = row.Name,
                Purpose = row.Purpose,
                Rules = row.Rules,
                Category = row.Category,
                AvatarColor = row.AvatarColor,
                OwnerId = row.OwnerId,
                CreatedAt = row.CreatedAt,
                MemberCountBase = row.MemberCountBase,
            };
            if (members.TryGetValue(row.Id, out var rows))
            {
                foreach (var member in rows)
                {
                    community.MemberIds.Add(member.UserId);
                    if (member.Role == "Moderator")
                    {
                        community.ModeratorIds.Add(member.UserId);
                    }
                }
            }

            _communities.Add(community);
        }

        var admins = db.PageAdmins.AsNoTracking().ToList()
            .GroupBy(a => a.PageId)
            .ToDictionary(g => g.Key, g => g.Select(a => a.UserId).ToList());
        var followers = db.PageFollowers.AsNoTracking().ToList()
            .GroupBy(f => f.PageId)
            .ToDictionary(g => g.Key, g => g.Select(f => f.UserId).ToList());
        foreach (var row in db.Pages.AsNoTracking().ToList())
        {
            var page = new PageEntity
            {
                Id = row.Id,
                Name = row.Name,
                Handle = row.Handle,
                Category = row.Category,
                Bio = row.Bio,
                AvatarColor = row.AvatarColor,
                OwnerId = row.OwnerId,
                Verified = row.Verified,
                CreatedAt = row.CreatedAt,
                FollowerCountBase = row.FollowerCountBase,
            };
            if (admins.TryGetValue(row.Id, out var adminIds))
            {
                foreach (var userId in adminIds) page.AdminIds.Add(userId);
            }

            if (followers.TryGetValue(row.Id, out var followerIds))
            {
                foreach (var userId in followerIds) page.FollowerIds.Add(userId);
            }

            _pages.Add(page);
        }

        _trends.AddRange(db.Trends.AsNoTracking().ToList()
            .Select(row => new TrendEntity { Tag = row.Tag, Posts = row.Posts }));

        _notifications.AddRange(db.Notifications.AsNoTracking().ToList()
            .Select(row => new NotificationEntity
            {
                Id = row.Id,
                Text = row.Text,
                CreatedAt = row.CreatedAt,
                ActorId = row.ActorId,
            }));

        foreach (var row in db.Follows.AsNoTracking().ToList())
        {
            _follows.Add((row.FollowerId, row.FolloweeId));
        }
    }

    // ------------------------------------------------------------------ sync

    private void SyncUsers(ChirpDbContext db)
    {
        var existing = db.Users.ToDictionary(u => u.Id);
        foreach (var user in _users)
        {
            if (!existing.TryGetValue(user.Id, out var row))
            {
                row = new UserRow
                {
                    Id = user.Id,
                    Name = user.Name,
                    Handle = user.Handle,
                    Email = user.Email,
                    PasswordHash = user.PasswordHash,
                    AvatarColor = user.AvatarColor,
                    Bio = user.Bio,
                };
                db.Users.Add(row);
            }

            row.Name = user.Name;
            row.Handle = user.Handle;
            row.Email = user.Email;
            row.PasswordHash = user.PasswordHash;
            row.AvatarColor = user.AvatarColor;
            row.AvatarUrl = user.AvatarUrl;
            row.Bio = user.Bio;
            row.Verified = user.Verified;
            row.JoinedAt = user.JoinedAt;
            row.Followers = user.Followers;
            row.Following = user.Following;
        }
    }

    private void SyncCommunities(ChirpDbContext db)
    {
        var existing = db.Communities.ToDictionary(c => c.Id);
        foreach (var community in _communities)
        {
            if (!existing.TryGetValue(community.Id, out var row))
            {
                row = new CommunityRow
                {
                    Id = community.Id,
                    Name = community.Name,
                    Purpose = community.Purpose,
                    Rules = community.Rules,
                    Category = community.Category,
                    AvatarColor = community.AvatarColor,
                    OwnerId = community.OwnerId,
                };
                db.Communities.Add(row);
            }

            row.Name = community.Name;
            row.Purpose = community.Purpose;
            row.Rules = community.Rules;
            row.Category = community.Category;
            row.AvatarColor = community.AvatarColor;
            row.OwnerId = community.OwnerId;
            row.CreatedAt = community.CreatedAt;
            row.MemberCountBase = community.MemberCountBase;
        }
    }

    private void SyncPages(ChirpDbContext db)
    {
        var existing = db.Pages.ToDictionary(p => p.Id);
        foreach (var page in _pages)
        {
            if (!existing.TryGetValue(page.Id, out var row))
            {
                row = new PageRow
                {
                    Id = page.Id,
                    Name = page.Name,
                    Handle = page.Handle,
                    Category = page.Category,
                    Bio = page.Bio,
                    AvatarColor = page.AvatarColor,
                    OwnerId = page.OwnerId,
                };
                db.Pages.Add(row);
            }

            row.Name = page.Name;
            row.Handle = page.Handle;
            row.Category = page.Category;
            row.Bio = page.Bio;
            row.AvatarColor = page.AvatarColor;
            row.OwnerId = page.OwnerId;
            row.Verified = page.Verified;
            row.CreatedAt = page.CreatedAt;
            row.FollowerCountBase = page.FollowerCountBase;
        }
    }

    private void SyncPosts(ChirpDbContext db)
    {
        var existing = db.Posts.ToDictionary(p => p.Id);
        var newPosts = new List<(PostEntity Post, PostRow Row)>();
        foreach (var post in _posts)
        {
            if (!existing.TryGetValue(post.Id, out var row))
            {
                row = new PostRow
                {
                    Id = post.Id,
                    AuthorId = post.AuthorId,
                    Text = post.Text,
                    // ReplyToId is set in a second pass below: a reply and
                    // its parent can be inserted in the same SaveChanges.
                    ReplyToId = null,
                    CommunityId = post.CommunityId,
                    PageId = post.PageId,
                };
                db.Posts.Add(row);
                newPosts.Add((post, row));
            }

            row.AuthorId = post.AuthorId;
            row.Text = post.Text;
            row.CreatedAt = post.CreatedAt;
            row.Likes = post.Likes;
            row.Reposts = post.Reposts;
            row.Replies = post.Replies;
            row.CommunityId = post.CommunityId;
            row.PageId = post.PageId;
            if (!newPosts.Any(n => n.Row == row))
            {
                row.ReplyToId = post.ReplyToId;
            }
        }

        if (newPosts.Count > 0)
        {
            db.SaveChanges();
            foreach (var (post, row) in newPosts)
            {
                row.ReplyToId = post.ReplyToId;
            }
        }
    }

    private void SyncJoinTables(ChirpDbContext db, DateTimeOffset now)
    {
        SyncPairTable(
            db.PostLikes,
            _posts.SelectMany(p => p.LikedBy.Select(userId => (p.Id, userId))),
            row => (row.PostId, row.UserId),
            pair => new PostLikeRow { PostId = pair.Item1, UserId = pair.Item2, CreatedAt = now });

        SyncPairTable(
            db.PostReposts,
            _posts.SelectMany(p => p.RepostedBy.Select(userId => (p.Id, userId))),
            row => (row.PostId, row.UserId),
            pair => new PostRepostRow { PostId = pair.Item1, UserId = pair.Item2, CreatedAt = now });

        SyncPairTable(
            db.Follows,
            _follows.Select(f => (f.FollowerId, f.FolloweeId)),
            row => (row.FollowerId, row.FolloweeId),
            pair => new FollowRow { FollowerId = pair.Item1, FolloweeId = pair.Item2, CreatedAt = now });

        SyncPairTable(
            db.PageAdmins,
            _pages.SelectMany(p => p.AdminIds.Select(userId => (p.Id, userId))),
            row => (row.PageId, row.UserId),
            pair => new PageAdminRow { PageId = pair.Item1, UserId = pair.Item2 });

        SyncPairTable(
            db.PageFollowers,
            _pages.SelectMany(p => p.FollowerIds.Select(userId => (p.Id, userId))),
            row => (row.PageId, row.UserId),
            pair => new PageFollowerRow { PageId = pair.Item1, UserId = pair.Item2, FollowedAt = now });

        SyncCommunityMembers(db, now);
    }

    private static void SyncPairTable<TRow>(
        DbSet<TRow> table,
        IEnumerable<(string, string)> desiredPairs,
        Func<TRow, (string, string)> keyOf,
        Func<(string, string), TRow> createRow)
        where TRow : class
    {
        var desired = desiredPairs.ToHashSet();
        var existing = table.ToList();
        var existingKeys = existing.Select(keyOf).ToHashSet();

        foreach (var row in existing)
        {
            if (!desired.Contains(keyOf(row)))
            {
                table.Remove(row);
            }
        }

        foreach (var pair in desired)
        {
            if (!existingKeys.Contains(pair))
            {
                table.Add(createRow(pair));
            }
        }
    }

    private void SyncCommunityMembers(ChirpDbContext db, DateTimeOffset now)
    {
        var desired = new Dictionary<(string, string), string>();
        foreach (var community in _communities)
        {
            foreach (var userId in community.MemberIds)
            {
                desired[(community.Id, userId)] =
                    community.OwnerId == userId ? "Admin"
                    : community.ModeratorIds.Contains(userId) ? "Moderator"
                    : "Member";
            }
        }

        var existing = db.CommunityMembers.ToList();
        var existingKeys = existing.Select(m => (m.CommunityId, m.UserId)).ToHashSet();

        foreach (var row in existing)
        {
            if (desired.TryGetValue((row.CommunityId, row.UserId), out var role))
            {
                row.Role = role;
            }
            else
            {
                db.CommunityMembers.Remove(row);
            }
        }

        foreach (var (pair, role) in desired)
        {
            if (!existingKeys.Contains(pair))
            {
                db.CommunityMembers.Add(new CommunityMemberRow
                {
                    CommunityId = pair.Item1,
                    UserId = pair.Item2,
                    Role = role,
                    JoinedAt = now,
                });
            }
        }
    }

    private void SyncNotifications(ChirpDbContext db)
    {
        // The domain notification has no recipient yet; the seeded list
        // belongs to the demo user. Keep that mapping explicit here.
        var recipientId = FindUserById("user-1")?.Id ?? _users.FirstOrDefault()?.Id;
        if (recipientId is null)
        {
            return;
        }

        var existing = db.Notifications.ToDictionary(n => n.Id);
        foreach (var notification in _notifications)
        {
            if (!existing.TryGetValue(notification.Id, out var row))
            {
                row = new NotificationRow
                {
                    Id = notification.Id,
                    UserId = recipientId,
                    ActorId = notification.ActorId,
                    Text = notification.Text,
                };
                db.Notifications.Add(row);
            }

            row.ActorId = notification.ActorId;
            row.Text = notification.Text;
            row.CreatedAt = notification.CreatedAt;
            // IsRead is database-only state; never overwrite it here.
        }
    }

    private void SyncTrends(ChirpDbContext db)
    {
        var existing = db.Trends.ToDictionary(t => t.Tag);
        foreach (var trend in _trends)
        {
            if (!existing.TryGetValue(trend.Tag, out var row))
            {
                row = new TrendRow { Tag = trend.Tag };
                db.Trends.Add(row);
            }

            row.Posts = trend.Posts;
        }
    }
}
