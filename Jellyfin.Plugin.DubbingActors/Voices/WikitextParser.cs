using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Reads French dubbing credits from the wikitext of a French Wikipedia article.
/// </summary>
public static partial class WikitextParser
{
    /// <summary>
    /// Finds the voices of the dub made in France.
    /// </summary>
    /// <param name="wikitext">The article source.</param>
    /// <returns>The voices, in article order, without duplicates.</returns>
    public static IReadOnlyList<Voice> Parse(string wikitext)
    {
        var voices = new List<Voice>();
        var sectionLevel = 0;

        foreach (var line in WikitextCleaner.Clean(wikitext).Split('\n', StringSplitOptions.TrimEntries))
        {
            var heading = HeadingRegex().Match(line);
            if (heading.Success)
            {
                sectionLevel = SectionLevelAfter(heading, sectionLevel);
            }
            else if (line.StartsWith('*'))
            {
                voices.AddRange(ReadBullet(line.TrimStart('*', ';', ' '), sectionLevel > 0));
            }
        }

        return voices.Distinct().ToList();
    }

    // The level of the "Voix françaises" heading we are under, or 0. Deeper headings stay inside it.
    private static int SectionLevelAfter(Match heading, int sectionLevel)
    {
        var level = heading.Groups["level"].Length;
        if (VoicesHeadingRegex().IsMatch(heading.Groups["title"].Value))
        {
            return level;
        }

        return level > sectionLevel ? sectionLevel : 0;
    }

    private static IEnumerable<Voice> ReadBullet(string text, bool inVoicesSection)
    {
        var credit = InlineCreditRegex().Match(text);
        if (credit.Success)
        {
            var original = ParenthesesRegex().Replace(credit.Groups["original"].Value, string.Empty).Trim();
            return ReadNames(credit.Groups["names"].Value, original)
                .Select(name => new Voice(name, ReadCharacter(credit.Groups["character"].Value), original));
        }

        var parts = text.Split(':', 2);
        return inVoicesSection && parts.Length == 2 && !CrewRegex().IsMatch(text)
            ? ReadNames(parts[0], null).Select(name => new Voice(name, ReadCharacter(parts[1]), null))
            : [];
    }

    private static IEnumerable<string> ReadNames(string names, string? original)
    {
        var french = QuebecRegex().Replace(names, string.Empty);
        return NameSeparatorRegex().Split(ParenthesesRegex().Replace(french, string.Empty))
            .Select(name => name.Trim())
            .Select(name => original is not null && SelfRegex().IsMatch(name) ? original : name)
            .Where(name => name.Length > 0 && char.IsUpper(name[0])); // Drops "?", "non doublé", "voix additionnelles".
    }

    // Articles often follow the name with a description: "Eames, le faussaire".
    private static string ReadCharacter(string text)
        => ParenthesesRegex().Replace(text, string.Empty).Split(',')[0].Trim(' ', ':', '.');

    [GeneratedRegex(@"^(?<level>=+)\s*(?<title>.*?)\s*=+$", RegexOptions.None, 1000)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^Voix fran[cç]aises?\b", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex VoicesHeadingRegex();

    // No colon before the credit: "Actor : Bubbles (VF : Bubulles)" translates the character's name.
    [GeneratedRegex(@"^(?<original>[^:]+?)\s*\(\s*VF(?: et VQ)?\s*:(?<names>(?:[^()]|\([^()]*\))*)\)(?<character>.*)$", RegexOptions.None, 1000)]
    private static partial Regex InlineCreditRegex();

    [GeneratedRegex(@"[\s;,/]*(?:\bet\s+)?\bVQ\b.*$", RegexOptions.None, 1000)]
    private static partial Regex QuebecRegex();

    [GeneratedRegex(@"\s+(?:et|puis|&)\s+|\s*[;,/]\s*", RegexOptions.None, 1000)]
    private static partial Regex NameSeparatorRegex();

    [GeneratedRegex(@"\s*\([^()]*\)", RegexOptions.None, 1000)]
    private static partial Regex ParenthesesRegex();

    [GeneratedRegex(@"^(?:elle|lui)-même$", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex SelfRegex();

    [GeneratedRegex(@"^(?:Studio|Société|Direct(?:ion|eur|rice)|Adapt(?:ation|ateur|atrice)|Dialogues|Traduction|Enregistrement|Mixage|Montage|Supervision|Source|Version|Doublage)s?\b", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex CrewRegex();
}
