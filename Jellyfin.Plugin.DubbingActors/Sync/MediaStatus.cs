using System;
using Jellyfin.Plugin.DubbingActors.Voices;

namespace Jellyfin.Plugin.DubbingActors.Sync;

/// <summary>
/// A line of the settings page's media list.
/// </summary>
/// <param name="Id">The item ID.</param>
/// <param name="Name">The title.</param>
/// <param name="Year">The production year.</param>
/// <param name="Kind">Film or series.</param>
/// <param name="State">How far the search has come.</param>
/// <param name="Voices">How many voices were found.</param>
/// <param name="SearchedAt">When it was last searched, or null when it never was.</param>
/// <param name="Article">The title of the French Wikipedia article last read, or null when none is known.</param>
public sealed record MediaStatus(Guid Id, string? Name, int? Year, MediaKind Kind, MediaState State, int Voices, DateTimeOffset? SearchedAt, string? Article);
