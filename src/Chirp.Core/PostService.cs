namespace Chirp.Core;

public interface IPostService
{
    IReadOnlyList<PostDto> GetTimeline(string currentUserId);
    PostDto CreatePost(string authorId, string? text);
    PostDto ToggleLike(string postId, string currentUserId);
    PostDto ToggleRepost(string postId, string currentUserId);
    IReadOnlyList<PostDto> GetReplies(string postId, string currentUserId);
    PostDto CreateReply(string parentPostId, string authorId, string? text);
    IReadOnlyList<PostDto> SearchPosts(string query, string currentUserId);
}

public sealed class PostService : IPostService
{
    public const int MaxPostLength = 280;

    private readonly IChirpStore _store;

    public PostService(IChirpStore store)
    {
        _store = store;
    }

    /// <summary>Validates post text and returns the trimmed value. Throws on empty or over-long text.</summary>
    public static string ValidateText(string? text)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new ChirpValidationException("Post text cannot be empty.");
        }

        if (trimmed.Length > MaxPostLength)
        {
            throw new ChirpValidationException(
                $"Post text cannot exceed {MaxPostLength} characters.");
        }

        return trimmed;
    }

    public IReadOnlyList<PostDto> GetTimeline(string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            // Community and page posts live on their own timelines, not the main one.
            return _store.Posts
                .Where(p => p.CommunityId is null && p.PageId is null)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => ToDto(p, currentUserId))
                .ToList();
        }
    }

    public PostDto CreatePost(string authorId, string? text)
    {
        var validated = ValidateText(text);
        lock (_store.SyncRoot)
        {
            var author = RequireUser(authorId);
            var post = new PostEntity
            {
                Id = Guid.NewGuid().ToString("N"),
                AuthorId = author.Id,
                Text = validated,
                CreatedAt = DateTimeOffset.UtcNow,
                Likes = 0,
                Reposts = 0,
                Replies = 0,
                ReplyToId = null,
            };
            _store.AddPost(post);
            _store.SaveChanges();
            return ToDto(post, authorId);
        }
    }

    public PostDto ToggleLike(string postId, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            var post = RequirePost(postId);
            if (post.LikedBy.Remove(currentUserId))
            {
                post.Likes = Math.Max(0, post.Likes - 1);
            }
            else
            {
                post.LikedBy.Add(currentUserId);
                post.Likes += 1;
            }

            _store.SaveChanges();
            return ToDto(post, currentUserId);
        }
    }

    public PostDto ToggleRepost(string postId, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            var post = RequirePost(postId);
            if (post.RepostedBy.Remove(currentUserId))
            {
                post.Reposts = Math.Max(0, post.Reposts - 1);
            }
            else
            {
                post.RepostedBy.Add(currentUserId);
                post.Reposts += 1;
            }

            _store.SaveChanges();
            return ToDto(post, currentUserId);
        }
    }

    public IReadOnlyList<PostDto> GetReplies(string postId, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            RequirePost(postId);
            return _store.Posts
                .Where(p => p.ReplyToId == postId)
                .OrderBy(p => p.CreatedAt)
                .Select(p => ToDto(p, currentUserId))
                .ToList();
        }
    }

    public PostDto CreateReply(string parentPostId, string authorId, string? text)
    {
        var validated = ValidateText(text);
        lock (_store.SyncRoot)
        {
            var author = RequireUser(authorId);
            var parent = RequirePost(parentPostId);
            var reply = new PostEntity
            {
                Id = Guid.NewGuid().ToString("N"),
                AuthorId = author.Id,
                Text = validated,
                CreatedAt = DateTimeOffset.UtcNow,
                Likes = 0,
                Reposts = 0,
                Replies = 0,
                ReplyToId = parent.Id,
            };
            _store.AddPost(reply);
            parent.Replies += 1;
            _store.SaveChanges();
            return ToDto(reply, authorId);
        }
    }

    public IReadOnlyList<PostDto> SearchPosts(string query, string currentUserId)
    {
        var q = query.Trim();
        if (q.Length == 0)
        {
            return Array.Empty<PostDto>();
        }

        lock (_store.SyncRoot)
        {
            return _store.Posts
                .Where(p => p.Text.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => ToDto(p, currentUserId))
                .ToList();
        }
    }

    internal PostDto ToDto(PostEntity post, string currentUserId)
    {
        var author = _store.FindUserById(post.AuthorId)
            ?? throw new ChirpNotFoundException("Post author not found.");
        var community = post.CommunityId is null ? null : _store.FindCommunity(post.CommunityId);
        var page = post.PageId is null ? null : _store.FindPageById(post.PageId);
        return DtoMapper.ToPost(post, author, currentUserId, community, page);
    }

    private UserEntity RequireUser(string userId) =>
        _store.FindUserById(userId)
        ?? throw new ChirpNotFoundException("User not found.");

    private PostEntity RequirePost(string postId) =>
        _store.FindPost(postId)
        ?? throw new ChirpNotFoundException("Post not found.");
}
