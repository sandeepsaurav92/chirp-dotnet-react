namespace Chirp.Core;

public interface IUserService
{
    ProfileResponseDto GetProfile(string handle, string currentUserId);
    FollowResultDto ToggleFollow(string handle, string currentUserId);
    IReadOnlyList<UserSummaryDto> SearchUsers(string query, string currentUserId);
    IReadOnlyList<UserSummaryDto> GetSuggestions(string currentUserId);
    LoginUserDto UpdateAvatar(string currentUserId, string? avatarUrl);
}

public sealed class UserService : IUserService
{
    private readonly IChirpStore _store;

    public UserService(IChirpStore store)
    {
        _store = store;
    }

    public ProfileResponseDto GetProfile(string handle, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            var user = _store.FindUserByHandle(handle)
                ?? throw new ChirpNotFoundException("User not found.");

            // Page posts belong to the page timeline; community posts stay, labelled.
            var posts = _store.Posts
                .Where(p => p.AuthorId == user.Id && p.PageId is null)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => DtoMapper.ToPost(
                    p, user, currentUserId,
                    p.CommunityId is null ? null : _store.FindCommunity(p.CommunityId)))
                .ToList();

            var followedByMe = _store.IsFollowing(currentUserId, user.Id);
            return new ProfileResponseDto(DtoMapper.ToProfileUser(user, followedByMe), posts);
        }
    }

    public FollowResultDto ToggleFollow(string handle, string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            var target = _store.FindUserByHandle(handle)
                ?? throw new ChirpNotFoundException("User not found.");

            if (target.Id == currentUserId)
            {
                throw new ChirpValidationException("You cannot follow yourself.");
            }

            var current = _store.FindUserById(currentUserId)
                ?? throw new ChirpNotFoundException("User not found.");

            bool followedByMe;
            if (_store.IsFollowing(currentUserId, target.Id))
            {
                _store.SetFollowing(currentUserId, target.Id, false);
                target.Followers = Math.Max(0, target.Followers - 1);
                current.Following = Math.Max(0, current.Following - 1);
                followedByMe = false;
            }
            else
            {
                _store.SetFollowing(currentUserId, target.Id, true);
                target.Followers += 1;
                current.Following += 1;
                followedByMe = true;
            }

            _store.SaveChanges();
            return new FollowResultDto(target.Handle, followedByMe, target.Followers);
        }
    }

    public IReadOnlyList<UserSummaryDto> SearchUsers(string query, string currentUserId)
    {
        var q = query.Trim().TrimStart('@');
        if (q.Length == 0)
        {
            return Array.Empty<UserSummaryDto>();
        }

        lock (_store.SyncRoot)
        {
            return _store.Users
                .Where(u =>
                    u.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    u.Handle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    u.Bio.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(u => u.Followers)
                .Select(u => DtoMapper.ToUserSummary(u, _store.IsFollowing(currentUserId, u.Id)))
                .ToList();
        }
    }

    public IReadOnlyList<UserSummaryDto> GetSuggestions(string currentUserId)
    {
        lock (_store.SyncRoot)
        {
            return _store.Users
                .Where(u => u.Id != currentUserId && !_store.IsFollowing(currentUserId, u.Id))
                .OrderByDescending(u => u.Followers)
                .Take(5)
                .Select(u => DtoMapper.ToUserSummary(u, followedByMe: false))
                .ToList();
        }
    }

    /// <summary>
    /// Sets (or clears, when null) the authenticated user's profile photo.
    /// The photo is stored as a base64 data URL in AvatarUrl so it persists
    /// in the database with no separate file storage. Validation of the
    /// image bytes happens in the API layer before this is called.
    /// </summary>
    public LoginUserDto UpdateAvatar(string currentUserId, string? avatarUrl)
    {
        lock (_store.SyncRoot)
        {
            var user = _store.FindUserById(currentUserId)
                ?? throw new ChirpNotFoundException("User not found.");
            user.AvatarUrl = avatarUrl;
            _store.SaveChanges();
            return DtoMapper.ToLoginUser(user);
        }
    }
}
