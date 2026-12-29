using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.DubbingActors.Voices;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.DubbingActors.Sync;

/// <summary>
/// Gives a film or series the French voices it should have.
/// </summary>
/// <param name="libraryManager">Reads and writes people.</param>
/// <param name="mediaSourceManager">Reads audio tracks.</param>
/// <param name="source">Finds voices.</param>
public sealed class VoiceSync(ILibraryManager libraryManager, IMediaSourceManager mediaSourceManager, VoiceSource source)
{
    /// <summary>
    /// Brings an item's voices up to date. Running it again changes nothing.
    /// </summary>
    /// <param name="item">A film or series.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>A task.</returns>
    public async Task SyncAsync(BaseItem item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        var voices = await FindVoicesAsync(item, cancellationToken).ConfigureAwait(false);
        if (voices is null)
        {
            return;
        }

        var existing = libraryManager.GetPeople(item);
        var people = VoiceCredits.Merge(existing, voices);
        if (!people.Select(Credit).SequenceEqual(existing.Select(Credit)))
        {
            await libraryManager.UpdatePeopleAsync(item, people, cancellationToken).ConfigureAwait(false);
        }
    }

    private static (string Name, string? Role, PersonKind Type) Credit(PersonInfo person) => (person.Name, person.Role, person.Type);

    private async Task<IReadOnlyList<Voice>?> FindVoicesAsync(BaseItem item, CancellationToken cancellationToken)
    {
        if (!int.TryParse(item.GetProviderId(MetadataProvider.Tmdb), NumberStyles.None, CultureInfo.InvariantCulture, out var tmdbId)
            || !DubbingRule.IsDubbed(item.OriginalLanguage, AudioLanguages(item)))
        {
            return [];
        }

        var kind = item is Series ? MediaKind.Series : MediaKind.Movie;
        return await source.FindAsync(kind, tmdbId, cancellationToken).ConfigureAwait(false);
    }

    // Lazy, so a series stops at its first dubbed episode.
    private IEnumerable<string?> AudioLanguages(BaseItem item)
    {
        IEnumerable<BaseItem> videos = item is Series
            ? libraryManager.GetItemList(new InternalItemsQuery { AncestorIds = [item.Id], IncludeItemTypes = [BaseItemKind.Episode], Recursive = true })
            : [item];
        return videos
            .SelectMany(video => mediaSourceManager.GetMediaStreams(video.Id))
            .Where(stream => stream.Type == MediaStreamType.Audio)
            .Select(stream => stream.Language);
    }
}
