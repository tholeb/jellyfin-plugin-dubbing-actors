using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.DubbingActors.Voices;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.DubbingActors.Sync;

/// <summary>
/// Lists the films and series that were searched, are being searched, or wait to be checked.
/// </summary>
/// <param name="libraryManager">Lists films and series.</param>
/// <param name="source">Knows the searches.</param>
/// <param name="waiting">Knows what waits.</param>
public sealed class MediaReport(ILibraryManager libraryManager, VoiceSource source, WaitingItems waiting)
{
    /// <summary>
    /// Gets the list. Media that never needed a search is left out.
    /// </summary>
    /// <returns>The list, in library order.</returns>
    public IReadOnlyList<MediaStatus> Get() => [.. libraryManager.GetFilmsAndSeries().Select(Describe).OfType<MediaStatus>()];

    private MediaStatus? Describe(BaseItem item)
    {
        if (TmdbId.Of(item) is not { } tmdbId)
        {
            return null;
        }

        var result = source.GetResult(tmdbId);
        if (result is not { IsCurrent: true } && waiting.Contains(item.Id))
        {
            result = new VoiceSearch(MediaState.Waiting, 0, result?.SearchedAt, false, result?.Article);
        }

        return result is null
            ? null
            : new MediaStatus(item.Id, item.Name, item.ProductionYear, tmdbId.Kind, result.State, result.Voices, result.SearchedAt, result.Article);
    }
}
