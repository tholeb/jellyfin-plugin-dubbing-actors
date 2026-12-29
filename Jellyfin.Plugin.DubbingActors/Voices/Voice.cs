namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// One French dubbing credit.
/// </summary>
/// <param name="Actor">The voice actor.</param>
/// <param name="Character">The character, empty when unknown.</param>
/// <param name="OriginalActor">The actor being dubbed, or null for animation.</param>
public sealed record Voice(string Actor, string Character, string? OriginalActor);
