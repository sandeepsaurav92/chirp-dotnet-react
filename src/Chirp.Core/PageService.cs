namespace Chirp.Core;

public interface IPageService
{
    IReadOnlyList<PageDto> ListPages(string? query, string currentUserId);
    PageDto CreatePage(
        string ownerId, string? name, string? handle, string? category, string? bio);
    PageDetailDto GetPage(string handle, string currentUserId);
    PageFollowDto ToggleFollowPage(string handle, string currentUserId);
    IReadOnlyList<PostDto> GetPagePosts(string handle, string currentUserId);
    PostDto CreatePagePost(string handle, string authorId, string? text);
}

/// <summary>
/// Pages: brand/creator profiles with their own handle and timeline. The owner
/// and admins post as the page; everyone else follows it like any profile.
/// </summary>
public sealed class PageService : IPageService
{
    private static readonly string[] AvatarPalette =
        { "#1d9bf0", "#512bd4", "#00ba7c", "#e1306c", "#f45d22", "#794bc4", "#ffad1f", "#00b8a9" };

    private readonly IChirpStore _store;
    private readonly PostService _posts;

    public PageService(IChirpStore store)
    {
        _store = store;
        _posts = new PostService(store);
    }

    public IReadOnlyList<PageDto> ListPages(string? query, string currentUserId)
    {
        var q = query?.Trim() ?? string.Empty;
        lock (_store.SyncRoot)
        {
            return _store.Pages
                .Where(pg => q.Length == 0
                    || pg.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || pg.Handle.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || pg.Category.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || pg.Bio.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(pg => pg.OwnerId == currentUserId || pg.AdminIds.Contains(currentUserId))
                .ThenByDescending(pg => pg.FollowerCountBase + pg.FollowerIds.Count)
                .Select(pg => ToDto(pg, currentUserId))
                .ToList();
        }
    }

    public PageDto CreatePage(
        string ownerId, string? name, string? handle, string? category, string? bio)
    {
        var validName = RequireText(name, "Page name", 50);
        var validHandle = InMemoryChirpStore.NormalizeHandle(handle ?? string.Empty);
        if (!HandleGenerator.IsValidHandle(validHandle))
        {
            throw new ChirpValidationException(
                "Handle must be 3-15 characters and contain only letters, numbers, and underscores.");
        }

        var validCategory = string.IsNullOrWhiteSpace(category) ? "Creator" : category.Trim();
        if (validCategory.Length > 40)
        {
            throw new ChirpValidationException("Category cannot exceed 40 characters.");
        }

        var validBio = bio?.Trim() ?? string.Empty;
        if (validBio.Length > 280)
        {
            throw new ChirpValidationException("Bio cannot exceed 280 characters.");
        }

        lock (_store.SyncRoot)
        {
            RequireUser(ownerId);
            if (_store.FindPageByHandle(validHandle) is not null
                || _store.FindUserByHandle(validHandle) is not null)
            {
                throw new ChirpConflictException("This handle is already taken.");
            }

            var page = new PageEntity
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = validName,
                Handle = validHandle,
                Category = validCategory,
                Bio = validBio,
                AvatarColor = AvatarPalette[_store.Pages.Count % AvatarPalette.Length],
                OwnerId = ownerId,
                Verified = false,
                CreatedAt = DateTimeOffset.UtcNow,
                FollowerCountBase = 0,
            };
            _store.AddPage(page);
            _store.SaveChanges();
            return ToDto(page, ownerId);
        }
    }

    public PageDetailDto GetPage(string handle, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            var page = RequirePage(handle);
            return new PageDetailDto(ToDto(page, currentUserId), Feed(page, currentUserId));
        }
    }

    public PageFollowDto ToggleFollowPage(string handle, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            var page = RequirePage(handle);
            RequireUser(currentUserId);
            if (page.OwnerId == currentUserId)
            {
                throw new ChirpValidationException("You cannot follow your own page.");
            }

            if (!page.FollowerIds.Remove(currentUserId))
            {
                page.FollowerIds.Add(currentUserId);
            }

            _store.SaveChanges();
            return new PageFollowDto(
                page.Handle,
                page.FollowerIds.Contains(currentUserId),
                page.FollowerCountBase + page.FollowerIds.Count);
        }
    }

    public IReadOnlyList<PostDto> GetPagePosts(string handle, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            return Feed(RequirePage(handle), currentUserId);
        }
    }

    public PostDto CreatePagePost(string handle, string authorId, string? text)
    {
        var validated = PostService.ValidateText(text);
        lock (_store.SyncRoot)
        {
            var page = RequirePage(handle);
            var author = RequireUser(authorId);
            if (page.OwnerId != authorId && !page.AdminIds.Contains(authorId))
            {
                throw new ChirpForbiddenException(
                    "Only the page owner and admins can post as this page.");
            }

            var post = new PostEntity
            {
                Id = Guid.NewGuid().ToString("N"),
                AuthorId = author.Id,
                Text = validated,
                CreatedAt = DateTimeOffset.UtcNow,
                PageId = page.Id,
            };
            _store.AddPost(post);
            _store.SaveChanges();
            return _posts.ToDto(post, authorId);
        }
    }

    private List<PostDto> Feed(PageEntity page, string currentUserId) =>
        _store.Posts
            .Where(p => p.PageId == page.Id && p.ReplyToId is null)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => _posts.ToDto(p, currentUserId))
            .ToList();

    private PageDto ToDto(PageEntity page, string currentUserId)
    {
        var owner = _store.FindUserById(page.OwnerId)
            ?? throw new ChirpNotFoundException("Page owner not found.");
        return new PageDto(
            page.Id,
            page.Name,
            page.Handle,
            page.Category,
            page.Bio,
            page.AvatarColor,
            page.Verified,
            DtoMapper.ToAuthor(owner),
            page.FollowerCountBase + page.FollowerIds.Count,
            _store.Posts.Count(p => p.PageId == page.Id && p.ReplyToId is null),
            page.FollowerIds.Contains(currentUserId),
            page.OwnerId == currentUserId
                ? "owner"
                : page.AdminIds.Contains(currentUserId) ? "admin" : null,
            page.CreatedAt);
    }

    private static string RequireText(string? value, string label, int maxLength)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new ChirpValidationException($"{label} cannot be empty.");
        }

        if (trimmed.Length > maxLength)
        {
            throw new ChirpValidationException($"{label} cannot exceed {maxLength} characters.");
        }

        return trimmed;
    }

    private UserEntity RequireUser(string userId) =>
        _store.FindUserById(userId)
        ?? throw new ChirpNotFoundException("User not found.");

    private PageEntity RequirePage(string handle) =>
        _store.FindPageByHandle(handle)
        ?? throw new ChirpNotFoundException("Page not found.");
}
