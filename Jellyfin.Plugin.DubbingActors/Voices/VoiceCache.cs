using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Remembers lookups on disk, so a library scan does not ask Wikipedia again.
/// </summary>
/// <param name="path">The cache file.</param>
/// <param name="clock">The time source.</param>
public sealed class VoiceCache(string path, TimeProvider clock)
{
    private static readonly TimeSpan _foundLifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan _emptyLifetime = TimeSpan.FromDays(7);

    private readonly Lock _lock = new();
    private Dictionary<string, Entry>? _entries;

    /// <summary>
    /// Gets remembered voices.
    /// </summary>
    /// <param name="kind">The kind of media.</param>
    /// <param name="tmdbId">Its TMDb ID.</param>
    /// <returns>The voices, or null when unknown or out of date.</returns>
    public IReadOnlyList<Voice>? Get(MediaKind kind, int tmdbId)
    {
        lock (_lock)
        {
            return Load().TryGetValue(Key(kind, tmdbId), out var entry) && clock.GetUtcNow() < entry.Expires ? entry.Voices : null;
        }
    }

    /// <summary>
    /// Remembers voices.
    /// </summary>
    /// <param name="kind">The kind of media.</param>
    /// <param name="tmdbId">Its TMDb ID.</param>
    /// <param name="voices">The voices found.</param>
    public void Set(MediaKind kind, int tmdbId, IReadOnlyList<Voice> voices)
    {
        ArgumentNullException.ThrowIfNull(voices);
        var lifetime = voices.Count > 0 ? _foundLifetime : _emptyLifetime;
        lock (_lock)
        {
            Load()[Key(kind, tmdbId)] = new Entry(clock.GetUtcNow() + lifetime, voices);

            // Written aside then moved, so a crash leaves the old file or the new one.
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(_entries));
            File.Move(temporary, path, overwrite: true);
        }
    }

    /// <summary>
    /// Forgets everything.
    /// </summary>
    public void Clear()
    {
        lock (_lock)
        {
            _entries = [];
            File.Delete(path);
        }
    }

    private static string Key(MediaKind kind, int tmdbId) => $"{kind}-{tmdbId}";

    private Dictionary<string, Entry> Load() => _entries ??= Read();

    private Dictionary<string, Entry> Read()
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(path)) ?? [];
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            return []; // Missing or damaged: every entry can be looked up again.
        }
    }

    private sealed record Entry(DateTimeOffset Expires, IReadOnlyList<Voice> Voices);
}
