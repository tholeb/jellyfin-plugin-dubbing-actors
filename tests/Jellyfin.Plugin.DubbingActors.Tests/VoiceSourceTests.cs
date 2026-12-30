using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Jellyfin.Plugin.DubbingActors.Voices;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Jellyfin.Plugin.DubbingActors.Tests;

public sealed class VoiceSourceTests : IDisposable
{
    private const string Matrix = "* [[Keanu Reeves]] {{Doublage|VF=Jean-Pierre Michaël}} : Neo";
    private static readonly Voice _neo = new("Jean-Pierre Michaël", "Neo", "Keanu Reeves");

    private readonly string _file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly FakeClock _clock = new();
    private readonly FakeWeb _web = new();

    public void Dispose() => File.Delete(_file);

    [Fact]
    public async Task ReadsTheFrenchArticleOfAMovie()
    {
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/Matrix_%28film%29"), Wikipedia(Matrix));

        Assert.Equal([_neo], await Find(MediaKind.Movie, 603));
        Assert.Contains("wdt:P4947 \"603\"", _web.Requests[0], StringComparison.Ordinal);
        Assert.Contains("titles=Matrix_(film)", _web.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task LooksUpSeriesByTheirOwnProperty()
    {
        _web.Answer(Wikidata(null));

        Assert.Empty((await Find(MediaKind.Series, 603))!);
        Assert.Contains("wdt:P4983 \"603\"", _web.Requests.Single(), StringComparison.Ordinal);
    }

    // Nana (2006) has no article of its own: its voices are in the article of the manga.
    [Fact]
    public async Task FallsBackToTheAdaptedWorkForAnimeSeriesOnly()
    {
        _web.Answer(Wikidata(null), Wikidata(null));

        await Find(MediaKind.Series, 56568);
        await Find(MediaKind.Movie, 603);

        Assert.Contains("wdt:P31 wd:Q63952888; wdt:P144 ?work", _web.Requests[0], StringComparison.Ordinal);
        Assert.DoesNotContain("P144", _web.Requests[1], StringComparison.Ordinal);
    }

    // La captura (2026) has no French article, but the pages of its voice actors credit them.
    [Fact]
    public async Task ReadsVoiceActorsPagesWhenAMovieHasNoFrenchArticle()
    {
        _web.Answer(
            WikidataEnglish("https://en.wikipedia.org/wiki/Facing_El_Chapo"),
            VoiceActors(
                ("Pascal Casanova", "== Doublage ==\n* 2026 : ''{{Lien|trad=Facing El Chapo|fr=La Captura}}'' : El Chapo ({{Lien|langue=es|Héctor Kotsifakis}})"),
                ("Boris Rehlinger", "== Doublage ==\n* 2026 : ''{{Lien|trad=Facing El Chapo|fr=La Captura}}'' : Hector Rosales (Noé Hernández)")));

        Assert.Equal(
            [new Voice("Boris Rehlinger", "Hector Rosales", "Noé Hernández"), new Voice("Pascal Casanova", "El Chapo", "Héctor Kotsifakis")],
            await Find(MediaKind.Movie, 1621552));
        Assert.Contains("insource:\"Facing El Chapo\" incategory:\"Acteur français de doublage|", _web.Requests[1], StringComparison.Ordinal);
        Assert.Equal("Spécial:Recherche/insource:\"Facing El Chapo\"", Source().GetResult(new TmdbId(MediaKind.Movie, 1621552))?.Article);

        await Find(MediaKind.Movie, 1621552);
        Assert.Equal(2, _web.Requests.Count);
    }

    [Fact]
    public async Task FindsNoVoicesWhenNoVoiceActorCreditsTheMovie()
    {
        _web.Answer(WikidataEnglish("https://en.wikipedia.org/wiki/The_Rescue_(2021_film)"), Json("""{"batchcomplete":true}"""));

        Assert.Empty((await Find(MediaKind.Movie, 680058))!);
        Assert.Null(Source().GetResult(new TmdbId(MediaKind.Movie, 680058))?.Article);
    }

    // Part of the pages, or an error, must not be remembered as the whole cast.
    [Theory]
    [InlineData("""{"continue":{"rvcontinue":"1|2"},"query":{"pages":[{"title":"A"}]}}""")]
    [InlineData("""{"error":{"code":"internal_api_error"}}""")]
    public async Task FailsWhenVoiceActorsPagesAreIncomplete(string body)
    {
        _web.Answer(WikidataEnglish("https://en.wikipedia.org/wiki/Facing_El_Chapo"), Json(body));

        Assert.Null(await Find(MediaKind.Movie, 1621552));
    }

    [Fact]
    public async Task SearchesAgainOnlyWhatAnotherVersionDidNotFind()
    {
        var version = typeof(VoiceCache).Assembly.GetName().Version!.ToString();
        _web.Answer(Wikidata(null), Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix));
        await Find(MediaKind.Movie, 603);
        await Find(MediaKind.Movie, 604);
        var saved = await File.ReadAllTextAsync(_file);
        Assert.Contains(version, saved, StringComparison.Ordinal);
        await File.WriteAllTextAsync(_file, saved.Replace(version, "1.0.0.0", StringComparison.Ordinal));

        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix));

