/*
    Chirp - seed data (SQL Server / T-SQL)
    ======================================
    Mirrors the demo data seeded by InMemoryChirpStore.Seed() in
    src/Chirp.Core/ChirpStore.cs: 9 users, 18 timeline posts (3 replies),
    4 communities, 4 pages, 6 community posts, 5 page posts, 6 trends,
    5 notifications and the demo user's 3 follows.

    Run schema.sql first, then this file. Safe to re-run: rows are inserted
    only when their primary key is not already present.

    PASSWORD HASH PLACEHOLDER
    -------------------------
    Every seeded account shares the demo password, which the app stores only
    as a PBKDF2 hash generated at startup (PasswordHasher.Hash). A hash must
    never be committed to source control, so PasswordHash below is the
    placeholder '__PBKDF2_HASH__'. Before using this seed for a real login,
    generate a hash with the app's PasswordHasher and replace the placeholder
    (or register a fresh account through POST /api/auth/register).
*/

SET NOCOUNT ON;
GO

/* ------------------------------------------------------------------ Users */
INSERT INTO dbo.Users (Id, Name, Handle, Email, PasswordHash, AvatarColor, AvatarUrl, Bio, Verified, JoinedAt, Followers, Following)
SELECT v.Id, v.Name, v.Handle, v.Email, N'__PBKDF2_HASH__', v.AvatarColor, v.AvatarUrl, v.Bio, v.Verified, v.JoinedAt, v.Followers, v.Following
FROM (VALUES
    (N'user-1', N'Sandeep Saurav', N'sandeepsaurav92', N'demo@chirp.io',   N'#1d9bf0', N'https://sandeepsaurav92.github.io/chirp-dotnet-react/sandeep-avatar.jpg', N'Senior .NET developer building in public. C#, ASP.NET Core, Azure, React. Learning Docker and Kubernetes one post at a time.', 1, '2021-03-14', 1284, 342),
    (N'user-2', N'Maya Chen',      N'mayacodes',       N'maya@chirp.io',   N'#e0245e', NULL, N'Staff engineer. Distributed systems, event-driven architecture, and strong opinions about idempotency keys.', 1, '2019-06-02', 48210, 611),
    (N'user-3', N'Alex Rivera',    N'alexbuilds',      N'alex@chirp.io',   N'#17bf63', NULL, N'Indie hacker shipping a new side project every month. React, TypeScript, and too much coffee.', 0, '2020-11-21', 8930, 1204),
    (N'user-4', N'Ananya Rao',     N'ananyacodes',     N'ananya@chirp.io', N'#794bc4', NULL, N'.NET and Azure architect. I write about clean architecture, EF Core performance, and mentoring developers.', 1, '2018-01-30', 27450, 489),
    (N'user-5', N'Tom Becker',     N'tombeckerdev',    N'tom@chirp.io',    N'#f45d22', NULL, N'Backend developer in Berlin. Go, Postgres, and deleting code whenever possible.', 0, '2022-04-09', 3120, 856),
    (N'user-6', N'Sarah Kim',      N'sarahships',      N'sarah@chirp.io',  N'#ffad1f', NULL, N'Product engineer. Design systems, accessibility, and shipping small things often.', 1, '2017-09-17', 61980, 733),
    (N'user-7', N'David Osei',     N'davidosei',       N'david@chirp.io',  N'#00b8a9', NULL, N'DevOps engineer. Kubernetes, GitHub Actions, and automating anything I have to do twice.', 0, '2020-02-25', 5475, 402),
    (N'user-8', N'Lena Fischer',   N'lenafrontend',    N'lena@chirp.io',   N'#e1306c', NULL, N'Frontend developer. React, Vite, CSS that actually makes sense, and pixel-perfect UIs.', 0, '2021-08-05', 11260, 918),
    (N'user-9', N'Marcus Webb',    N'marcustrades',    N'marcus@chirp.io', N'#2f3336', NULL, N'Intraday trader and data nerd. Risk management first, screenshots second. Not financial advice.', 0, '2019-12-11', 19840, 264)
) AS v (Id, Name, Handle, Email, AvatarColor, AvatarUrl, Bio, Verified, JoinedAt, Followers, Following)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Users u WHERE u.Id = v.Id);
GO

