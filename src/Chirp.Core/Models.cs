namespace Chirp.Core;

/// <summary>A user account held in the in-memory store.</summary>
public sealed class UserEntity
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public required string Handle { get; init; }
    public required string Email { get; init; }

    /// <summary>PBKDF2 hash (see <see cref="PasswordHasher"/>). Empty for Google-only accounts.</summary>
    public required string PasswordHash { get; set; }

    public required string AvatarColor { get; init; }

    /// <summary>Profile picture URL for Google sign-in users; null for seeded/demo users.</summary>
    public string? AvatarUrl { get; set; }

    public required string Bio { get; set; }
    public string? Location { get; set; }
    public string? Website { get; set; }
    public bool Verified { get; init; }
    public DateTimeOffset JoinedAt { get; init; }
    public int Followers { get; set; }
    public int Following { get; set; }
}

/// <summary>A single post (or reply, when <see cref="ReplyToId"/> is set).</summary>
public sealed class PostEntity
{
    public required string Id { get; init; }
    public required string AuthorId { get; init; }
    public required string Text { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public int Likes { get; set; }
    public int Reposts { get; set; }
    public int Replies { get; set; }
    public string? ReplyToId { get; init; }

    /// <summary>Set when the post belongs to a community timeline instead of the main timeline.</summary>
    public string? CommunityId { get; init; }

    /// <summary>Set when the post was published as a brand/creator page.</summary>
    public string? PageId { get; init; }

    /// <summary>User ids that currently like this post (drives the toggle + likedByMe flag).</summary>
    public HashSet<string> LikedBy { get; } = new();

    /// <summary>User ids that currently repost this post (drives the toggle + repostedByMe flag).</summary>
    public HashSet<string> RepostedBy { get; } = new();
}

public sealed class TrendEntity
{
    public required string Tag { get; init; }
    public int Posts { get; init; }
}

public sealed class NotificationEntity
{
    public required string Id { get; init; }
    public required string Text { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public required string ActorId { get; init; }
}

/// <summary>
/// A community: a topic space with its own timeline, purpose, rules and roles.
/// The creator is the admin; admins can promote members to moderator.
/// </summary>
public sealed class CommunityEntity
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public required string Purpose { get; init; }
    public required string Rules { get; init; }
    public required string Category { get; init; }
    public required string AvatarColor { get; init; }
    public required string OwnerId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Display offset so seeded communities look established; real members add on top.</summary>
    public int MemberCountBase { get; init; }

    public HashSet<string> MemberIds { get; } = new();
    public HashSet<string> ModeratorIds { get; } = new();
}

/// <summary>
/// A brand/creator page: a public profile with its own handle and timeline.
/// The owner (and any admins) post as the page; everyone else can follow it.
/// </summary>
public sealed class PageEntity
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public required string Handle { get; init; }
    public required string Category { get; init; }
    public required string Bio { get; set; }
    public string? Location { get; set; }
    public string? Website { get; set; }
    public required string AvatarColor { get; init; }
    public required string OwnerId { get; init; }
    public bool Verified { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Display offset so seeded pages look established; real followers add on top.</summary>
    public int FollowerCountBase { get; init; }

    public HashSet<string> AdminIds { get; } = new();
    public HashSet<string> FollowerIds { get; } = new();
}
