/*
    Chirp - SQL Server (T-SQL) schema
    ==================================
    The running demo uses an in-memory store (InMemoryChirpStore) behind the
    IChirpStore interface, so it can be hosted for free and resets on restart.
    This script is the production-shaped relational design for the same model:
    run it on SQL Server, then seed.sql, and an EF Core DbContext can replace
    the in-memory store without changing any service or controller.

    Conventions:
      - NVARCHAR ids keep the demo's readable ids (user-1, post-1, ...).
        In production these would normally be UNIQUEIDENTIFIER / BIGINT IDENTITY.
      - Counts shown in the UI (likes, followers, ...) are stored as columns
        for cheap reads and kept in sync by the toggle tables next to them,
        mirroring how PostEntity/UserEntity carry counts today.
      - MemberCountBase / FollowerCountBase are display offsets so seeded
        communities and pages look established; real rows add on top.
*/

SET NOCOUNT ON;
GO

/* ------------------------------------------------------------------ Users */
CREATE TABLE dbo.Users
(
    Id            NVARCHAR(64)  NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    Name          NVARCHAR(100) NOT NULL,
    Handle        NVARCHAR(15)  NOT NULL,   -- without '@', 3-15 chars
    Email         NVARCHAR(256) NOT NULL,
    -- PBKDF2 hash (see PasswordHasher). Empty string for Google-only accounts.
    PasswordHash  NVARCHAR(512) NOT NULL CONSTRAINT DF_Users_PasswordHash DEFAULT N'',
    AvatarColor   NVARCHAR(9)   NOT NULL,
    AvatarUrl     NVARCHAR(MAX) NULL,       -- profile photo: URL or base64 data URL
    Location      NVARCHAR(100) NULL,
    Website       NVARCHAR(200) NULL,
    Bio           NVARCHAR(300) NOT NULL CONSTRAINT DF_Users_Bio DEFAULT N'',
    Verified      BIT           NOT NULL CONSTRAINT DF_Users_Verified DEFAULT 0,
    JoinedAt      DATETIMEOFFSET NOT NULL CONSTRAINT DF_Users_JoinedAt DEFAULT SYSDATETIMEOFFSET(),
    Followers     INT           NOT NULL CONSTRAINT DF_Users_Followers DEFAULT 0,
    Following     INT           NOT NULL CONSTRAINT DF_Users_Following DEFAULT 0,
    CONSTRAINT UQ_Users_Handle UNIQUE (Handle),
    CONSTRAINT UQ_Users_Email  UNIQUE (Email),
    CONSTRAINT CK_Users_Handle_Length CHECK (LEN(Handle) BETWEEN 3 AND 15)
);
GO

/* ------------------------------------------------------------ Communities */
CREATE TABLE dbo.Communities
(
    Id              NVARCHAR(64)  NOT NULL CONSTRAINT PK_Communities PRIMARY KEY,
    Name            NVARCHAR(100) NOT NULL,
    Purpose         NVARCHAR(500) NOT NULL,
    Rules           NVARCHAR(1000) NOT NULL CONSTRAINT DF_Communities_Rules DEFAULT N'',
    Category        NVARCHAR(50)  NOT NULL,
    AvatarColor     NVARCHAR(9)   NOT NULL,
    OwnerId         NVARCHAR(64)  NOT NULL
        CONSTRAINT FK_Communities_Owner FOREIGN KEY REFERENCES dbo.Users (Id),
    CreatedAt       DATETIMEOFFSET NOT NULL CONSTRAINT DF_Communities_CreatedAt DEFAULT SYSDATETIMEOFFSET(),
    MemberCountBase INT           NOT NULL CONSTRAINT DF_Communities_MemberCountBase DEFAULT 0
);
GO

CREATE TABLE dbo.CommunityMembers
(
    CommunityId NVARCHAR(64) NOT NULL
        CONSTRAINT FK_CommunityMembers_Community FOREIGN KEY REFERENCES dbo.Communities (Id),
    UserId      NVARCHAR(64) NOT NULL
        CONSTRAINT FK_CommunityMembers_User FOREIGN KEY REFERENCES dbo.Users (Id),
    -- 'Admin' (the creator), 'Moderator' or 'Member'
    Role        NVARCHAR(20) NOT NULL CONSTRAINT DF_CommunityMembers_Role DEFAULT N'Member',
    JoinedAt    DATETIMEOFFSET NOT NULL CONSTRAINT DF_CommunityMembers_JoinedAt DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT PK_CommunityMembers PRIMARY KEY (CommunityId, UserId),
    CONSTRAINT CK_CommunityMembers_Role CHECK (Role IN (N'Admin', N'Moderator', N'Member'))
);
GO

CREATE INDEX IX_CommunityMembers_UserId ON dbo.CommunityMembers (UserId);
GO