/* ------------------------------------------------------------ Communities */
INSERT INTO dbo.Communities (Id, Name, Purpose, Rules, Category, AvatarColor, OwnerId, MemberCountBase)
SELECT v.Id, v.Name, v.Purpose, v.Rules, v.Category, v.AvatarColor, v.OwnerId, v.MemberCountBase
FROM (VALUES
    (N'community-1', N'DotNet Developers', N'C#, ASP.NET Core, EF Core and Azure: patterns, performance tips and career talk for .NET developers.', N'Be kind. No spam or job-board dumps. Share code, not screenshots of code.', N'Technology', N'#512bd4', N'user-4', 18400),
    (N'community-2', N'Intraday Traders India', N'Paper-trading journals, risk management and scanner ideas for Indian markets. Learning first, tips never.', N'No buy/sell tips. No profit screenshots without a journal. This is not financial advice.', N'Finance', N'#00ba7c', N'user-9', 32750),
    (N'community-3', N'Bengaluru Tech', N'Meetups, hiring, startups and tech life in Bengaluru.', N'Keep it local and friendly. Event posts must include date and area.', N'Local', N'#f45d22', N'user-3', 9120),
    (N'community-4', N'AI Builders', N'Building products with LLMs: RAG, agents, evals and the unglamorous plumbing that makes them work.', N'Show your evals. No hype without a demo or numbers.', N'Technology', N'#e0245e', N'user-2', 22140)
) AS v (Id, Name, Purpose, Rules, Category, AvatarColor, OwnerId, MemberCountBase)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Communities c WHERE c.Id = v.Id);
GO

/* Creator = Admin, plus members and moderators, matching the app seed. */
INSERT INTO dbo.CommunityMembers (CommunityId, UserId, Role)
SELECT v.CommunityId, v.UserId, v.Role
FROM (VALUES
    (N'community-1', N'user-4', N'Admin'),     (N'community-1', N'user-1', N'Member'),
    (N'community-1', N'user-2', N'Moderator'), (N'community-1', N'user-5', N'Member'),
    (N'community-2', N'user-9', N'Admin'),     (N'community-2', N'user-1', N'Member'),
    (N'community-2', N'user-3', N'Member'),
    (N'community-3', N'user-3', N'Admin'),     (N'community-3', N'user-8', N'Member'),
    (N'community-3', N'user-6', N'Moderator'),
    (N'community-4', N'user-2', N'Admin'),     (N'community-4', N'user-4', N'Member'),
    (N'community-4', N'user-7', N'Member'),    (N'community-4', N'user-6', N'Member')
) AS v (CommunityId, UserId, Role)
WHERE NOT EXISTS (SELECT 1 FROM dbo.CommunityMembers m
                  WHERE m.CommunityId = v.CommunityId AND m.UserId = v.UserId);
GO

/* ------------------------------------------------------------------ Pages */
INSERT INTO dbo.Pages (Id, Name, Handle, Category, Bio, AvatarColor, OwnerId, Verified, FollowerCountBase)
SELECT v.Id, v.Name, v.Handle, v.Category, v.Bio, v.AvatarColor, v.OwnerId, v.Verified, v.FollowerCountBase
FROM (VALUES
    (N'page-1', N'Sandeep Builds',      N'sandeepbuilds',     N'Creator',         N'Building in public: .NET, React and AI side projects, one shipped feature at a time.', N'#1d9bf0', N'user-1', 1, 4210),
    (N'page-2', N'DotNet Daily',        N'dotnetdaily',       N'Media',           N'One practical .NET tip every morning. ASP.NET Core, EF Core, Azure and performance.', N'#512bd4', N'user-4', 1, 86400),
    (N'page-3', N'Paper Trade Journal', N'papertradejournal', N'Finance creator', N'Daily paper-trading journal: entries, exits, mistakes and lessons. Education only, not advice.', N'#00ba7c', N'user-9', 0, 15320),
    (N'page-4', N'Frontend Weekly',     N'frontendweekly',    N'Media',           N'React, CSS and design systems: the best frontend reads and demos of the week.', N'#e1306c', N'user-8', 1, 42980)
) AS v (Id, Name, Handle, Category, Bio, AvatarColor, OwnerId, Verified, FollowerCountBase)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Pages p WHERE p.Id = v.Id);
GO

