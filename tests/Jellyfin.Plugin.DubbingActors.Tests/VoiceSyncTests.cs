using Jellyfin.Data.Enums;
using Jellyfin.Plugin.DubbingActors.Api;
using Jellyfin.Plugin.DubbingActors.Sync;
using Jellyfin.Plugin.DubbingActors.Voices;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Jellyfin.Plugin.DubbingActors.Tests;

public sealed class VoiceSyncTests : IDisposable
{
    private static readonly Voice _neo = new("Jean-Pierre Michaël", "Neo", "Keanu Reeves");

    private readonly string _file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly FakeClock _clock = new();
    private readonly ILibraryManager _library = Substitute.For<ILibraryManager>();
    private readonly IMediaSourceManager _media = Substitute.For<IMediaSourceManager>();
    private readonly Dictionary<Guid, IReadOnlyList<PersonInfo>> _people = [];
    private readonly Dictionary<Guid, BaseItem> _items = [];
    private readonly FakeWeb _web = new();
    private readonly WaitingItems _waiting = new();
    private readonly VoiceCache _cache;
    private readonly VoiceSource _source;
    private readonly VoiceSync _sync;

    public VoiceSyncTests()
    {
        _cache = new VoiceCache(_file, _clock);
        var offline = Substitute.For<IHttpClientFactory>();
        offline.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_web, disposeHandler: false));
        _source = new VoiceSource(offline, _cache, _clock, NullLogger<VoiceSource>.Instance);
        _sync = new VoiceSync(_library, _media, _source);

        _library.GetItemById(Arg.Any<Guid>()).Returns(call => _items.GetValueOrDefault(call.Arg<Guid>()));
        _library.GetPeople(Arg.Any<BaseItem>()).Returns(call => _people.GetValueOrDefault(call.Arg<BaseItem>().Id, []));
        _library.UpdatePeopleAsync(Arg.Any<BaseItem>(), Arg.Any<IReadOnlyList<PersonInfo>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _people[call.Arg<BaseItem>().Id] = call.Arg<IReadOnlyList<PersonInfo>>();
                return Task.CompletedTask;
            });
        _cache.Set(new TmdbId(MediaKind.Movie, 603), "Matrix", [_neo]);
    }

    public void Dispose()
    {
        _source.Dispose();
        _web.Dispose();
        File.Delete(_file);
    }

    [Fact]
    public async Task GivesADubbedMovieItsVoices()
    {
        var movie = Movie("603", "en", "eng", "fre");
        _people[movie.Id] = [new PersonInfo { Name = "Keanu Reeves", Role = "Neo", Type = PersonKind.Actor }];

        await _sync.SyncAsync(movie, CancellationToken.None);

        Assert.Equal(["Keanu Reeves", "Jean-Pierre Michaël"], Names(movie));
    }

    [Theory]
    [InlineData("fr", "fre")]
    [InlineData("en", "eng")]
    public async Task RemovesVoicesOnceAMovieIsNoLongerDubbed(string original, string audio)
    {
        var movie = Movie("603", original, audio);
        _people[movie.Id] = VoiceCredits.Merge([], [_neo]);

        await _sync.SyncAsync(movie, CancellationToken.None);

        Assert.Empty(Names(movie));
    }

    [Fact]
    public async Task KeepsPeopleWhenTheLookupFails()
    {
        var movie = Movie("604", "en", "fre");
        _people[movie.Id] = VoiceCredits.Merge([], [_neo]);

        await _sync.SyncAsync(movie, CancellationToken.None);

        Assert.Equal(["Jean-Pierre Michaël"], Names(movie));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("tt0133093")]
    public async Task LeavesAMovieWithoutTmdbIdAlone(string? tmdbId)
    {
        var movie = Movie(tmdbId, "en", "fre");

        await _sync.SyncAsync(movie, CancellationToken.None);

        Assert.Empty(Names(movie));
    }

    [Fact]
    public async Task WritesOnlyWhenSomethingChanged()
    {
        var movie = Movie("603", "en", "fre");

        await _sync.SyncAsync(movie, CancellationToken.None);
        await _sync.SyncAsync(movie, CancellationToken.None);

        await _library.Received(1).UpdatePeopleAsync(movie, Arg.Any<IReadOnlyList<PersonInfo>>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("fre", 1)]
    [InlineData("eng", 0)]
    public async Task TreatsASeriesAsDubbedWhenAnyEpisodeIs(string lastEpisodeAudio, int voices)
    {
        var series = Add(new Series { OriginalLanguage = "en" }, "1399");
        var first = Add(new Episode(), null, "eng");
        var last = Add(new Episode(), null, lastEpisodeAudio);
        _library.GetItemList(Arg.Is<InternalItemsQuery>(query =>
            query.Recursive && query.AncestorIds.Contains(series.Id) && query.IncludeItemTypes.Contains(BaseItemKind.Episode))).Returns([first, last]);
        _cache.Set(new TmdbId(MediaKind.Series, 1399), "Matrix", [_neo]);

        await _sync.SyncAsync(series, CancellationToken.None);

        Assert.Equal(voices, Names(series).Count());
    }

    [Fact]
    public async Task ScheduledTaskCoversTheLibraryAndSurvivesOneBadItem()
    {
        var bad = Movie("603", "en", "fre");
        var good = Movie("603", "en", "fre");
        _media.GetMediaStreams(bad.Id).Returns(_ => throw new InvalidOperationException("broken"));
        _library.GetItemList(Arg.Is<InternalItemsQuery>(query =>
            query.Recursive && query.IncludeItemTypes.SequenceEqual(new[] { BaseItemKind.Movie, BaseItemKind.Series }))).Returns([bad, good]);
        var progress = new List<double>();
        var reporter = Substitute.For<IProgress<double>>();
        reporter.When(r => r.Report(Arg.Any<double>())).Do(call => progress.Add(call.Arg<double>()));

        await new VoiceSyncTask(_library, _sync, _waiting, NullLogger<VoiceSyncTask>.Instance).ExecuteAsync(reporter, CancellationToken.None);

        Assert.Equal(["Jean-Pierre Michaël"], Names(good));
        Assert.Equal([50, 100], progress);
    }

    [Fact]
    public async Task WorkerWaitsForARefreshToSettle()
    {
        var movie = Movie("603", "en", "fre");
        using var worker = new VoiceSyncWorker(_library, _sync, _waiting, _clock, NullLogger<VoiceSyncWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);

        _library.ItemUpdated += Raise.Event<EventHandler<ItemChangeEventArgs>>(_library, new ItemChangeEventArgs { Item = movie });

        await Eventually(() => Names(movie).Any());
        Assert.Contains(VoiceSyncWorker.Settle, _clock.Waits);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task WorkerSyncsTheSeriesOfANewEpisodeAndSurvivesFailures()
    {
        var broken = Movie("603", "en", "fre");
        _media.GetMediaStreams(broken.Id).Returns(_ => throw new InvalidOperationException("broken"));
        var series = Add(new Series { OriginalLanguage = "en" }, "1399");
        var episode = Add(new Episode { SeriesId = series.Id }, null, "fre");
        _library.GetItemList(Arg.Any<InternalItemsQuery>()).Returns([episode]);
        _cache.Set(new TmdbId(MediaKind.Series, 1399), "Matrix", [_neo]);
        using var worker = new VoiceSyncWorker(_library, _sync, _waiting, _clock, NullLogger<VoiceSyncWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);

        _library.ItemUpdated += Raise.Event<EventHandler<ItemChangeEventArgs>>(_library, new ItemChangeEventArgs { Item = broken });

        // Jellyfin announces an episode before it knows the series.
        _library.ItemAdded += Raise.Event<EventHandler<ItemChangeEventArgs>>(_library, new ItemChangeEventArgs { Item = new Episode { Id = episode.Id } });

        await Eventually(() => Names(series).Any());
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task WorkerWaitsAgainWhenTheItemChangesMeanwhile()
    {
        var movie = Movie("603", "en", "fre");
        using var worker = new VoiceSyncWorker(_library, _sync, _waiting, _clock, NullLogger<VoiceSyncWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        _clock.AfterWait = () =>
        {
            _clock.AfterWait = null;
            Assert.Empty(Names(movie));
            Update(movie);
        };

        Update(movie);

        await Eventually(() => Names(movie).Any());
        Assert.Equal([VoiceSyncWorker.Settle, VoiceSyncWorker.Settle], _clock.Waits);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task WorkerStopsListening()
    {
        using var worker = new VoiceSyncWorker(_library, _sync, _waiting, _clock, NullLogger<VoiceSyncWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.StopAsync(CancellationToken.None);

        _library.Received(1).ItemAdded -= Arg.Any<EventHandler<ItemChangeEventArgs>>();
        _library.Received(1).ItemUpdated -= Arg.Any<EventHandler<ItemChangeEventArgs>>();
    }

    [Fact]
    public async Task WorkerSkipsAnEpisodeWithoutSeriesAndOtherItems()
    {
        var orphan = Add(new Episode(), null, "fre");
        var person = Add(new Person(), null);
        var movie = Movie("603", "en", "fre");
        using var worker = new VoiceSyncWorker(_library, _sync, _waiting, _clock, NullLogger<VoiceSyncWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);

        foreach (var item in new BaseItem[] { orphan, person, movie })
        {
            _library.ItemUpdated += Raise.Event<EventHandler<ItemChangeEventArgs>>(_library, new ItemChangeEventArgs { Item = item });
        }

        await Eventually(() => Names(movie).Any());
        await worker.StopAsync(CancellationToken.None);
        _library.DidNotReceive().GetItemById(Guid.Empty);
        _library.DidNotReceive().GetItemById(person.Id);
    }

    [Fact]
    public async Task ListsWhatHappenedToEachMedia()
    {
        var found = Movie("603", "en", "fre");
        found.Name = "Matrix";
        found.ProductionYear = 1999;
        _cache.Set(new TmdbId(MediaKind.Series, 603), null, []);
        var none = Add(new Series { Name = "Empty" }, "603");
        var failed = Movie("604", "en", "fre");
        await _sync.SyncAsync(failed, CancellationToken.None);
        var waiting = Movie("605", "en", "fre");
        _waiting.Add([waiting.Id, found.Id]);
        Library(found, none, failed, waiting, Movie("606", "en", "fre"), Movie(null, "en", "fre"));

        Assert.Equal(
            [
                new MediaStatus(found.Id, "Matrix", 1999, MediaKind.Movie, MediaState.Found, 1, _clock.Now, "Matrix"),
                new MediaStatus(none.Id, "Empty", null, MediaKind.Series, MediaState.NotFound, 0, _clock.Now, null),
                new MediaStatus(failed.Id, failed.Name, null, MediaKind.Movie, MediaState.Failed, 0, _clock.Now, null),
                new MediaStatus(waiting.Id, waiting.Name, null, MediaKind.Movie, MediaState.Waiting, 0, null, null)
            ],
            Report());
    }

    [Fact]
    public async Task ListsTheMediaBeingSearched()
    {
        var movie = Movie("604", "en", "fre");
        Library(movie);
        MediaStatus? during = null;
        _web.OnRequest = () => during = Assert.Single(Report());

        await _sync.SyncAsync(movie, CancellationToken.None);

        Assert.Equal(MediaState.Searching, during?.State);
        Assert.Equal(MediaState.Failed, Assert.Single(Report()).State);
    }

    [Fact]
    public async Task ListsAnOutdatedAnswerUntilItIsSearchedAgain()
    {
        var movie = Movie("603", "en", "fre");
        Library(movie);
        var searched = _clock.Now;
        _clock.Now += TimeSpan.FromDays(31);

        Assert.Equal((MediaState.Found, searched), (Report()[0].State, Report()[0].SearchedAt));
        _waiting.Add([movie.Id]);
        Assert.Equal(MediaState.Waiting, Report()[0].State);
        _waiting.Remove(movie.Id);
        await _sync.SyncAsync(movie, CancellationToken.None);
        Assert.Equal(MediaState.Failed, Report()[0].State);
        _web.Answer(new HttpResponseMessage { Content = new StringContent("""{"results":{"bindings":[]}}""") });
        await _sync.SyncAsync(movie, CancellationToken.None);
        Assert.Equal(MediaState.NotFound, Report()[0].State);
    }

    [Fact]
    public async Task ScheduledTaskMarksTheRestOfTheLibraryAsWaiting()
    {
        var first = Movie("603", "en", "fre");
        var second = Movie("603", "en", "fre");
        Library(first, second);
        var during = (First: true, Second: false);
        _media.GetMediaStreams(first.Id).Returns(_ =>
        {
            during = (_waiting.Contains(first.Id), _waiting.Contains(second.Id));
            return [];
        });
        using var stop = new CancellationTokenSource();
        var reporter = Substitute.For<IProgress<double>>();
        reporter.When(r => r.Report(50)).Do(_ => stop.Cancel());
        _media.GetMediaStreams(second.Id).Returns(_ => throw new OperationCanceledException(stop.Token));

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => new VoiceSyncTask(_library, _sync, _waiting, NullLogger<VoiceSyncTask>.Instance).ExecuteAsync(reporter, stop.Token));

        Assert.Equal((false, true), during);
        Assert.False(_waiting.Contains(second.Id));
    }

    [Fact]
    public async Task ScheduledTaskStopsWaitingForMediaItNeverReached()
    {
        var movies = new BaseItem[] { Movie("603", "en", "fre"), Movie("603", "en", "fre"), Movie("603", "en", "fre") };
        Library(movies);
        using var stop = new CancellationTokenSource();
        _media.GetMediaStreams(movies[0].Id).Returns(_ =>
        {
            stop.Cancel();
            throw new OperationCanceledException(stop.Token);
        });

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => new VoiceSyncTask(_library, _sync, _waiting, NullLogger<VoiceSyncTask>.Instance)
                .ExecuteAsync(Substitute.For<IProgress<double>>(), stop.Token));

        Assert.All(movies, movie => Assert.False(_waiting.Contains(movie.Id)));
    }

    [Fact]
    public async Task WorkerMarksAnItemAsWaitingUntilItsTurn()
    {
        var movie = Movie("603", "en", "fre");
        using var worker = new VoiceSyncWorker(_library, _sync, _waiting, _clock, NullLogger<VoiceSyncWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        var whileSettling = false;
        _clock.AfterWait = () => whileSettling = _waiting.Contains(movie.Id);

        Update(movie);

        await Eventually(() => Names(movie).Any());
        Assert.True(whileSettling);
        Assert.False(_waiting.Contains(movie.Id));
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task SearchesAMediaAgainOnRequest()
    {
        var movie = Movie("603", "en", "fre");
        _people[movie.Id] = VoiceCredits.Merge([], [_neo]);
        Library(movie);
        var searched = _clock.Now;
        _clock.Now += TimeSpan.FromDays(1);
        using var worker = new VoiceSyncWorker(_library, _sync, _waiting, _clock, NullLogger<VoiceSyncWorker>.Instance);

        Assert.IsType<AcceptedResult>(Controller().SearchAgain(movie.Id, _library, worker));

        Assert.Equal((MediaState.Waiting, searched, "Matrix"), (Report()[0].State, Report()[0].SearchedAt, Report()[0].Article));
        _web.Answer(new HttpResponseMessage { Content = new StringContent("""{"results":{"bindings":[]}}""") });
        await worker.StartAsync(CancellationToken.None);
        await Eventually(() => Report()[0].State == MediaState.NotFound && !Names(movie).Any());
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task KeepsTheVoicesWhenTheRequestedSearchFails()
    {
        var movie = Movie("603", "en", "fre");
        _people[movie.Id] = VoiceCredits.Merge([], [_neo]);
        Library(movie);
        using var worker = new VoiceSyncWorker(_library, _sync, _waiting, _clock, NullLogger<VoiceSyncWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);

        Controller().SearchAgain(movie.Id, _library, worker);

        await Eventually(() => Report()[0].State == MediaState.Failed);
        Assert.Equal(["Jean-Pierre Michaël"], Names(movie));
        Assert.Equal("Matrix", Report()[0].Article);
        await worker.StopAsync(CancellationToken.None);

        // The worker is stopped, so the next request stays in the queue.
        Controller().SearchAgain(movie.Id, _library, worker);
        Assert.Equal(MediaState.Waiting, Report()[0].State);
    }

    [Fact]
    public void RefusesToSearchWhatCannotHaveVoices()
    {
        using var worker = new VoiceSyncWorker(_library, _sync, _waiting, _clock, NullLogger<VoiceSyncWorker>.Instance);
        var withoutTmdbId = Movie(null, "en", "fre");
        var episode = Add(new Episode(), "603", "fre");

        foreach (var id in new[] { withoutTmdbId.Id, episode.Id, Guid.NewGuid() })
        {
            Assert.IsType<NotFoundResult>(Controller().SearchAgain(id, _library, worker));
            Assert.False(_waiting.Contains(id));
        }

        Assert.NotNull(_cache.Get(new TmdbId(MediaKind.Movie, 603)));
    }

    // Two workers would leave the settings page queueing in one that never runs.
    [Fact]
    public void TheSettingsPageAndTheServerShareOneWorker()
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(_library)
            .AddSingleton(_media)
            .AddSingleton(Substitute.For<IHttpClientFactory>())
            .AddSingleton(Substitute.For<IApplicationPaths>());
        new PluginServiceRegistrator().RegisterServices(services, Substitute.For<IServerApplicationHost>());
        using var provider = services.BuildServiceProvider();

        Assert.Same(provider.GetRequiredService<VoiceSyncWorker>(), provider.GetServices<IHostedService>().Single());
    }

    private DubbingActorsController Controller() => new(_cache);

    private IReadOnlyList<MediaStatus> Report() => new MediaReport(_library, _source, _waiting).Get();

    private void Library(params BaseItem[] items)
        => _library.GetItemList(Arg.Is<InternalItemsQuery>(query =>
            query.Recursive && query.IncludeItemTypes.SequenceEqual(new[] { BaseItemKind.Movie, BaseItemKind.Series }))).Returns(items);

    private void Update(BaseItem item)
        => _library.ItemUpdated += Raise.Event<EventHandler<ItemChangeEventArgs>>(_library, new ItemChangeEventArgs { Item = item });

    private static async Task Eventually(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    private Movie Movie(string? tmdbId, string original, params string[] audio)
        => Add(new Movie { OriginalLanguage = original }, tmdbId, audio);

    private T Add<T>(T item, string? tmdbId, params string[] audio)
        where T : BaseItem
    {
        item.Id = Guid.NewGuid();
        if (tmdbId is not null)
        {
            item.ProviderIds["Tmdb"] = tmdbId;
        }

        _items[item.Id] = item;
        _media.GetMediaStreams(item.Id).Returns(
            [.. audio.Select(language => new MediaStream { Type = MediaStreamType.Audio, Language = language }),
             new MediaStream { Type = MediaStreamType.Subtitle, Language = "eng" }]);
        return item;
    }

    private IEnumerable<string> Names(BaseItem item) => _people.GetValueOrDefault(item.Id, []).Select(person => person.Name);
}
