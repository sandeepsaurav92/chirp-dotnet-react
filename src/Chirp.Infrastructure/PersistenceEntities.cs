namespace Chirp.Infrastructure;

/// <summary>
/// Relational persistence model for Chirp, one class per table in
/// database/schema.sql. These are deliberately separate from the domain
/// entities in Chirp.Core: the domain model uses HashSet membership
/// (LikedBy, MemberIds, ...) while the database uses join tables
/// (PostLikes, CommunityMembers, ...). EfChirpStore maps between the two.
/// </summary>
public sealed class UserRow
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string Handle { get; set; }
    public required string Email { get; set; }

    /// <summary>PBKDF2 hash. Empty string for Google-only accounts.</summary>
    public required string PasswordHash { get; set; }

    public required string AvatarColor { get; set; }
    public string? AvatarUrl { get; set; }
    public required string Bio { get; set; }
    public string? Location { get; set; }
    public string? Website { get; set; }
    public bool Verified { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
    public int Followers { get; set; }
    public int Following { get; set; }
}

public sealed class PostRow
{
    public required string Id { get; set; }
    public required string AuthorId { get; set; }
    public required string Text { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public int Likes { get; set; }
    public int Reposts { get; set; }
    public int Replies { get; set; }
    public string? ReplyToId { get; set; }
    public string? CommunityId { get; set; }
    public string? PageId { get; set; }
}

public sealed class PostLikeRow
{
    public required string PostId { get; set; }
    public required string UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class PostRepostRow
{
    public required string PostId { get; set; }
    public required string UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class FollowRow
{
    public required string FollowerId { get; set; }
    public required string FolloweeId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CommunityRow
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string Purpose { get; set; }
    public required string Rules { get; set; }
    public required string Category { get; set; }
    public required string AvatarColor { get; set; }
    public required string OwnerId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public int MemberCountBase { get; set; }
}

public sealed class CommunityMemberRow
{
    public required string CommunityId { get; set; }
    public required string UserId { get; set; }

    /// <summary>"Admin" (the creator), "Moderator" or "Member".</summary>
    public required string Role { get; set; }

    public DateTimeOffset JoinedAt { get; set; }
}

public sealed class PageRow
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string Handle { get; set; }
    public required string Category { get; set; }
    public required string Bio { get; set; }
    public required string AvatarColor { get; set; }
    public required string OwnerId { get; set; }
    public bool Verified { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public int FollowerCountBase { get; set; }
}

public sealed class PageAdminRow
{
    public required string PageId { get; set; }
    public required string UserId { get; set; }
}

public sealed class PageFollowerRow
{
    public required string PageId { get; set; }
    public required string UserId { get; set; }
    public DateTimeOffset FollowedAt { get; set; }
}

public sealed class NotificationRow
{
    public required string Id { get; set; }

    /// <summary>Recipient. The domain entity has no recipient yet (demo list).</summary>
    public required string UserId { get; set; }

    public required string ActorId { get; set; }
    public required string Text { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsRead { get; set; }
}

public sealed class TrendRow
{
    public required string Tag { get; set; }
    public int Posts { get; set; }
}

public sealed class PasswordResetTokenRow
{
    public long Id { get; set; }
    public required string UserId { get; set; }

    /// <summary>Hash of the token only; the raw token is emailed, never stored.</summary>
    public required string TokenHash { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
