using System.Net;
using System.Reflection;
using Jellyfin.Plugin.DubbingActors.Api;
using Jellyfin.Plugin.DubbingActors.Voices;
using Jellyfin.Plugin.DubbingActors.Web;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Jellyfin.Plugin.DubbingActors.Tests;

public sealed class SectionInjectorTests : IDisposable
{
    private const string Page = "<html><body><p>Été</p></body></html>";
    // Another build has another address, so no browser or proxy can answer with an old script.
    private static readonly string _pageWithScript = $"<html><body><p>Été</p><script src=\"../DubbingActors/section.js?v={typeof(Plugin).Module.ModuleVersionId:N}\" defer></script></body></html>";

    private readonly string _web = Directory.CreateTempSubdirectory().FullName;
    private bool _enabled = true;

    public SectionInjectorTests()
    {
        File.WriteAllText(Path.Combine(_web, "index.html"), Page);
        File.WriteAllText(Path.Combine(_web, "other.html"), Page);
    }

    public void Dispose() => Directory.Delete(_web, recursive: true);

    [Theory]
    [InlineData("/web/", "")]
    [InlineData("/web/index.html", "")]
    [InlineData("/media/web/index.html", "/media")]
    public async Task AddsTheScriptToTheWebClient(string path, string baseUrl)
    {
        using var client = await StartAsync(baseUrl);

        Assert.Equal(_pageWithScript, await client.GetStringAsync(path));
    }

    [Fact]
    public async Task AddsTheScriptWhateverTheBrowserHasCached()
    {
        using var client = await StartAsync();
        using var first = await client.GetAsync("/web/index.html");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/web/index.html");
        request.Headers.Add("Accept-Encoding", "br, gzip");
        request.Headers.Add("If-None-Match", "*");
        request.Headers.IfModifiedSince = DateTimeOffset.UtcNow.AddDays(1);
        request.Headers.Range = new(0, 3);

        using var response = await client.SendAsync(request);

        Assert.Null(first.Headers.ETag); // Otherwise the browser would later compare it with the page on disk.
        Assert.Null(first.Content.Headers.LastModified);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(_pageWithScript, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task LeavesOtherPagesAlone()
    {
        using var client = await StartAsync();

        Assert.Equal(Page, await client.GetStringAsync("/web/other.html"));
    }

    [Fact]
    public async Task LeavesThePageAloneWhenTurnedOff()
    {
        _enabled = false;
        using var client = await StartAsync();

        Assert.Equal(Page, await client.GetStringAsync("/web/index.html"));
    }

    [Fact]
    public async Task PassesErrorsThrough()
    {
        File.Delete(Path.Combine(_web, "index.html"));
        using var client = await StartAsync();

        using var response = await client.GetAsync("/web/index.html");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task LeavesAnHtmlErrorPageAlone()
    {
        File.Delete(Path.Combine(_web, "index.html"));
        using var client = await StartAsync(last: async context =>
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(Page);
        });

        using var response = await client.GetAsync("/web/index.html");

        Assert.Equal(Page, await response.Content.ReadAsStringAsync());
    }

    // Jellyfin replaces "${...}" in plugin pages with translations, which breaks template strings.
    [Fact]
    public void SettingsPageHasNothingJellyfinWouldTranslate()
    {
        using var page = new StreamReader(typeof(Plugin).Assembly.GetManifestResourceStream(typeof(Plugin), "Web.configPage.html")!);

        Assert.DoesNotContain("${", page.ReadToEnd(), StringComparison.Ordinal);
    }

    [Fact]
    public void ServesTheSectionScript()
    {
        var file = Assert.IsType<FileStreamResult>(new DubbingActorsController(new VoiceCache("unused", TimeProvider.System)).GetSectionScript());

        using var reader = new StreamReader(file.FileStream);
        Assert.Contains("Voix françaises", reader.ReadToEnd(), StringComparison.Ordinal);
        Assert.StartsWith("text/javascript", file.ContentType, StringComparison.Ordinal);
        var caching = typeof(DubbingActorsController).GetMethod(nameof(DubbingActorsController.GetSectionScript))!.GetCustomAttribute<ResponseCacheAttribute>();
        Assert.Equal((0, ResponseCacheLocation.None), (caching?.Duration, caching?.Location));
    }

    [Fact]
    public void ClearsTheCache()
    {
        var path = Path.Combine(_web, "cache.json");
        var cache = new VoiceCache(path, TimeProvider.System);
        cache.Set(new TmdbId(MediaKind.Movie, 1), null, []);

        Assert.IsType<NoContentResult>(new DubbingActorsController(cache).ClearCache());

        Assert.False(File.Exists(path));
    }

    [Theory]
    [InlineData(nameof(DubbingActorsController.GetMedia))]
    [InlineData(nameof(DubbingActorsController.SearchAgain))]
    [InlineData(nameof(DubbingActorsController.ClearCache))]
    public void OnlyAdministratorsCanUseTheSettingsPageActions(string action)
        => Assert.Equal(
            Policies.RequiresElevation,
            typeof(DubbingActorsController).GetMethod(action)!.GetCustomAttribute<AuthorizeAttribute>()?.Policy);

    private async Task<HttpClient> StartAsync(string baseUrl = "", RequestDelegate? last = null)
    {
        // Same order as Jellyfin: compression, then static files, under the base URL.
        var host = await new HostBuilder().ConfigureWebHost(builder => builder
            .UseTestServer()
            .ConfigureServices(services => services
                .AddResponseCompression()
                .AddSingleton<IStartupFilter>(new SectionInjector(() => _enabled)))
            .Configure(app => app.Map(baseUrl, main =>
            {
                var files = new PhysicalFileProvider(_web);
                main.UseResponseCompression();
                main.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files, RequestPath = "/web" });
                main.UseStaticFiles(new StaticFileOptions { FileProvider = files, RequestPath = "/web" });
                if (last is not null)
                {
                    main.Run(last);
                }
            }))).StartAsync();
        return host.GetTestClient();
    }
}
