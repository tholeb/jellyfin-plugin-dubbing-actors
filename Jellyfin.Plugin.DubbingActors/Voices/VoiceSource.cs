using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Net;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Finds French voices: Wikidata gives the French article of a TMDb ID, Wikipedia gives its credits.
/// </summary>
/// <param name="httpClientFactory">Creates HTTP clients.</param>
/// <param name="cache">Remembers earlier lookups.</param>
/// <param name="clock">The time source.</param>
/// <param name="logger">The logger.</param>
public sealed partial class VoiceSource(IHttpClientFactory httpClientFactory, VoiceCache cache, TimeProvider clock, ILogger<VoiceSource> logger) : IDisposable
{
    private const int Attempts = 3;
    private static readonly TimeSpan _spacing = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _shortestDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _longestWait = TimeSpan.FromMinutes(2);

    // Wikimedia asks clients to send one request at a time.
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private readonly ConcurrentDictionary<TmdbId, DateTimeOffset> _failures = [];
    private volatile TmdbId? _searching;
    private DateTimeOffset _nextRequest = DateTimeOffset.MinValue;

    /// <inheritdoc />
    public void Dispose() => _oneAtATime.Dispose();

    /// <summary>
    /// Finds the French voices of a film or series.
    /// </summary>
    /// <param name="tmdbId">The film or series.</param>
    /// <param name="cancellationToken">Stops the lookup.</param>
    /// <returns>The voices, or null when the lookup failed and says nothing about them.</returns>
    public async Task<IReadOnlyList<Voice>?> FindAsync(TmdbId tmdbId, CancellationToken cancellationToken)
    {
        await _oneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (cache.Get(tmdbId) is { } known)
            {
                return known;
            }

            _searching = tmdbId;
            var (article, voices) = await SearchAsync(tmdbId, cancellationToken).ConfigureAwait(false);
            cache.Set(tmdbId, article, voices);
            _failures.TryRemove(tmdbId, out _);
            LogFound(voices.Count, tmdbId.Kind, tmdbId.Number, article);
            return voices;
        }
        catch (Exception exception) when (IsLookupFailure(exception, cancellationToken))
        {
            _failures[tmdbId] = clock.GetUtcNow();
            LogFailed(exception, tmdbId.Kind, tmdbId.Number);
            return null;
        }
        finally
        {
            _searching = null;
            _oneAtATime.Release();
        }
    }

    /// <summary>
    /// Describes the running or latest search for a film or series.
    /// </summary>
    /// <param name="tmdbId">The film or series.</param>
    /// <returns>Its result, or null when it was never searched.</returns>
    public VoiceSearch? GetResult(TmdbId tmdbId)
    {
        var known = cache.GetResult(tmdbId);
        if (tmdbId == _searching)
        {
            return new VoiceSearch(MediaState.Searching, 0, null, true, known?.Article);
        }

        return _failures.TryGetValue(tmdbId, out var failedAt)
            ? new VoiceSearch(MediaState.Failed, 0, failedAt, false, known?.Article)
            : known;
    }

    // Network trouble, a timeout, or an answer that does not have the expected shape.
    private static bool IsLookupFailure(Exception exception, CancellationToken cancellationToken)
        => exception is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or RegexMatchTimeoutException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    private async Task<(string? Article, IReadOnlyList<Voice> Voices)> SearchAsync(TmdbId tmdbId, CancellationToken cancellationToken)
    {
        var (french, english) = await FindArticlesAsync(tmdbId, cancellationToken).ConfigureAwait(false);
        if (french is not null)
        {
            return (french, WikitextParser.Parse(await ReadArticleAsync(french, cancellationToken).ConfigureAwait(false)));
        }

        var voices = english is null ? [] : await ReadVoiceActorsAsync(english, cancellationToken).ConfigureAwait(false);
        return (voices.Count > 0 ? $"Spécial:Recherche/{Mentions(english!)}" : null, voices);
    }

    private async Task<(string? French, string? English)> FindArticlesAsync(TmdbId tmdbId, CancellationToken cancellationToken)
    {
        // A film without a French article can still be in those of its voice actors, which name it by its English article.
        const string EnglishArticle = "OPTIONAL { ?english schema:about ?item; schema:isPartOf <https://en.wikipedia.org/>. }";

        // An anime series without an article is usually covered by the article of the manga it adapts.
        // OPTIONAL starts from the item; a UNION would make Wikidata go through every article.
        const string AdaptedWork = "OPTIONAL { ?item wdt:P31 wd:Q63952888; wdt:P144 ?work. ?adapted schema:about ?work; schema:isPartOf <https://fr.wikipedia.org/>. }";
        var (property, fallback) = tmdbId.Kind == MediaKind.Movie ? ("P4947", EnglishArticle) : ("P4983", AdaptedWork);
        var query = $"SELECT ?article ?english WHERE {{ ?item wdt:{property} \"{tmdbId.Number}\". OPTIONAL {{ ?own schema:about ?item; schema:isPartOf <https://fr.wikipedia.org/>. }} {fallback} BIND(COALESCE(?own, ?adapted) AS ?article) FILTER(BOUND(?article) || BOUND(?english)) }} ORDER BY DESC(BOUND(?article)) LIMIT 1";
        using var answer = await GetAsync($"https://query.wikidata.org/sparql?format=json&query={Uri.EscapeDataString(query)}", cancellationToken).ConfigureAwait(false);

        return answer.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray()
            .Select(binding => (Title(binding, "article"), Title(binding, "english")))
            .FirstOrDefault();
    }

    private static string? Title(JsonElement binding, string article)
        => binding.TryGetProperty(article, out var url)
            ? Uri.UnescapeDataString(url.GetProperty("value").GetString()!.Split("/wiki/")[^1])
            : null;

    private async Task<IReadOnlyList<Voice>> ReadVoiceActorsAsync(string englishArticle, CancellationToken cancellationToken)
    {
        // Only voice actors of the VF: those of Quebec have their own categories.
        const string VoiceActors = "incategory:\"Acteur français de doublage|Actrice française de doublage|Acteur belge de doublage|Actrice belge de doublage\"";
        var search = Uri.EscapeDataString($"{Mentions(englishArticle)} {VoiceActors}");
        using var answer = await GetAsync($"https://fr.wikipedia.org/w/api.php?action=query&generator=search&gsrnamespace=0&gsrlimit=50&gsrsearch={search}&prop=revisions&rvprop=content&rvslots=main&format=json&formatversion=2", cancellationToken).ConfigureAwait(false);

        // Absent when Wikipedia sent only part of the pages: better no answer than half a cast.
        _ = answer.RootElement.GetProperty("batchcomplete");
        return answer.RootElement.TryGetProperty("query", out var query)
            ? [.. query.GetProperty("pages").EnumerateArray()
                .Select(page => (Title: page.GetProperty("title").GetString()!, Source: Source(page)))
                .OrderBy(page => page.Title, StringComparer.Ordinal)
                .SelectMany(page => FilmographyParser.Parse(page.Title, page.Source, englishArticle.Replace('_', ' ')))
                .Distinct()]
            : [];
    }

    private static string Mentions(string article) => $"insource:\"{article.Replace('_', ' ').Replace("\"", string.Empty, StringComparison.Ordinal)}\"";

    private async Task<string> ReadArticleAsync(string title, CancellationToken cancellationToken)
    {
        using var answer = await GetAsync($"https://fr.wikipedia.org/w/api.php?action=query&prop=revisions&rvprop=content&rvslots=main&redirects=1&format=json&formatversion=2&titles={Uri.EscapeDataString(title)}", cancellationToken).ConfigureAwait(false);

        return Source(answer.RootElement.GetProperty("query").GetProperty("pages").EnumerateArray().First());
    }

    private static string Source(JsonElement page)
        => page.TryGetProperty("revisions", out var revisions)
            ? revisions.EnumerateArray().First().GetProperty("slots").GetProperty("main").GetProperty("content").GetString() ?? string.Empty
            : string.Empty;

    private async Task<JsonDocument> GetAsync(string url, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            await WaitForTurnAsync(cancellationToken).ConfigureAwait(false);
            using var client = httpClientFactory.CreateClient(NamedClient.Default);
            using var response = await client.GetAsync(new Uri(url), cancellationToken).ConfigureAwait(false);
            _nextRequest = clock.GetUtcNow() + _spacing;

            if (BusyDelay(response) is { } delay)
            {
                _nextRequest = clock.GetUtcNow() + delay;
                LogBusy(new Uri(url).Host, delay);
                if (attempt < Attempts)
                {
                    continue;
                }
            }

            response.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        }
    }

    // How long a busy server wants us to wait, or null when it is not busy.
    private static TimeSpan? BusyDelay(HttpResponseMessage response)
        => response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable
            ? TimeSpan.FromTicks(Math.Max(_shortestDelay.Ticks, response.Headers.RetryAfter?.Delta?.Ticks ?? 0))
            : null;

    private Task WaitForTurnAsync(CancellationToken cancellationToken)
    {
        var wait = _nextRequest - clock.GetUtcNow();
        if (wait > _longestWait)
        {
            throw new HttpRequestException($"The server asked not to be called before {_nextRequest:u}.");
        }

        return wait > TimeSpan.Zero ? Task.Delay(wait, clock, cancellationToken) : Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Found {Count} French voices for {Kind} {TmdbId} in article {Article}")]
    private partial void LogFound(int count, MediaKind kind, int tmdbId, string? article);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Host} is busy and asked to wait {Delay}")]
    private partial void LogBusy(string host, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not look up French voices for {Kind} {TmdbId}, will try again later")]
    private partial void LogFailed(Exception exception, MediaKind kind, int tmdbId);
}
