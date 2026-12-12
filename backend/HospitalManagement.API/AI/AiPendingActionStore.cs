using System.Collections.Concurrent;

namespace HospitalManagement.API.AI;

public sealed class AiPendingActionStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private readonly ConcurrentDictionary<Guid, PendingAction> _actions = new();

    public AiActionPreview Add(AiActionRequest request, long userId)
    {
        RemoveExpired();
        var id = Guid.NewGuid();
        var expiresAt = DateTimeOffset.UtcNow.Add(Lifetime);
        _actions[id] = new PendingAction(userId, request, expiresAt);
        return new AiActionPreview(
            id,
            request.Resource,
            request.Action,
            request.RecordId,
            request.Fields,
            expiresAt);
    }

    public AiActionRequest? Get(Guid id, long userId)
        => _actions.TryGetValue(id, out var pending)
            && pending.UserId == userId
            && pending.ExpiresAt > DateTimeOffset.UtcNow
                ? pending.Request
                : null;

    public bool TryConsume(Guid id, long userId)
    {
        if (!_actions.TryGetValue(id, out var pending)
            || pending.UserId != userId
            || pending.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            _actions.TryRemove(id, out _);
            return false;
        }

        return _actions.TryRemove(id, out _);
    }

    private void RemoveExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var (id, pending) in _actions)
        {
            if (pending.ExpiresAt <= now)
            {
                _actions.TryRemove(id, out _);
            }
        }
    }

    private sealed record PendingAction(
        long UserId,
        AiActionRequest Request,
        DateTimeOffset ExpiresAt);
}
