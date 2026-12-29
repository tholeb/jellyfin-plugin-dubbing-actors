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
    private const string Script = "<script src=\"../DubbingActors/section.js\" defer></script>";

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

        // Ask for the whole page as plain text: not compressed, not "unchanged", not a part of it.
        foreach (var header in new[] { HeaderNames.AcceptEncoding, HeaderNames.IfNoneMatch, HeaderNames.IfModifiedSince, HeaderNames.Range })
        {
            context.Request.Headers.Remove(header);
        }

        var response = context.Response;
        var body = response.Body;
        using var buffer = new MemoryStream();
        response.Body = buffer;
        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            response.Body = body;
        }

        var content = buffer.ToArray();
        if (response.StatusCode == StatusCodes.Status200OK && response.ContentType?.StartsWith(MediaTypeNames.Text.Html, StringComparison.Ordinal) == true)
        {
            content = AddScript(content);

            // These describe the page on disk, not the one we send.
            response.Headers.Remove(HeaderNames.ETag);
            response.Headers.Remove(HeaderNames.LastModified);
            response.ContentLength = content.Length;
        }

        await body.WriteAsync(content, context.RequestAborted).ConfigureAwait(false);
    }

    private static byte[] AddScript(byte[] page)
        => Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(page).Replace("</body>", Script + "</body>", StringComparison.OrdinalIgnoreCase));
}
