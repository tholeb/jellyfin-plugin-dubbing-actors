using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DubbingActors.Sync;

/// <summary>
/// Syncs the whole library: films that were there before the plugin, and lookups that failed.
/// </summary>
/// <param name="libraryManager">Lists films and series.</param>
/// <param name="sync">Syncs one item.</param>
/// <param name="logger">The logger.</param>
public sealed partial class VoiceSyncTask(ILibraryManager libraryManager, VoiceSync sync, ILogger<VoiceSyncTask> logger) : IScheduledTask
{
    /// <inheritdoc />
    public string Name => "Find French voices";

    /// <inheritdoc />
    public string Key => "DubbingActorsVoiceSync";

    /// <inheritdoc />
    public string Description => "Adds the French voice actors to films and series dubbed into French.";

    /// <inheritdoc />
    public string Category => "Dubbing Actors";

    /// <inheritdoc />
    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var items = libraryManager.GetItemList(new InternalItemsQuery { IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series], Recursive = true });
        for (var i = 0; i < items.Count; i++)
        {
            try
            {
                await sync.SyncAsync(items[i], cancellationToken).ConfigureAwait(false);
            }
#pragma warning disable CA1031 // One bad item must not keep the rest of the library from its voices.
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
            {
                LogFailed(exception, items[i].Name);
            }

            progress.Report(100.0 * (i + 1) / items.Count);
        }
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        => [new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(4).Ticks }];

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not sync the French voices of {Item}")]
    private partial void LogFailed(Exception exception, string item);
}