        Assert.Equal([_neo], await Find(MediaKind.Movie, 603));
        Assert.Equal([_neo], await Find(MediaKind.Movie, 604));
        Assert.Equal(5, _web.Requests.Count);
    }

    [Fact]
    public async Task ReturnsNoVoicesForAMissingPage()
    {
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Json("""{"query":{"pages":[{"title":"X","missing":true}]}}"""));

        Assert.Empty((await Find(MediaKind.Movie, 1))!);
    }

    [Fact]
    public async Task RemembersVoicesAcrossRestartsFor30Days()
    {
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix));
        await Find(MediaKind.Movie, 603);

        _clock.Now += TimeSpan.FromDays(29);
        Assert.Equal([_neo], await Find(MediaKind.Movie, 603));
        Assert.Equal(2, _web.Requests.Count);

        _clock.Now += TimeSpan.FromDays(2);
        _web.Answer(Wikidata(null));
        Assert.Empty((await Find(MediaKind.Movie, 603))!);
    }

    [Fact]
    public async Task RemembersAnEmptyAnswerFor7Days()
    {
        _web.Answer(Wikidata(null));
        await Find(MediaKind.Movie, 603);

        _clock.Now += TimeSpan.FromDays(6);
        Assert.Empty((await Find(MediaKind.Movie, 603))!);

        _clock.Now += TimeSpan.FromDays(2);
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix));
        Assert.Equal([_neo], await Find(MediaKind.Movie, 603));
    }

    [Fact]
    public async Task KeepsMoviesAndSeriesWithTheSameIdApart()
    {
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix), Wikidata(null));

        Assert.Equal([_neo], await Find(MediaKind.Movie, 603));
        Assert.Empty((await Find(MediaKind.Series, 603))!);
    }

    [Fact]
    public async Task WaitsAsLongAsTheServerAsks()
    {
        _web.Answer(Busy(27), Wikidata(null));

        Assert.Empty((await Find(MediaKind.Movie, 603))!);
        Assert.Contains(TimeSpan.FromSeconds(27), _clock.Waits);
    }

    [Fact]
    public async Task GivesUpWhenAskedToWaitTooLong()
    {
        _web.Answer(Busy(3600));
        using var source = Source();

        Assert.Null(await source.FindAsync(new TmdbId(MediaKind.Movie, 603), CancellationToken.None));
        Assert.Null(await source.FindAsync(new TmdbId(MediaKind.Movie, 604), CancellationToken.None));

        Assert.Single(_web.Requests); // The second film does not disturb a server that said to come back later.
        Assert.Empty(_clock.Waits);

        _clock.Now += TimeSpan.FromHours(1);
        _web.Answer(Wikidata(null));
        Assert.Empty((await source.FindAsync(new TmdbId(MediaKind.Movie, 604), CancellationToken.None))!);
    }

    [Fact]
    public async Task FailsWithoutRememberingWhenTheServerStaysBusy()
    {
        _web.Answer(Busy(1), Busy(1), Busy(1));
        Assert.Null(await Find(MediaKind.Movie, 603));
        Assert.Equal(3, _web.Requests.Count);

        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix));
        Assert.Equal([_neo], await Find(MediaKind.Movie, 603));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("[]")]
    public async Task FailsOnAnUnexpectedAnswer(string body)
    {
        _web.Answer(Json(body));

        Assert.Null(await Find(MediaKind.Movie, 603));
    }

    [Fact]
    public async Task FailsOnAServerErrorWhateverItsBody()
    {
        var error = Wikidata(null);
        error.StatusCode = HttpStatusCode.InternalServerError;
        _web.Answer(error);

        Assert.Null(await Find(MediaKind.Movie, 603));
        Assert.Single(_web.Requests);
    }

    [Fact]
    public async Task RetriesABusyServerThatGivesNoDelay()
    {
        _web.Answer(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable), Wikidata(null));

        Assert.Empty((await Find(MediaKind.Movie, 603))!);
        Assert.Equal([TimeSpan.FromSeconds(10)], _clock.Waits);
    }

    // Wikipedia may ask for 1 second again and again, which would use up every attempt at once.
    [Fact]
    public async Task WaitsLongerThanAVeryShortRetryAfter()
    {
        var busy = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        busy.Headers.RetryAfter = new(TimeSpan.FromSeconds(1));
        _web.Answer(busy, Wikidata(null));

        await Find(MediaKind.Movie, 603);

        Assert.Equal([TimeSpan.FromSeconds(10)], _clock.Waits);
    }

    [Fact]
    public async Task FailsWhenARequestTimesOut()
    {
        _web.TimesOut = true;

        Assert.Null(await Find(MediaKind.Movie, 603));
    }

    [Fact]
    public async Task FailsWhenTheNetworkIsDown()
    {
        Assert.Null(await Find(MediaKind.Movie, 603)); // Nothing queued: the fake throws HttpRequestException.
    }

    [Fact]
    public async Task StopsWhenCancelled()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Source().FindAsync(new TmdbId(MediaKind.Movie, 603), cancelled.Token));
    }

    [Fact]
    public async Task SpacesRequestsOneSecondApart()
    {
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix));

        await Find(MediaKind.Movie, 603);

        Assert.Equal([TimeSpan.FromSeconds(1)], _clock.Waits);
    }

    [Fact]
    public async Task TreatsACorruptCacheAsEmpty()
    {
        await File.WriteAllTextAsync(_file, "{ broken");
        _web.Answer(Wikidata(null));

        Assert.Empty((await Find(MediaKind.Movie, 603))!);
    }

    [Fact]
    public async Task AsksAgainOnceTheCacheIsCleared()
    {
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix), Wikidata(null));
        await Find(MediaKind.Movie, 603);

        new VoiceCache(_file, _clock).Clear();

        Assert.Empty((await Find(MediaKind.Movie, 603))!);
    }

    [Fact]
    public async Task RemembersWhichArticleItRead()
    {
        var movie = new TmdbId(MediaKind.Movie, 603);
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/Matrix_%28film%29"), Wikipedia("No credits here."));
        await Find(MediaKind.Movie, 603);
        using var source = Source();

        Assert.Equal("Matrix_(film)", source.GetResult(movie)?.Article);

        _clock.Now += TimeSpan.FromDays(8);
        string? during = null;
        _web.OnRequest = () => during = source.GetResult(movie)?.Article;
        Assert.Null(await source.FindAsync(movie, CancellationToken.None));
        Assert.Equal("Matrix_(film)", during);
        Assert.Equal((MediaState.Failed, "Matrix_(film)"), (source.GetResult(movie)?.State, source.GetResult(movie)?.Article));
    }

    [Fact]
    public async Task AsksAgainOnceAnAnswerIsMarkedOutdated()
    {
        var movie = new TmdbId(MediaKind.Movie, 603);
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix));
        await Find(MediaKind.Movie, 603);
        var before = new VoiceCache(_file, _clock).GetResult(movie);

        new VoiceCache(_file, _clock).MarkOutdated(movie);

        Assert.Equal(before! with { IsCurrent = false }, new VoiceCache(_file, _clock).GetResult(movie));
        _web.Answer(Wikidata(null));
        Assert.Empty((await Find(MediaKind.Movie, 603))!);
        Assert.True(new VoiceCache(_file, _clock).GetResult(movie)?.IsCurrent);
    }

    [Fact]
    public void HasNothingToMarkOutdatedForAnUnknownMovie()
    {
        var cache = new VoiceCache(_file, _clock);

        cache.MarkOutdated(new TmdbId(MediaKind.Movie, 603));

        Assert.Null(cache.GetResult(new TmdbId(MediaKind.Movie, 603)));
    }

    // Version 1.1 did not save the article, so its voices would have no link for up to 30 days.
    [Fact]
    public async Task AsksAgainForVoicesSavedWithoutTheirArticle()
    {
        await File.WriteAllTextAsync(_file, """{"Movie-603":{"Expires":"2027-01-20T00:00:00+00:00","Voices":[{"Actor":"A","Character":"B","OriginalActor":null}]}}""");
        _web.Answer(Wikidata("https://fr.wikipedia.org/wiki/X"), Wikipedia(Matrix));

        Assert.Equal([_neo], await Find(MediaKind.Movie, 603));
        Assert.Equal("X", new VoiceCache(_file, _clock).GetResult(new TmdbId(MediaKind.Movie, 603))?.Article);
    }

    // A new source each time, as after a server restart.
    private Task<IReadOnlyList<Voice>?> Find(MediaKind kind, int id) => Source().FindAsync(new TmdbId(kind, id), CancellationToken.None);

    private VoiceSource Source()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_web, disposeHandler: false));
        return new VoiceSource(factory, new VoiceCache(_file, _clock), _clock, NullLogger<VoiceSource>.Instance);
    }

    private static HttpResponseMessage Wikidata(string? article) => Json(JsonSerializer.Serialize(new
    {
        results = new { bindings = article is null ? [] : new[] { new { article = new { value = article } } } }
    }));

    private static HttpResponseMessage WikidataEnglish(string article) => Json(JsonSerializer.Serialize(new
    {
        results = new { bindings = new[] { new { english = new { value = article } } } }
    }));

    private static HttpResponseMessage VoiceActors(params (string Title, string Wikitext)[] pages) => Json(JsonSerializer.Serialize(new
    {
        batchcomplete = true,
        query = new { pages = pages.Select(page => new { title = page.Title, revisions = new[] { new { slots = new { main = new { content = page.Wikitext } } } } }) }
    }));

    private static HttpResponseMessage Wikipedia(string wikitext) => Json(JsonSerializer.Serialize(new
    {
        query = new { pages = new[] { new { revisions = new[] { new { slots = new { main = new { content = wikitext } } } } } } }
    }));

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static HttpResponseMessage Busy(int seconds)
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
        return response;
    }
}
