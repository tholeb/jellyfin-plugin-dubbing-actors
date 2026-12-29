using System.Globalization;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// What TMDb calls a film or series. Films and series are numbered separately.
/// </summary>
/// <param name="Kind">The kind of media.</param>
/// <param name="Number">The number.</param>
public sealed record TmdbId(MediaKind Kind, int Number)
{
    /// <summary>
    /// Reads the TMDb ID of an item.
    /// </summary>
    /// <param name="item">A film or series.</param>
    /// <returns>The ID, or null when it has none.</returns>
    public static TmdbId? Of(BaseItem item)
        => int.TryParse(item.GetProviderId(MetadataProvider.Tmdb), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? new TmdbId(item is Series ? MediaKind.Series : MediaKind.Movie, number)
            : null;
}
