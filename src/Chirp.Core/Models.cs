namespace Chirp.Core;

/// <summary>A user account held in the in-memory store.</summary>
public sealed class UserEntity
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Handle { get; init; }
    public required string Email { get; init; }

    /// <summary>PBKDF2 hash (see <see cref="PasswordHasher"/>). Empty for Google-only accounts.</summary>
    public required string PasswordHash { get; set; }

    public required string AvatarColor { get; init; }

    /// <summary>Profile picture URL for Google sign-in users; null for seeded/demo users.</summary>
    public string? AvatarUrl { get; set; }

    public required string Bio { get; init; }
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
