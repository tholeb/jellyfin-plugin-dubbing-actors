using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Puts voices in the order of the cast.
/// </summary>
public sealed partial class CastOrder
{
    private readonly List<Member> _cast;

    /// <summary>
    /// Initializes a new instance of the <see cref="CastOrder"/> class.
    /// </summary>
    /// <param name="people">An item's people, without its voices.</param>
    public CastOrder(IEnumerable<PersonInfo> people)
    {
        // The order in which Jellyfin shows them.
        _cast = [.. people
            .Where(person => person.Type is PersonKind.Actor or PersonKind.GuestStar)
            .OrderBy(person => person.SortOrder ?? int.MaxValue)
            .ThenBy(person => person.Type == PersonKind.Actor ? 0 : 1)
            .Select(person => new Member(person.Name, Words(person.Role)))];
    }

    /// <summary>
    /// Sorts voices like the actors they dub. Someone who dubs an actor outside the cast comes last.
    /// </summary>
    /// <param name="voices">The voices, in article order.</param>
    /// <returns>The sorted voices.</returns>
    public IEnumerable<Voice> Sort(IEnumerable<Voice> voices)
    {
        ArgumentNullException.ThrowIfNull(voices);
        var placed = new List<(Voice Voice, int Position)>();
        foreach (var voice in voices)
        {
            // Animation names no original actor, and TMDb may name the character in another language.
            // Articles list main roles first, so such a voice stays with the one before it.
            var unknown = voice.OriginalActor is not null ? int.MaxValue : placed.Count > 0 ? placed[^1].Position : 0;
            placed.Add((voice, PositionOf(voice) ?? unknown));
        }

        return placed.OrderBy(entry => entry.Position).Select(entry => entry.Voice);
    }

    // By original actor, else by character.
    private int? PositionOf(Voice voice)
    {
        var position = _cast.FindIndex(member => IsSame(member.Name, voice.OriginalActor));
        if (position < 0)
        {
            var character = Words(voice.Character);
            position = _cast.FindIndex(member => IsSameCharacter(member.Role, character));
        }

        return position < 0 ? null : position;
    }

    private static bool IsSame(string? first, string? second)
        => CultureInfo.InvariantCulture.CompareInfo.Compare(first, second, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0;

    // Wikipedia may say "Woody" where TMDb says "Shérif Woody", or the other way round.
    private static bool IsSameCharacter(HashSet<string> role, HashSet<string> character)
        => role.Count > 0 && character.Count > 0 && (role.IsSubsetOf(character) || character.IsSubsetOf(role));

    private static HashSet<string> Words(string? text)
        => new(WordRegex().Matches(NoteRegex().Replace(text ?? string.Empty, string.Empty)).Select(match => match.Value), StringComparer.OrdinalIgnoreCase);

    // "(voix)", "(voice)", "(uncredited)"
    [GeneratedRegex(@"\([^)]*\)", RegexOptions.None, 1000)]
    private static partial Regex NoteRegex();

    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+", RegexOptions.None, 1000)]
    private static partial Regex WordRegex();

    private sealed record Member(string Name, HashSet<string> Role);
}