INSERT INTO dbo.PageAdmins (PageId, UserId)
SELECT v.PageId, v.UserId
FROM (VALUES
    (N'page-2', N'user-2'),
    (N'page-4', N'user-6')
) AS v (PageId, UserId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.PageAdmins a WHERE a.PageId = v.PageId AND a.UserId = v.UserId);
GO

INSERT INTO dbo.PageFollowers (PageId, UserId)
SELECT v.PageId, v.UserId
FROM (VALUES
    (N'page-1', N'user-2'), (N'page-1', N'user-3'),
    (N'page-2', N'user-1'), (N'page-2', N'user-2'), (N'page-2', N'user-5'),
    (N'page-3', N'user-1'),
    (N'page-4', N'user-6'), (N'page-4', N'user-3')
) AS v (PageId, UserId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.PageFollowers f WHERE f.PageId = v.PageId AND f.UserId = v.UserId);
GO

/* ------------------------------------------------------------------ Posts
   CreatedAt is relative to seed time, like the in-memory seed. Parents are
   inserted before replies so the ReplyToId foreign key holds.             */
DECLARE @Now DATETIMEOFFSET = SYSDATETIMEOFFSET();

INSERT INTO dbo.Posts (Id, AuthorId, Text, CreatedAt, Likes, Reposts, Replies, ReplyToId, CommunityId, PageId)
SELECT v.Id, v.AuthorId, v.Text, DATEADD(MINUTE, -v.MinutesAgo, @Now), v.Likes, v.Reposts, v.Replies, v.ReplyToId, v.CommunityId, v.PageId
FROM (VALUES
    (N'post-1',  N'user-2', N'Unpopular opinion: most microservices problems are actually just distributed monolith problems. Split by business capability, not by table. #SystemDesign', 14, 842, 96, 57, NULL, NULL, NULL),
    (N'post-2',  N'user-1', N'Day 12 of learning Docker: my ASP.NET Core API now builds in a multi-stage Dockerfile and the final image is under 200 MB. Small wins count. #BuildInPublic #DotNet', 32, 214, 18, 23, NULL, NULL, NULL),
    (N'post-3',  N'user-4', N'EF Core tip: AsNoTracking() on read-only queries can cut memory allocations dramatically. Measure first, then optimise. #DotNet #EFCore', 58, 1204, 187, 64, NULL, NULL, NULL),
    (N'post-4',  N'user-3', N'Shipped my 6th side project this year. Revenue so far: $0. Lessons learned: priceless. The compounding effect of shipping is real.', 95, 356, 21, 41, NULL, NULL, NULL),
    (N'post-5',  N'user-6', N'Accessibility is not a feature you add at the end. Keyboard navigation, focus states, and contrast belong in the first design review, not the last sprint.', 130, 2310, 412, 98, NULL, NULL, NULL),
    (N'post-7',  N'user-9', N'Paper trading journal, week 4: win rate means nothing without position sizing. A 60% win rate with a 1:1 reward-to-risk still loses after costs. Protect capital first.', 175, 489, 63, 72, NULL, NULL, NULL),
    (N'post-8',  N'user-8', N'Vite cold start in 300ms still feels like magic after years of webpack. Frontend tooling has genuinely never been better. #ReactJS', 220, 764, 58, 44, NULL, NULL, NULL),
    (N'post-9',  N'user-7', N'Your CI pipeline is a product too. If developers do not trust it, they will merge around it. Fast, deterministic, and boring is the goal. #DevOps', 285, 932, 121, 39, NULL, NULL, NULL),
    (N'post-10', N'user-5', N'Deleted 4,000 lines of code today and the test suite stayed green. Best pull request I have opened all year.', 340, 1875, 203, 87, NULL, NULL, NULL),
    (N'post-11', N'user-4', N'Clean architecture is not about folders. It is about which direction your dependencies point. If your domain references your database, the folders will not save you. #DotNet', 430, 1543, 264, 112, NULL, NULL, NULL),
    (N'post-13', N'user-2', N'Every senior engineer I know has a folder of notes called something like ''things that broke in production''. Write yours down. Future you says thanks.', 520, 3210, 518, 143, NULL, NULL, NULL),
    (N'post-14', N'user-3', N'Hot take: your portfolio project does not need a database. An in-memory store behind a clean interface shows the architecture better than a half-configured ORM.', 640, 427, 35, 66, NULL, NULL, NULL),
    (N'post-15', N'user-6', N'Design systems fail when they are treated as component libraries. The tokens, the documentation, and the governance are the actual product.', 780, 1108, 176, 52, NULL, NULL, NULL),
    (N'post-16', N'user-9', N'The market does not care about your entry. It cares about your exit plan. Write the stop-loss before you place the trade, every single time. #Trading', 930, 673, 88, 59, NULL, NULL, NULL),
    (N'post-17', N'user-8', N'CSS container queries changed how I build cards. The component now responds to its own space, not the viewport. This is how it always should have worked.', 1150, 894, 97, 38, NULL, NULL, NULL)
) AS v (Id, AuthorId, Text, MinutesAgo, Likes, Reposts, Replies, ReplyToId, CommunityId, PageId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Posts p WHERE p.Id = v.Id);

