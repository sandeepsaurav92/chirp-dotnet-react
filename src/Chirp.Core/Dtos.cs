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

/// <summary>Community label shown on posts that belong to a community timeline.</summary>
public sealed record PostCommunityDto(string Id, string Name);

/// <summary>Page label shown on posts published as a brand/creator page.</summary>
public sealed record PostPageDto(string Id, string Name, string Handle, string AvatarColor, bool Verified);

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
    string? ReplyToId,
    PostCommunityDto? Community = null,
    PostPageDto? Page = null);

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
    int Following,
    string? Location = null,
    string? Website = null);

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
    DateTimeOffset JoinedAt,
    string? Location = null,
    string? Website = null);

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
    DateTimeOffset JoinedAt,
    string? Location = null,
    string? Website = null);

public sealed record ProfileResponseDto(ProfileUserDto User, IReadOnlyList<PostDto> Posts);

public sealed record FollowResultDto(string Handle, bool FollowedByMe, int Followers);

public sealed record TrendDto(string Tag, int Posts);

public sealed record NotificationActorDto(string Name, string Handle, string AvatarColor);

public sealed record NotificationDto(
    string Id,
    string Text,
    DateTimeOffset CreatedAt,
    NotificationActorDto Actor);

/// <summary>Community summary/detail. MyRole is "admin", "moderator", "member" or null.</summary>
public sealed record CommunityDto(
    string Id,
    string Name,
    string Purpose,
    string Rules,
    string Category,
    string AvatarColor,
    AuthorDto Owner,
    int MemberCount,
    int PostCount,
    bool JoinedByMe,
    string? MyRole,
    DateTimeOffset CreatedAt);

public sealed record CommunityDetailDto(CommunityDto Community, IReadOnlyList<PostDto> Posts);

public sealed record CommunityMembershipDto(string Id, bool JoinedByMe, int MemberCount, string? MyRole);

/// <summary>Brand/creator page summary/detail. MyRole is "owner", "admin" or null.</summary>
public sealed record PageDto(
    string Id,
    string Name,
    string Handle,
    string Category,
    string Bio,
    string AvatarColor,
    bool Verified,
    AuthorDto Owner,
    int FollowerCount,
    int PostCount,
    bool FollowedByMe,
    string? MyRole,
    DateTimeOffset CreatedAt);

public sealed record PageDetailDto(PageDto Page, IReadOnlyList<PostDto> Posts);

public sealed record PageFollowDto(string Handle, bool FollowedByMe, int FollowerCount);
