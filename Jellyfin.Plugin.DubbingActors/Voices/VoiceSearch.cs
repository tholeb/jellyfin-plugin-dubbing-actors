using System;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// What is known about one search.
/// </summary>
/// <param name="State">How it went.</param>
/// <param name="Voices">How many voices it found.</param>
/// <param name="SearchedAt">When it ended, or null while it runs.</param>
/// <param name="IsCurrent">Whether it still holds, so no new search is needed.</param>
public sealed record VoiceSearch(MediaState State, int Voices, DateTimeOffset? SearchedAt, bool IsCurrent);