INSERT INTO dbo.Posts (Id, AuthorId, Text, CreatedAt, Likes, Reposts, Replies, ReplyToId, CommunityId, PageId)
SELECT v.Id, v.AuthorId, v.Text, DATEADD(MINUTE, -v.MinutesAgo, @Now), v.Likes, v.Reposts, v.Replies, v.ReplyToId, v.CommunityId, v.PageId
FROM (VALUES
    (N'post-6',  N'user-1', N'That is exactly why I profile before I refactor now. Half my ''slow API'' problems turned out to be one N+1 query hiding in a loop.', 118, 96, 4, 6, N'post-3', NULL, NULL),
    (N'post-12', N'user-1', N'I agree, and I would add: start with a modular monolith. You can always extract a service later, but un-splitting a distributed system is a nightmare.', 402, 158, 9, 14, N'post-1', NULL, NULL),
    (N'post-18', N'user-1', N'Strongly agree. My rule now: if I cannot explain the exit in one sentence, I do not take the trade. Journaling every paper trade until it becomes habit.', 905, 121, 7, 9, N'post-16', NULL, NULL),
    (N'cpost-1', N'user-4', N'Weekly thread: what is one EF Core query you optimised recently, and what did the numbers look like before and after?', 45, 312, 28, 74, NULL, N'community-1', NULL),
    (N'cpost-2', N'user-1', N'Moved my API to minimal APIs for the small endpoints and kept controllers for the big ones. Honestly the mix reads better than either alone.', 190, 148, 11, 19, NULL, N'community-1', NULL),
    (N'cpost-3', N'user-9', N'Journal rule for this week: no trade without a written exit. Paper only until the journal shows 50 disciplined trades.', 80, 264, 19, 41, NULL, N'community-2', NULL),
    (N'cpost-4', N'user-1', N'Backtested my first-candle scanner again. Win rate alone lied; after costs it needs position sizing to survive. Journal updated.', 300, 97, 6, 23, NULL, N'community-2', NULL),
    (N'cpost-5', N'user-3', N'Bengaluru builders: small meetup this Saturday near Indiranagar. Bring one thing you shipped this month, demos over slides.', 150, 186, 24, 37, NULL, N'community-3', NULL),
    (N'cpost-6', N'user-2', N'Our RAG eval set caught a regression that vibes never would. 200 labelled questions, run on every prompt change. Boring and priceless.', 65, 428, 51, 62, NULL, N'community-4', NULL),
    (N'ppost-1', N'user-1', N'New on the channel: I added Communities and Pages to Chirp, my social app built with ASP.NET Core and React. Roles, feeds and all.', 25, 176, 14, 21, NULL, NULL, N'page-1'),
    (N'ppost-2', N'user-1', N'Build log: JWT auth, Google sign-in, welcome email, and now community timelines. Small features, shipped weekly.', 1440, 231, 18, 26, NULL, NULL, N'page-1'),
    (N'ppost-3', N'user-4', N'Tip of the day: AsNoTracking plus projection to DTOs. Let the database do the shaping, not your memory.', 55, 914, 132, 48, NULL, NULL, N'page-2'),
    (N'ppost-4', N'user-9', N'Day 20 of the paper journal: two trades, both planned, both small. Boring is the strategy working.', 210, 342, 27, 39, NULL, NULL, N'page-3'),
    (N'ppost-5', N'user-8', N'This week: container queries in production, a design-token cleanup that deleted 900 lines, and one very good CSS talk.', 420, 587, 74, 33, NULL, NULL, N'page-4')
) AS v (Id, AuthorId, Text, MinutesAgo, Likes, Reposts, Replies, ReplyToId, CommunityId, PageId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Posts p WHERE p.Id = v.Id);
GO

