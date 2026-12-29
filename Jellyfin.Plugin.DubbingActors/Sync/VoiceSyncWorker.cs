using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DubbingActors.Sync;

/// <summary>
/// Syncs films and series soon after Jellyfin adds or refreshes them.
/// </summary>
/// <param name="libraryManager">Raises the changes.</param>
/// <param name="sync">Syncs one item.</param>
/// <param name="clock">The time source.</param>
/// <param name="logger">The logger.</param>
public sealed partial class VoiceSyncWorker(ILibraryManager libraryManager, VoiceSync sync, TimeProvider clock, ILogger<VoiceSyncWorker> logger) : BackgroundService
{
    /// <summary>
    /// How long an item must stay unchanged. Jellyfin raises the event before it writes the item's
    /// people, so syncing at once would be overwritten.
    /// </summary>
    internal static readonly TimeSpan Settle = TimeSpan.FromSeconds(5);

    private readonly Channel<Guid> _queue = Channel.CreateUnbounded<Guid>();
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _lastChange = new();

    /// <inheritdoc />
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        libraryManager.ItemAdded += OnItemChanged;
        libraryManager.ItemUpdated += OnItemChanged;
        return base.StartAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        libraryManager.ItemAdded -= OnItemChanged;
        libraryManager.ItemUpdated -= OnItemChanged;
        return base.StopAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var id in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            await WaitUntilSettledAsync(id, stoppingToken).ConfigureAwait(false);
            await SyncAsync(id, stoppingToken).ConfigureAwait(false);
        }
    }

    private void OnItemChanged(object? sender, ItemChangeEventArgs e)
    {
        Guid? id = e.Item switch
        {
            Movie or Series => e.Item.Id,
            Episode episode => episode.SeriesId,
            _ => null
        };
        if (id is null)
        {
            return;
        }

        // Queued once; later changes only push the time back.
        var now = clock.GetUtcNow();
        if (_lastChange.TryAdd(id.Value, now))
        {
            _queue.Writer.TryWrite(id.Value);
        }
        else
        {
            _lastChange[id.Value] = now;
        }
    }

    private async Task WaitUntilSettledAsync(Guid id, CancellationToken cancellationToken)
    {
        DateTimeOffset lastChange;
        do
        {
            lastChange = _lastChange[id];
            var wait = lastChange + Settle - clock.GetUtcNow();
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, clock, cancellationToken).ConfigureAwait(false);
            }
        }
        while (!_lastChange.TryRemove(KeyValuePair.Create(id, lastChange))); // Fails when the item changed meanwhile.
    }

    private async Task SyncAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            if (libraryManager.GetItemById(id) is { } item)
            {
                await sync.SyncAsync(item, cancellationToken).ConfigureAwait(false);
            }
        }
#pragma warning disable CA1031 // The worker must outlive one bad item.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            LogFailed(exception, id);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not sync the French voices of item {Id}")]
    private partial void LogFailed(Exception exception, Guid id);
}
