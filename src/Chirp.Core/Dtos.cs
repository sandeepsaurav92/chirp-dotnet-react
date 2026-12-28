namespace Chirp.Core;

// DTOs are serialized with ASP.NET Core's default web JSON options (camelCase),
// so e.g. AvatarColor -> "avatarColor" and ReplyToId -> "replyToId".

public sealed record AuthorDto(
    string Id,
    string Name,
    string Handle,
    string AvatarColor,
    string? AvatarUrl,
    bool Verified);

public sealed record PostDto(
    string Id,
    AuthorDto Author,
    string Text,
    DateTimeOffset CreatedAt,
    int Likes,
    int Reposts,
    int Replies,
    bool LikedByMe,
    bool RepostedByMe,
    string? ReplyToId);

/// <summary>The user object returned by POST /api/auth/login.</summary>
public sealed record LoginUserDto(
    string Id,
    string Name,
    string Handle,
    string Email,
    string AvatarColor,
    string? AvatarUrl,
    string Bio,
    int Followers,
    int Following);

/// <summary>The user object returned by GET /api/users/{handle}.</summary>
public sealed record ProfileUserDto(
    string Id,
    string Name,
    string Handle,
    string Bio,
    string AvatarColor,
    string? AvatarUrl,
    bool Verified,
    int Followers,
    int Following,
    bool FollowedByMe,
    DateTimeOffset JoinedAt);

/// <summary>User summary used by search results and who-to-follow suggestions.</summary>
public sealed record UserSummaryDto(
    string Id,
    string Name,
    string Handle,
    string Bio,
    string AvatarColor,
    string? AvatarUrl,
    bool Verified,
    int Followers,
    int Following,
    bool FollowedByMe,
    DateTimeOffset JoinedAt);

public sealed record ProfileResponseDto(ProfileUserDto User, IReadOnlyList<PostDto> Posts);

public sealed record FollowResultDto(string Handle, bool FollowedByMe, int Followers);

public sealed record TrendDto(string Tag, int Posts);

public sealed record NotificationActorDto(string Name, string Handle, string AvatarColor);

public sealed record NotificationDto(
    string Id,
    string Text,
    DateTimeOffset CreatedAt,
    NotificationActorDto Actor);
