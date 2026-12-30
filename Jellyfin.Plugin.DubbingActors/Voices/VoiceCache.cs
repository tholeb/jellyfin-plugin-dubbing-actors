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

    private static readonly string _version = typeof(VoiceCache).Assembly.GetName().Version!.ToString();

    private readonly Lock _lock = new();
    private Dictionary<string, Entry>? _entries;

    /// <summary>
    /// Gets remembered voices.
    /// </summary>
    /// <param name="tmdbId">The film or series.</param>
    /// <returns>The voices, or null when unknown or out of date.</returns>
    public IReadOnlyList<Voice>? Get(TmdbId tmdbId) => Find(tmdbId) is { } entry && IsCurrent(entry) ? entry.Voices : null;

    /// <summary>
    /// Describes the search that is remembered, even when it is out of date.
    /// </summary>
    /// <param name="tmdbId">The film or series.</param>
    /// <returns>Its result, or null when none is remembered.</returns>
    public VoiceSearch? GetResult(TmdbId tmdbId)
        => Find(tmdbId) is { } entry
            ? new VoiceSearch(
                entry.Voices.Count > 0 ? MediaState.Found : MediaState.NotFound,
                entry.Voices.Count,
                entry.Expires - Lifetime(entry.Voices),
                IsCurrent(entry))
            : null;

    /// <summary>
    /// Remembers voices.
    /// </summary>
    /// <param name="tmdbId">The film or series.</param>
    /// <param name="voices">The voices found.</param>
    public void Set(TmdbId tmdbId, IReadOnlyList<Voice> voices)
    {
        ArgumentNullException.ThrowIfNull(voices);
        lock (_lock)
        {
            Load()[Key(tmdbId)] = new Entry(clock.GetUtcNow() + Lifetime(voices), voices, _version);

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

    private static string Key(TmdbId tmdbId) => $"{tmdbId.Kind}-{tmdbId.Number}";

    private static TimeSpan Lifetime(IReadOnlyList<Voice> voices) => voices.Count > 0 ? _foundLifetime : _emptyLifetime;

    // Another version of the plugin may find voices that this one did not, or the reverse.
    private bool IsCurrent(Entry entry)
        => clock.GetUtcNow() < entry.Expires && (entry.Voices.Count > 0 || entry.Version == _version);

    private Entry? Find(TmdbId tmdbId)
    {
        lock (_lock)
        {
            return Load().GetValueOrDefault(Key(tmdbId));
        }
    }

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

    private sealed record Entry(DateTimeOffset Expires, IReadOnlyList<Voice> Voices, string? Version = null);
}