/* ------------------------------------------------- Follows / trends / notifications */
INSERT INTO dbo.Follows (FollowerId, FolloweeId)
SELECT v.FollowerId, v.FolloweeId
FROM (VALUES
    (N'user-1', N'user-2'),  -- demo user follows Maya Chen
    (N'user-1', N'user-4'),  -- ... Ananya Rao
    (N'user-1', N'user-6')   -- ... and Sarah Kim
) AS v (FollowerId, FolloweeId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Follows f
                  WHERE f.FollowerId = v.FollowerId AND f.FolloweeId = v.FolloweeId);
GO

INSERT INTO dbo.Trends (Tag, Posts)
SELECT v.Tag, v.Posts
FROM (VALUES
    (N'#DotNet', 48200), (N'#BuildInPublic', 31500), (N'#ReactJS', 96400),
    (N'#Azure', 27800),  (N'#Trading', 112300),    (N'#OpenSource', 53900)
) AS v (Tag, Posts)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Trends t WHERE t.Tag = v.Tag);
GO

DECLARE @Now2 DATETIMEOFFSET = SYSDATETIMEOFFSET();

INSERT INTO dbo.Notifications (Id, UserId, ActorId, Text, CreatedAt)
SELECT v.Id, N'user-1', v.ActorId, v.Text, DATEADD(MINUTE, -v.MinutesAgo, @Now2)
FROM (VALUES
    (N'notification-1', N'user-2', N'Maya Chen liked your post about learning Docker.', 21),
    (N'notification-2', N'user-4', N'Ananya Rao replied to your post: "Great progress. Next step: health checks in compose."', 47),
    (N'notification-3', N'user-3', N'Alex Rivera started following you.', 180),
    (N'notification-4', N'user-6', N'Sarah Kim reposted your post about paper trading.', 420),
    (N'notification-5', N'user-9', N'Marcus Webb mentioned you: "@sandeepsaurav92 this journaling approach is exactly right."', 1560)
) AS v (Id, ActorId, Text, MinutesAgo)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Notifications n WHERE n.Id = v.Id);
GO