/* ------------------------------------------------------------------ Pages */
CREATE TABLE dbo.Pages
(
    Id                NVARCHAR(64)  NOT NULL CONSTRAINT PK_Pages PRIMARY KEY,
    Name              NVARCHAR(100) NOT NULL,
    Handle            NVARCHAR(30)  NOT NULL,  -- unique across pages AND users (enforced in service layer)
    Category          NVARCHAR(50)  NOT NULL,
    Bio               NVARCHAR(300) NOT NULL CONSTRAINT DF_Pages_Bio DEFAULT N'',
    AvatarColor       NVARCHAR(9)   NOT NULL,
    OwnerId           NVARCHAR(64)  NOT NULL
        CONSTRAINT FK_Pages_Owner FOREIGN KEY REFERENCES dbo.Users (Id),
    Verified          BIT           NOT NULL CONSTRAINT DF_Pages_Verified DEFAULT 0,
    CreatedAt         DATETIMEOFFSET NOT NULL CONSTRAINT DF_Pages_CreatedAt DEFAULT SYSDATETIMEOFFSET(),
    FollowerCountBase INT           NOT NULL CONSTRAINT DF_Pages_FollowerCountBase DEFAULT 0,
    CONSTRAINT UQ_Pages_Handle UNIQUE (Handle)
);
GO

CREATE TABLE dbo.PageAdmins
(
    PageId NVARCHAR(64) NOT NULL
        CONSTRAINT FK_PageAdmins_Page FOREIGN KEY REFERENCES dbo.Pages (Id),
    UserId NVARCHAR(64) NOT NULL
        CONSTRAINT FK_PageAdmins_User FOREIGN KEY REFERENCES dbo.Users (Id),
    CONSTRAINT PK_PageAdmins PRIMARY KEY (PageId, UserId)
);
GO

CREATE TABLE dbo.PageFollowers
(
    PageId     NVARCHAR(64) NOT NULL
        CONSTRAINT FK_PageFollowers_Page FOREIGN KEY REFERENCES dbo.Pages (Id),
    UserId     NVARCHAR(64) NOT NULL
        CONSTRAINT FK_PageFollowers_User FOREIGN KEY REFERENCES dbo.Users (Id),
    FollowedAt DATETIMEOFFSET NOT NULL CONSTRAINT DF_PageFollowers_FollowedAt DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT PK_PageFollowers PRIMARY KEY (PageId, UserId)
);
GO

CREATE INDEX IX_PageFollowers_UserId ON dbo.PageFollowers (UserId);
GO

/* ------------------------------------------------------------------ Posts */
CREATE TABLE dbo.Posts
(
    Id          NVARCHAR(64)  NOT NULL CONSTRAINT PK_Posts PRIMARY KEY,
    AuthorId    NVARCHAR(64)  NOT NULL
        CONSTRAINT FK_Posts_Author FOREIGN KEY REFERENCES dbo.Users (Id),
    Text        NVARCHAR(280) NOT NULL,
    CreatedAt   DATETIMEOFFSET NOT NULL CONSTRAINT DF_Posts_CreatedAt DEFAULT SYSDATETIMEOFFSET(),
    Likes       INT           NOT NULL CONSTRAINT DF_Posts_Likes DEFAULT 0,
    Reposts     INT           NOT NULL CONSTRAINT DF_Posts_Reposts DEFAULT 0,
    Replies     INT           NOT NULL CONSTRAINT DF_Posts_Replies DEFAULT 0,
    -- Set when this post is a reply to another post.
    ReplyToId   NVARCHAR(64)  NULL
        CONSTRAINT FK_Posts_ReplyTo FOREIGN KEY REFERENCES dbo.Posts (Id),
    -- Set when the post belongs to a community timeline (excluded from main timeline).
    CommunityId NVARCHAR(64)  NULL
        CONSTRAINT FK_Posts_Community FOREIGN KEY REFERENCES dbo.Communities (Id),
    -- Set when the post was published as a brand/creator page.
    PageId      NVARCHAR(64)  NULL
        CONSTRAINT FK_Posts_Page FOREIGN KEY REFERENCES dbo.Pages (Id),
    CONSTRAINT CK_Posts_Text_Length CHECK (LEN(Text) BETWEEN 1 AND 280),
    CONSTRAINT CK_Posts_OneAudience CHECK (CommunityId IS NULL OR PageId IS NULL)
);
GO

-- Timeline: newest first. Community/page timelines: same, per audience.
CREATE INDEX IX_Posts_CreatedAt   ON dbo.Posts (CreatedAt DESC);
CREATE INDEX IX_Posts_AuthorId    ON dbo.Posts (AuthorId, CreatedAt DESC);
CREATE INDEX IX_Posts_ReplyToId   ON dbo.Posts (ReplyToId, CreatedAt);
CREATE INDEX IX_Posts_CommunityId ON dbo.Posts (CommunityId, CreatedAt DESC);
CREATE INDEX IX_Posts_PageId      ON dbo.Posts (PageId, CreatedAt DESC);
GO

