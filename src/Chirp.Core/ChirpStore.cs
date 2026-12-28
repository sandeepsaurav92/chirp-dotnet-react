namespace Chirp.Core;

/// <summary>
/// Storage abstraction for Chirp. The demo ships an in-memory implementation;
/// a database-backed implementation could replace it without touching services.
/// </summary>
public interface IChirpStore
{
    /// <summary>Lock guarding all collections. Services lock on this for every read/write.</summary>
    object SyncRoot { get; }

    IReadOnlyList<UserEntity> Users { get; }
    IReadOnlyList<PostEntity> Posts { get; }
    IReadOnlyList<TrendEntity> Trends { get; }
    IReadOnlyList<NotificationEntity> Notifications { get; }

    UserEntity? FindUserById(string id);
    UserEntity? FindUserByHandle(string handle);
    UserEntity? FindUserByEmail(string email);
    PostEntity? FindPost(string id);
    void AddPost(PostEntity post);
    void AddUser(UserEntity user);

    bool IsFollowing(string followerId, string followeeId);
    void SetFollowing(string followerId, string followeeId, bool following);
}

/// <summary>
/// Thread-safe in-memory store seeded with demo users, posts, trends and notifications.
/// Data resets whenever the process restarts, which is fine for a portfolio demo.
/// </summary>
public sealed class InMemoryChirpStore : IChirpStore
{
    private readonly List<UserEntity> _users = new();
    private readonly List<PostEntity> _posts = new();
    private readonly List<TrendEntity> _trends = new();
    private readonly List<NotificationEntity> _notifications = new();
    private readonly HashSet<(string FollowerId, string FolloweeId)> _follows = new();

    public object SyncRoot { get; } = new();
    public IReadOnlyList<UserEntity> Users => _users;
    public IReadOnlyList<PostEntity> Posts => _posts;
    public IReadOnlyList<TrendEntity> Trends => _trends;
    public IReadOnlyList<NotificationEntity> Notifications => _notifications;

    public InMemoryChirpStore()
    {
        Seed();
    }

    public UserEntity? FindUserById(string id) =>
        _users.FirstOrDefault(u => string.Equals(u.Id, id, StringComparison.Ordinal));

