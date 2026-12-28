namespace Chirp.Core;

/// <summary>Maps store entities to API DTOs, resolving per-viewer flags (likedByMe, followedByMe).</summary>
public static class DtoMapper
{
    public static AuthorDto ToAuthor(UserEntity user) =>
        new(user.Id, user.Name, user.Handle, user.AvatarColor, user.AvatarUrl, user.Verified);

    public static PostDto ToPost(PostEntity post, UserEntity author, string currentUserId) =>
        new(
            post.Id,
            ToAuthor(author),
            post.Text,
            post.CreatedAt,
            post.Likes,
            post.Reposts,
            post.Replies,
            post.LikedBy.Contains(currentUserId),
            post.RepostedBy.Contains(currentUserId),
            post.ReplyToId);

    public static LoginUserDto ToLoginUser(UserEntity user) =>
        new(user.Id, user.Name, user.Handle, user.Email, user.AvatarColor, user.AvatarUrl, user.Bio,
            user.Followers, user.Following);

    public static ProfileUserDto ToProfileUser(UserEntity user, bool followedByMe) =>
        new(user.Id, user.Name, user.Handle, user.Bio, user.AvatarColor, user.AvatarUrl, user.Verified,
            user.Followers, user.Following, followedByMe, user.JoinedAt);

    public static UserSummaryDto ToUserSummary(UserEntity user, bool followedByMe) =>
        new(user.Id, user.Name, user.Handle, user.Bio, user.AvatarColor, user.AvatarUrl, user.Verified,
            user.Followers, user.Following, followedByMe, user.JoinedAt);
}
