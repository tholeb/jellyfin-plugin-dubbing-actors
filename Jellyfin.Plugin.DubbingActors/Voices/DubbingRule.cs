using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Decides whether a film or series is dubbed into French.
/// </summary>
public static class DubbingRule
{
    private static readonly string[] _french = ["fr", "fra", "fre"];

    /// <summary>
    /// Tells whether an item that was not made in French has a French audio track.
    /// </summary>
    /// <param name="originalLanguage">The original language. When unknown it is taken as foreign: French films have no French dubbing credits to find.</param>
    /// <param name="audioLanguages">The languages of the audio tracks.</param>
    /// <returns>True when the item is dubbed into French.</returns>
    public static bool IsDubbed(string? originalLanguage, IEnumerable<string?> audioLanguages)
        => !IsFrench(originalLanguage) && audioLanguages.Any(IsFrench);

    private static bool IsFrench(string? language)
        => _french.Contains(language?.Split('-')[0], StringComparer.OrdinalIgnoreCase);
}
