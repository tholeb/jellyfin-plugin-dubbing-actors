using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Stores voices as Jellyfin guest stars, which the web client shows in a row of their own.
/// </summary>
public static partial class VoiceCredits
{
    /// <summary>
    /// Replaces the voices among an item's people.
    /// </summary>
    /// <param name="existing">The item's people.</param>
    /// <param name="voices">The voices it should have.</param>
    /// <returns>Everyone else in their order, then the voices in the order of the actors they dub.</returns>
    public static IReadOnlyList<PersonInfo> Merge(IReadOnlyList<PersonInfo> existing, IReadOnlyList<Voice> voices)
    {
        var others = existing.Where(person => !IsVoice(person)).ToList();
        return [.. others, .. new CastOrder(others).Sort(voices).Select(ToPerson)];
    }

    private static PersonInfo ToPerson(Voice voice)
    {
        var suffix = voice.OriginalActor switch
        {
            null => "(voix française)",
            var actor when VowelRegex().IsMatch(actor) => $"(voix d'{actor})",
            var actor => $"(voix de {actor})"
        };
        return new PersonInfo
        {
            Name = voice.Actor,
            Role = $"{voice.Character} {suffix}".TrimStart(),
            Type = PersonKind.GuestStar
        };
    }

    private static bool IsVoice(PersonInfo person)
        => person.Type == PersonKind.GuestStar && VoiceRoleRegex().IsMatch(person.Role ?? string.Empty);

    // Web/voiceSection.js recognises voices by the same suffix.
    [GeneratedRegex(@"\(voix (?:de .+|d'.+|française)\)$", RegexOptions.None, 1000)]
    private static partial Regex VoiceRoleRegex();

    [GeneratedRegex("^[aeiouàâéèêëîïôöûü]", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex VowelRegex();
}