    public UserEntity? FindUserByHandle(string handle)
    {
        var normalized = NormalizeHandle(handle);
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

    public static string NormalizeHandle(string handle) =>
        handle.Trim().TrimStart('@');

    private void Seed()
    {
        var now = DateTimeOffset.UtcNow;
        // Seeded accounts share the demo password, stored only as a PBKDF2 hash.
        var demoPasswordHash = PasswordHasher.Hash("demo1234");

        _users.AddRange(new[]
        {
            new UserEntity
            {
                Id = "user-1", Name = "Sandeep Saurav", Handle = "sandeepsaurav92",
                Email = "demo@xclone.io", PasswordHash = demoPasswordHash, AvatarColor = "#1d9bf0",
                Bio = "Senior .NET developer building in public. C#, ASP.NET Core, Azure, React. Learning Docker and Kubernetes one post at a time.",
                Verified = true, JoinedAt = new DateTimeOffset(2021, 3, 14, 0, 0, 0, TimeSpan.Zero),
                Followers = 1284, Following = 342,
            },
            new UserEntity
            {
                Id = "user-2", Name = "Maya Chen", Handle = "mayacodes",
                Email = "maya@xclone.io", PasswordHash = demoPasswordHash, AvatarColor = "#e0245e",
                Bio = "Staff engineer. Distributed systems, event-driven architecture, and strong opinions about idempotency keys.",
                Verified = true, JoinedAt = new DateTimeOffset(2019, 6, 2, 0, 0, 0, TimeSpan.Zero),
                Followers = 48210, Following = 611,
            },
            new UserEntity
            {
                Id = "user-3", Name = "Alex Rivera", Handle = "alexbuilds",
                Email = "alex@xclone.io", PasswordHash = demoPasswordHash, AvatarColor = "#17bf63",
                Bio = "Indie hacker shipping a new side project every month. React, TypeScript, and too much coffee.",
                Verified = false, JoinedAt = new DateTimeOffset(2020, 11, 21, 0, 0, 0, TimeSpan.Zero),
                Followers = 8930, Following = 1204,
            },
            new UserEntity
            {
                Id = "user-4", Name = "Ananya Rao", Handle = "ananyacodes",
                Email = "ananya@xclone.io", PasswordHash = demoPasswordHash, AvatarColor = "#794bc4",
                Bio = ".NET and Azure architect. I write about clean architecture, EF Core performance, and mentoring developers.",
                Verified = true, JoinedAt = new DateTimeOffset(2018, 1, 30, 0, 0, 0, TimeSpan.Zero),
                Followers = 27450, Following = 489,
            },
            new UserEntity
            {
                Id = "user-5", Name = "Tom Becker", Handle = "tombeckerdev",
                Email = "tom@xclone.io", PasswordHash = demoPasswordHash, AvatarColor = "#f45d22",
                Bio = "Backend developer in Berlin. Go, Postgres, and deleting code whenever possible.",
                Verified = false, JoinedAt = new DateTimeOffset(2022, 4, 9, 0, 0, 0, TimeSpan.Zero),
                Followers = 3120, Following = 856,
            },
            new UserEntity
            {
                Id = "user-6", Name = "Sarah Kim", Handle = "sarahships",
                Email = "sarah@xclone.io", PasswordHash = demoPasswordHash, AvatarColor = "#ffad1f",
                Bio = "Product engineer. Design systems, accessibility, and shipping small things often.",
                Verified = true, JoinedAt = new DateTimeOffset(2017, 9, 17, 0, 0, 0, TimeSpan.Zero),
                Followers = 61980, Following = 733,
            },
            new UserEntity
            {
                Id = "user-7", Name = "David Osei", Handle = "davidosei",
                Email = "david@xclone.io", PasswordHash = demoPasswordHash, AvatarColor = "#00b8a9",
                Bio = "DevOps engineer. Kubernetes, GitHub Actions, and automating anything I have to do twice.",
                Verified = false, JoinedAt = new DateTimeOffset(2020, 2, 25, 0, 0, 0, TimeSpan.Zero),
                Followers = 5475, Following = 402,
            },
            new UserEntity
            {
                Id = "user-8", Name = "Lena Fischer", Handle = "lenafrontend",
                Email = "lena@xclone.io", PasswordHash = demoPasswordHash, AvatarColor = "#e1306c",
                Bio = "Frontend developer. React, Vite, CSS that actually makes sense, and pixel-perfect UIs.",
                Verified = false, JoinedAt = new DateTimeOffset(2021, 8, 5, 0, 0, 0, TimeSpan.Zero),
                Followers = 11260, Following = 918,
            },
            new UserEntity
            {
                Id = "user-9", Name = "Marcus Webb", Handle = "marcustrades",
                Email = "marcus@xclone.io", PasswordHash = demoPasswordHash, AvatarColor = "#2f3336",
                Bio = "Intraday trader and data nerd. Risk management first, screenshots second. Not financial advice.",
                Verified = false, JoinedAt = new DateTimeOffset(2019, 12, 11, 0, 0, 0, TimeSpan.Zero),
                Followers = 19840, Following = 264,
            },
        });

        string IdOf(string handle) => _users.First(u => u.Handle == handle).Id;

        PostEntity Post(string id, string handle, string text, double minutesAgo,
            int likes, int reposts, int replies, string? replyToId = null) => new()
            {
                Id = id,
                AuthorId = IdOf(handle),
                Text = text,
                CreatedAt = now.AddMinutes(-minutesAgo),
                Likes = likes,
                Reposts = reposts,
                Replies = replies,
                ReplyToId = replyToId,
            };

        // 18 seeded posts. Three of them are replies so reply threads have content.
        _posts.AddRange(new[]
        {
            Post("post-1", "mayacodes",
                "Unpopular opinion: most microservices problems are actually just distributed monolith problems. Split by business capability, not by table. #SystemDesign",
                14, 842, 96, 57),
            Post("post-2", "sandeepsaurav92",
                "Day 12 of learning Docker: my ASP.NET Core API now builds in a multi-stage Dockerfile and the final image is under 200 MB. Small wins count. #BuildInPublic #DotNet",
                32, 214, 18, 23),
            Post("post-3", "ananyacodes",
                "EF Core tip: AsNoTracking() on read-only queries can cut memory allocations dramatically. Measure first, then optimise. #DotNet #EFCore",
                58, 1204, 187, 64),
            Post("post-4", "alexbuilds",
                "Shipped my 6th side project this year. Revenue so far: $0. Lessons learned: priceless. The compounding effect of shipping is real.",
                95, 356, 21, 41),
            Post("post-5", "sarahships",
                "Accessibility is not a feature you add at the end. Keyboard navigation, focus states, and contrast belong in the first design review, not the last sprint.",
                130, 2310, 412, 98),
            Post("post-6", "sandeepsaurav92",
                "That is exactly why I profile before I refactor now. Half my 'slow API' problems turned out to be one N+1 query hiding in a loop.",
                118, 96, 4, 6, replyToId: "post-3"),
            Post("post-7", "marcustrades",
                "Paper trading journal, week 4: win rate means nothing without position sizing. A 60% win rate with a 1:1 reward-to-risk still loses after costs. Protect capital first.",
                175, 489, 63, 72),
            Post("post-8", "lenafrontend",
                "Vite cold start in 300ms still feels like magic after years of webpack. Frontend tooling has genuinely never been better. #ReactJS",
                220, 764, 58, 44),
            Post("post-9", "davidosei",
                "Your CI pipeline is a product too. If developers do not trust it, they will merge around it. Fast, deterministic, and boring is the goal. #DevOps",
                285, 932, 121, 39),
            Post("post-10", "tombeckerdev",
                "Deleted 4,000 lines of code today and the test suite stayed green. Best pull request I have opened all year.",
                340, 1875, 203, 87),
            Post("post-11", "ananyacodes",
                "Clean architecture is not about folders. It is about which direction your dependencies point. If your domain references your database, the folders will not save you. #DotNet",
                430, 1543, 264, 112),
            Post("post-12", "sandeepsaurav92",
                "I agree, and I would add: start with a modular monolith. You can always extract a service later, but un-splitting a distributed system is a nightmare.",
                402, 158, 9, 14, replyToId: "post-1"),
            Post("post-13", "mayacodes",
                "Every senior engineer I know has a folder of notes called something like 'things that broke in production'. Write yours down. Future you says thanks.",
                520, 3210, 518, 143),
            Post("post-14", "alexbuilds",
                "Hot take: your portfolio project does not need a database. An in-memory store behind a clean interface shows the architecture better than a half-configured ORM.",
                640, 427, 35, 66),
            Post("post-15", "sarahships",
                "Design systems fail when they are treated as component libraries. The tokens, the documentation, and the governance are the actual product.",
                780, 1108, 176, 52),
            Post("post-16", "marcustrades",
                "The market does not care about your entry. It cares about your exit plan. Write the stop-loss before you place the trade, every single time. #Trading",
                930, 673, 88, 59),
            Post("post-17", "lenafrontend",
                "CSS container queries changed how I build cards. The component now responds to its own space, not the viewport. This is how it always should have worked.",
                1150, 894, 97, 38),
            Post("post-18", "sandeepsaurav92",
                "Strongly agree. My rule now: if I cannot explain the exit in one sentence, I do not take the trade. Journaling every paper trade until it becomes habit.",
                905, 121, 7, 9, replyToId: "post-16"),
        });

        _trends.AddRange(new[]
        {
            new TrendEntity { Tag = "#DotNet", Posts = 48200 },
            new TrendEntity { Tag = "#BuildInPublic", Posts = 31500 },
            new TrendEntity { Tag = "#ReactJS", Posts = 96400 },
            new TrendEntity { Tag = "#Azure", Posts = 27800 },
            new TrendEntity { Tag = "#Trading", Posts = 112300 },
            new TrendEntity { Tag = "#OpenSource", Posts = 53900 },
        });

        _notifications.AddRange(new[]
        {
            new NotificationEntity
            {
                Id = "notification-1", ActorId = IdOf("mayacodes"),
                Text = "Maya Chen liked your post about learning Docker.",
                CreatedAt = now.AddMinutes(-21),
            },
            new NotificationEntity
            {
                Id = "notification-2", ActorId = IdOf("ananyacodes"),
                Text = "Ananya Rao replied to your post: \"Great progress. Next step: health checks in compose.\"",
                CreatedAt = now.AddMinutes(-47),
            },
            new NotificationEntity
            {
                Id = "notification-3", ActorId = IdOf("alexbuilds"),
                Text = "Alex Rivera started following you.",
                CreatedAt = now.AddHours(-3),
            },
            new NotificationEntity
            {
                Id = "notification-4", ActorId = IdOf("sarahships"),
                Text = "Sarah Kim reposted your post about paper trading.",
                CreatedAt = now.AddHours(-7),
            },
            new NotificationEntity
            {
                Id = "notification-5", ActorId = IdOf("marcustrades"),
                Text = "Marcus Webb mentioned you: \"@sandeepsaurav92 this journaling approach is exactly right.\"",
                CreatedAt = now.AddHours(-26),
            },
        });

        // The demo user already follows three accounts, so suggestions exclude them.
        _follows.Add(("user-1", IdOf("mayacodes")));
        _follows.Add(("user-1", IdOf("ananyacodes")));
        _follows.Add(("user-1", IdOf("sarahships")));
    }
}
