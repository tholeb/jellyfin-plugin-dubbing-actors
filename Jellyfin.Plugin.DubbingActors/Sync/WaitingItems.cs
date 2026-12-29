using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Jellyfin.Plugin.DubbingActors.Sync;

/// <summary>
/// The items that will be checked soon, for the settings page.
/// </summary>
public sealed class WaitingItems
{
    private readonly ConcurrentDictionary<Guid, bool> _ids = [];

    /// <summary>
    /// Marks items as waiting.
    /// </summary>
    /// <param name="ids">The item IDs.</param>
    public void Add(IEnumerable<Guid> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        foreach (var id in ids)
        {
            _ids[id] = true;
        }
    }

    /// <summary>
    /// Marks an item as no longer waiting.
    /// </summary>
    /// <param name="id">The item ID.</param>
    public void Remove(Guid id) => _ids.TryRemove(id, out _);

    /// <summary>
    /// Tells whether an item is waiting.
    /// </summary>
    /// <param name="id">The item ID.</param>
    /// <returns>True when it is.</returns>
    public bool Contains(Guid id) => _ids.ContainsKey(id);
}
