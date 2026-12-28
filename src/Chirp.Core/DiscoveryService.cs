namespace Chirp.Core;

public interface IDiscoveryService
{
    IReadOnlyList<TrendDto> GetTrends();
    IReadOnlyList<NotificationDto> GetNotifications();
}

public sealed class DiscoveryService : IDiscoveryService
{
    private readonly IChirpStore _store;

    public DiscoveryService(IChirpStore store)
    {
        _store = store;
    }

    public IReadOnlyList<TrendDto> GetTrends()
    {
        lock (_store.SyncRoot)
        {
            return _store.Trends
                .OrderByDescending(t => t.Posts)
                .Select(t => new TrendDto(t.Tag, t.Posts))
                .ToList();
        }
    }

    public IReadOnlyList<NotificationDto> GetNotifications()
    {
        lock (_store.SyncRoot)
        {
            return _store.Notifications
                .OrderByDescending(n => n.CreatedAt)
                .Select(n =>
                {
                    var actor = _store.FindUserById(n.ActorId)
                        ?? throw new ChirpNotFoundException("Notification actor not found.");
                    return new NotificationDto(
                        n.Id,
                        n.Text,
                        n.CreatedAt,
                        new NotificationActorDto(actor.Name, actor.Handle, actor.AvatarColor));
                })
                .ToList();
        }
    }
}
