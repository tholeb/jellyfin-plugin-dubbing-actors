using System;
using System.IO;
using System.Net.Mime;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Jellyfin.Plugin.DubbingActors.Web;

/// <summary>
/// Adds the section script to Jellyfin's web page as it is served. The file on disk stays as it is.
/// </summary>
/// <param name="isEnabled">Tells whether the section is turned on.</param>
public sealed class SectionInjector(Func<bool> isEnabled) : IStartupFilter
{
    // The ID differs in every build, so an update is never hidden by a script that a browser or proxy kept.
    private static readonly string _script = $"<script src=\"../DubbingActors/section.js?v={typeof(Plugin).Module.ModuleVersionId:N}\" defer></script>";

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        => app =>
        {
            app.Use(InvokeAsync);
            next(app);
        };

    private static bool IsWebClient(HttpRequest request)
        => HttpMethods.IsGet(request.Method)
            && request.Path.Value is { } path
            && (path.EndsWith("/web/", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/web/index.html", StringComparison.OrdinalIgnoreCase));

    private async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (!isEnabled() || !IsWebClient(context.Request))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var page = await CaptureAsync(context, next).ConfigureAwait(false);
        if (IsPage(context.Response))
        {
            page = AddScript(page);

            // These describe the page on disk, not the one we send.
            context.Response.Headers.Remove(HeaderNames.ETag);
            context.Response.Headers.Remove(HeaderNames.LastModified);
            context.Response.ContentLength = page.Length;
        }

        await context.Response.Body.WriteAsync(page, context.RequestAborted).ConfigureAwait(false);
    }

    private static async Task<byte[]> CaptureAsync(HttpContext context, RequestDelegate next)
    {
        // Ask for the whole page as plain text: not compressed, not "unchanged", not a part of it.
        foreach (var header in new[] { HeaderNames.AcceptEncoding, HeaderNames.IfNoneMatch, HeaderNames.IfModifiedSince, HeaderNames.Range })
        {
            context.Request.Headers.Remove(header);
        }

        var body = context.Response.Body;
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            context.Response.Body = body;
        }

        return buffer.ToArray();
    }

    private static bool IsPage(HttpResponse response)
        => response.StatusCode == StatusCodes.Status200OK
            && response.ContentType?.StartsWith(MediaTypeNames.Text.Html, StringComparison.Ordinal) == true;

    private static byte[] AddScript(byte[] page)
        => Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(page).Replace("</body>", _script + "</body>", StringComparison.OrdinalIgnoreCase));
}
