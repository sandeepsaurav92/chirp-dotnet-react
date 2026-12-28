namespace Chirp.Core;

public interface ICommunityService
{
    IReadOnlyList<CommunityDto> ListCommunities(string? query, string currentUserId);
    CommunityDto CreateCommunity(
        string ownerId, string? name, string? purpose, string? category, string? rules);
    CommunityDetailDto GetCommunity(string id, string currentUserId);
    CommunityMembershipDto JoinCommunity(string id, string currentUserId);
    CommunityMembershipDto LeaveCommunity(string id, string currentUserId);
    IReadOnlyList<PostDto> GetCommunityPosts(string id, string currentUserId);
    PostDto CreateCommunityPost(string id, string authorId, string? text);
    CommunityDto PromoteModerator(string id, string currentUserId, string? handle);
}

/// <summary>
/// Communities: topic spaces with purpose, rules and roles. The creator is the
/// admin, admins promote moderators, and members post into the community timeline.
/// </summary>
public sealed class CommunityService : ICommunityService
{
    private static readonly string[] AvatarPalette =
        { "#512bd4", "#00ba7c", "#f45d22", "#e0245e", "#1d9bf0", "#ffad1f", "#794bc4", "#00b8a9" };

    private readonly IChirpStore _store;
    private readonly PostService _posts;

    public CommunityService(IChirpStore store)
    {
        _store = store;
        _posts = new PostService(store);
    }

    public IReadOnlyList<CommunityDto> ListCommunities(string? query, string currentUserId)
    {
        var q = query?.Trim() ?? string.Empty;
        lock (_store.SyncRoot)
        {
            return _store.Communities
                .Where(c => q.Length == 0
                    || c.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || c.Purpose.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || c.Category.Contains(q, StringComparison.OrdinalIgnoreCase))
                // Joined communities first (they are the pinned ones), then biggest.
                .OrderByDescending(c => c.MemberIds.Contains(currentUserId))
                .ThenByDescending(c => c.MemberCountBase + c.MemberIds.Count)
                .Select(c => ToDto(c, currentUserId))
                .ToList();
        }
    }

    public CommunityDto CreateCommunity(
        string ownerId, string? name, string? purpose, string? category, string? rules)
    {
        var validName = RequireText(name, "Community name", 50);
        var validPurpose = RequireText(purpose, "Community purpose", 280);
        var validCategory = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim();
        if (validCategory.Length > 40)
        {
            throw new ChirpValidationException("Category cannot exceed 40 characters.");
        }

        var validRules = string.IsNullOrWhiteSpace(rules)
            ? "Be kind. No spam."
            : rules.Trim();
        if (validRules.Length > 500)
        {
            throw new ChirpValidationException("Rules cannot exceed 500 characters.");
        }

        lock (_store.SyncRoot)
        {
            RequireUser(ownerId);
            if (_store.Communities.Any(c =>
                    string.Equals(c.Name, validName, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ChirpConflictException("A community with this name already exists.");
            }

            var community = new CommunityEntity
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = validName,
                Purpose = validPurpose,
                Rules = validRules,
                Category = validCategory,
                AvatarColor = AvatarPalette[_store.Communities.Count % AvatarPalette.Length],
                OwnerId = ownerId,
                CreatedAt = DateTimeOffset.UtcNow,
                MemberCountBase = 0,
            };
            community.MemberIds.Add(ownerId);
            _store.AddCommunity(community);
            _store.SaveChanges();
            return ToDto(community, ownerId);
        }
    }

    public CommunityDetailDto GetCommunity(string id, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            var community = RequireCommunity(id);
            return new CommunityDetailDto(ToDto(community, currentUserId), Feed(community, currentUserId));
        }
    }

    public CommunityMembershipDto JoinCommunity(string id, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            var community = RequireCommunity(id);
            RequireUser(currentUserId);
            community.MemberIds.Add(currentUserId);
            _store.SaveChanges();
            return Membership(community, currentUserId);
        }
    }

    public CommunityMembershipDto LeaveCommunity(string id, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            var community = RequireCommunity(id);
            if (community.OwnerId == currentUserId)
            {
                throw new ChirpValidationException(
                    "The community admin cannot leave their own community.");
            }

            community.MemberIds.Remove(currentUserId);
            community.ModeratorIds.Remove(currentUserId);
            _store.SaveChanges();
            return Membership(community, currentUserId);
        }
    }

    public IReadOnlyList<PostDto> GetCommunityPosts(string id, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            return Feed(RequireCommunity(id), currentUserId);
        }
    }

    public PostDto CreateCommunityPost(string id, string authorId, string? text)
    {
        var validated = PostService.ValidateText(text);
        lock (_store.SyncRoot)
        {
            var community = RequireCommunity(id);
            var author = RequireUser(authorId);
            if (!community.MemberIds.Contains(authorId))
            {
                throw new ChirpForbiddenException("Join this community to post in it.");
            }

            var post = new PostEntity
            {
                Id = Guid.NewGuid().ToString("N"),
                AuthorId = author.Id,
                Text = validated,
                CreatedAt = DateTimeOffset.UtcNow,
                CommunityId = community.Id,
            };
            _store.AddPost(post);
            _store.SaveChanges();
            return _posts.ToDto(post, authorId);
        }
    }

    public CommunityDto PromoteModerator(string id, string currentUserId, string? handle)
    {
        lock (_store.SyncRoot)
        {
            var community = RequireCommunity(id);
            if (community.OwnerId != currentUserId)
            {
                throw new ChirpForbiddenException("Only the community admin can add moderators.");
            }

            var target = _store.FindUserByHandle(handle ?? string.Empty)
                ?? throw new ChirpNotFoundException("User not found.");
            if (!community.MemberIds.Contains(target.Id))
            {
                throw new ChirpValidationException("Moderators must be community members first.");
            }

            community.ModeratorIds.Add(target.Id);
            _store.SaveChanges();
            return ToDto(community, currentUserId);
        }
    }

    private List<PostDto> Feed(CommunityEntity community, string currentUserId) =>
        _store.Posts
            .Where(p => p.CommunityId == community.Id && p.ReplyToId is null)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => _posts.ToDto(p, currentUserId))
            .ToList();

    private CommunityMembershipDto Membership(CommunityEntity community, string currentUserId) =>
        new(
            community.Id,
            community.MemberIds.Contains(currentUserId),
            community.MemberCountBase + community.MemberIds.Count,
            RoleOf(community, currentUserId));

    private CommunityDto ToDto(CommunityEntity community, string currentUserId)
    {
        var owner = _store.FindUserById(community.OwnerId)
            ?? throw new ChirpNotFoundException("Community owner not found.");
        return new CommunityDto(
            community.Id,
            community.Name,
            community.Purpose,
            community.Rules,
            community.Category,
            community.AvatarColor,
            DtoMapper.ToAuthor(owner),
            community.MemberCountBase + community.MemberIds.Count,
            _store.Posts.Count(p => p.CommunityId == community.Id && p.ReplyToId is null),
            community.MemberIds.Contains(currentUserId),
            RoleOf(community, currentUserId),
            community.CreatedAt);
    }

    private static string? RoleOf(CommunityEntity community, string userId)
    {
        if (community.OwnerId == userId) return "admin";
        if (community.ModeratorIds.Contains(userId)) return "moderator";
        if (community.MemberIds.Contains(userId)) return "member";
        return null;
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

    private CommunityEntity RequireCommunity(string id) =>
        _store.FindCommunity(id)
        ?? throw new ChirpNotFoundException("Community not found.");
}
