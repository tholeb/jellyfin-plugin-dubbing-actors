using System;
using System.Collections.Generic;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.DubbingActors.Sync;

/// <summary>
/// The library queries the plugin shares.
/// </summary>
public static class LibraryManagerExtensions
{
    /// <summary>
    /// Lists everything that can have voices.
    /// </summary>
    /// <param name="libraryManager">The library.</param>
    /// <returns>All films and series.</returns>
    public static IReadOnlyList<BaseItem> GetFilmsAndSeries(this ILibraryManager libraryManager)
    {
        ArgumentNullException.ThrowIfNull(libraryManager);
        return libraryManager.GetItemList(new InternalItemsQuery { IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series], Recursive = true });
    }
}
