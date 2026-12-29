namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// How far the search for a film's or series' voices has come.
/// </summary>
public enum MediaState
{
    /// <summary>Wikipedia is being asked right now.</summary>
    Searching,

    /// <summary>It will be checked soon.</summary>
    Waiting,

    /// <summary>The last search failed and will be tried again.</summary>
    Failed,

    /// <summary>Voices were found.</summary>
    Found,

    /// <summary>Wikipedia lists no French voices.</summary>
    NotFound
}