/* ------------------------------------------------- Likes / reposts / follows
   Toggle tables: one row per user per target. The row's existence is the
   likedByMe / repostedByMe / followedByMe flag; the count columns on Posts
   and Users are incremented/decremented in the same transaction.          */
CREATE TABLE dbo.PostLikes
(
    PostId    NVARCHAR(64) NOT NULL
        CONSTRAINT FK_PostLikes_Post FOREIGN KEY REFERENCES dbo.Posts (Id),
    UserId    NVARCHAR(64) NOT NULL
        CONSTRAINT FK_PostLikes_User FOREIGN KEY REFERENCES dbo.Users (Id),
    CreatedAt DATETIMEOFFSET NOT NULL CONSTRAINT DF_PostLikes_CreatedAt DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT PK_PostLikes PRIMARY KEY (PostId, UserId)
);
GO

CREATE TABLE dbo.PostReposts
(
    PostId    NVARCHAR(64) NOT NULL
        CONSTRAINT FK_PostReposts_Post FOREIGN KEY REFERENCES dbo.Posts (Id),
    UserId    NVARCHAR(64) NOT NULL
        CONSTRAINT FK_PostReposts_User FOREIGN KEY REFERENCES dbo.Users (Id),
    CreatedAt DATETIMEOFFSET NOT NULL CONSTRAINT DF_PostReposts_CreatedAt DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT PK_PostReposts PRIMARY KEY (PostId, UserId)
);
GO

CREATE TABLE dbo.Follows
(
    FollowerId NVARCHAR(64) NOT NULL
        CONSTRAINT FK_Follows_Follower FOREIGN KEY REFERENCES dbo.Users (Id),
    FolloweeId NVARCHAR(64) NOT NULL
        CONSTRAINT FK_Follows_Followee FOREIGN KEY REFERENCES dbo.Users (Id),
    CreatedAt  DATETIMEOFFSET NOT NULL CONSTRAINT DF_Follows_CreatedAt DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT PK_Follows PRIMARY KEY (FollowerId, FolloweeId),
    CONSTRAINT CK_Follows_NotSelf CHECK (FollowerId <> FolloweeId)
);
GO

CREATE INDEX IX_Follows_FolloweeId ON dbo.Follows (FolloweeId);
GO

/* ------------------------------------------------------------ Notifications */
CREATE TABLE dbo.Notifications
(
    Id          NVARCHAR(64)   NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
    -- Recipient. The in-memory demo keeps a single list for the demo user;
    -- a real database needs the owner column.
    UserId      NVARCHAR(64)   NOT NULL
        CONSTRAINT FK_Notifications_User FOREIGN KEY REFERENCES dbo.Users (Id),
    ActorId     NVARCHAR(64)   NOT NULL
        CONSTRAINT FK_Notifications_Actor FOREIGN KEY REFERENCES dbo.Users (Id),
    Text        NVARCHAR(500)  NOT NULL,
    CreatedAt   DATETIMEOFFSET NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT SYSDATETIMEOFFSET(),
    IsRead      BIT            NOT NULL CONSTRAINT DF_Notifications_IsRead DEFAULT 0
);
GO

CREATE INDEX IX_Notifications_UserId ON dbo.Notifications (UserId, CreatedAt DESC);
GO

/* ------------------------------------------------------------------ Trends */
CREATE TABLE dbo.Trends
(
    Tag   NVARCHAR(100) NOT NULL CONSTRAINT PK_Trends PRIMARY KEY,
    Posts INT           NOT NULL CONSTRAINT DF_Trends_Posts DEFAULT 0
);
GO

/* ----------------------------------------------------- Password reset tokens
   Only the hash of the token is stored (see AuthService.ResetTokenRecord):
   tokens expire after 1 hour and are single-use (UsedAt).                  */
CREATE TABLE dbo.PasswordResetTokens
(
    Id        BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PasswordResetTokens PRIMARY KEY,
    UserId    NVARCHAR(64)   NOT NULL
        CONSTRAINT FK_PasswordResetTokens_User FOREIGN KEY REFERENCES dbo.Users (Id),
    TokenHash NVARCHAR(512)  NOT NULL,
    ExpiresAt DATETIMEOFFSET NOT NULL,
    UsedAt    DATETIMEOFFSET NULL,
    CreatedAt DATETIMEOFFSET NOT NULL CONSTRAINT DF_PasswordResetTokens_CreatedAt DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT UQ_PasswordResetTokens_TokenHash UNIQUE (TokenHash)
);
GO

CREATE INDEX IX_PasswordResetTokens_UserId ON dbo.PasswordResetTokens (UserId);
GO
