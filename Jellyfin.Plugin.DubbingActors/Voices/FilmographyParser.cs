using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Reads the roles a voice actor dubbed in one film from the source of their French Wikipedia article.
/// </summary>
public static partial class FilmographyParser
{
    /// <summary>
    /// Reads the credits for a film without a French article. The article names such a film by its English article,
    /// so another film with the same title is never mistaken for it.
    /// </summary>
    /// <param name="title">The title of the voice actor's article.</param>
    /// <param name="wikitext">The article source.</param>
    /// <param name="film">The title of the film's English article.</param>
    /// <returns>The credits that name a character.</returns>
    public static IEnumerable<Voice> Parse(string title, string wikitext, string film)
    {
        ArgumentNullException.ThrowIfNull(wikitext);
        var actor = WithoutNotes(title);
        var dubbingLevel = 0;
        string? dubbed = null; // "* Actor dans :" stands above the films in which they are dubbed.

        foreach (var line in wikitext.Split('\n', StringSplitOptions.TrimEntries))
        {
            var heading = HeadingRegex().Match(line);
            if (heading.Success)
            {
                var level = heading.Groups["level"].Length;
                dubbingLevel = level > dubbingLevel ? dubbingLevel : 0;
                dubbingLevel = dubbingLevel == 0 && heading.Groups["dubbing"].Success ? level : dubbingLevel;
                dubbed = null;
            }
            else if (dubbingLevel > 0 && line.StartsWith('*'))
            {
                if (!line.StartsWith("**", StringComparison.Ordinal))
                {
                    var group = GroupRegex().Match(WikitextCleaner.Clean(line));
                    dubbed = group.Success ? group.Groups["actor"].Value : null;
                }

                if (ReadCredit(line, film, actor, dubbed) is { } voice)
                {
                    yield return voice;
                }
            }
        }
    }

    private static Voice? ReadCredit(string line, string film, string actor, string? dubbed)
    {
        var entry = FilmRegex().Match(line);
        if (!entry.Success || EnglishArticle(entry.Groups["link"].Value.Split('|', StringSplitOptions.TrimEntries)) != film)
        {
            return null;
        }

        var credit = CreditRegex().Match(WikitextCleaner.Clean(entry.Groups["credit"].Value));
        var character = credit.Groups["character"].Value.Split(',')[0].Trim();
        return character.Any(char.IsLetter) // "?" when unknown.
            ? new Voice(actor, character, dubbed ?? OriginalActor(credit.Groups["notes"].Value))
            : null;
    }

    // {{Lien|langue=en|trad=English title|fr=French title}}. English is the default, and so is the same title.
    private static string? EnglishArticle(string[] arguments)
        => (WikitextCleaner.Argument(arguments, "langue") ?? "en") == "en"
            ? WikitextCleaner.Argument(arguments, "trad") ?? WikitextCleaner.Argument(arguments, "fr") ?? WikitextCleaner.Positional(arguments).FirstOrDefault()
            : null;

    // "(Actor) (voix)": only the actor starts with a capital.
    private static string? OriginalActor(string notes)
        => NoteRegex().Matches(notes).Select(note => WithoutNotes(note.Groups["text"].Value))
            .FirstOrDefault(text => text.Length > 0 && char.IsUpper(text[0]));

    private static string WithoutNotes(string text) => NoteRegex().Replace(text, string.Empty).Trim();

    [GeneratedRegex(@"^(?<level>=+)\s*(?<dubbing>Doublage\b)?.*=$", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^\*\s*(?<actor>[^:]+?) dans\b[^:]*:?$", RegexOptions.None, 1000)]
    private static partial Regex GroupRegex();

    [GeneratedRegex(@"^\*.*?''\{\{Lien(?<link>\|[^{}]*)\}\}''(?<credit>.*)$", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex FilmRegex();

    // "(year) : character (notes)"
    [GeneratedRegex(@"^\s*(?:\([^()]*\)\s*)?:(?<character>[^()]*)(?<notes>.*)$", RegexOptions.None, 1000)]
    private static partial Regex CreditRegex();

    [GeneratedRegex(@"\((?<text>(?:[^()]|\([^()]*\))*)\)", RegexOptions.None, 1000)]
    private static partial Regex NoteRegex();
}
