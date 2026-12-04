using System.Collections.Concurrent;

namespace Demo.Api.Cases;

/// <summary>In-memory store so the POC has real per-user data to protect (no database needed).</summary>
public sealed class CaseStore
{
    private readonly ConcurrentDictionary<Guid, CaseItem> _cases = new();

    public CaseItem Add(string ownerId, string title)
    {
        var item = new CaseItem(Guid.NewGuid(), ownerId, title, DateTimeOffset.UtcNow);
        _cases[item.Id] = item;
        return item;
    }

    public CaseItem? Find(Guid id) => _cases.TryGetValue(id, out var item) ? item : null;

    public IReadOnlyList<CaseItem> All() => _cases.Values.OrderBy(c => c.CreatedAt).ToList();
}
