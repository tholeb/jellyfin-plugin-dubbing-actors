using System.Net.Mime;
using Jellyfin.Plugin.DubbingActors.Voices;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.DubbingActors.Api;

/// <summary>
/// Serves the section script and the settings page's actions.
/// </summary>
/// <param name="cache">The remembered lookups.</param>
[ApiController]
[Route("DubbingActors")]
public sealed class DubbingActorsController(VoiceCache cache) : ControllerBase
{
    /// <summary>
    /// Gets the script that titles the French voices section. Public, like the page that loads it.
    /// </summary>
    /// <returns>The script.</returns>
    [HttpGet("section.js")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult GetSectionScript()
        => File(
            typeof(Plugin).Assembly.GetManifestResourceStream(typeof(Plugin), "Web.voiceSection.js")!,
            MediaTypeNames.Text.JavaScript + "; charset=utf-8");

    /// <summary>
    /// Forgets every lookup, so the next sync asks Wikipedia again.
    /// </summary>
    /// <returns>Nothing.</returns>
    [HttpDelete("Cache")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public ActionResult ClearCache()
    {
        cache.Clear();
        return NoContent();
    }
}
