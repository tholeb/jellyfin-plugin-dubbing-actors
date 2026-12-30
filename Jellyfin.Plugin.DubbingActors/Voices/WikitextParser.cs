using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Reads French voices from the source of a French Wikipedia article.
/// </summary>
public static partial class WikitextParser
{
    /// <summary>
    /// Reads the voices credited in an article.
    /// </summary>
    /// <param name="wikitext">The article source.</param>
    /// <returns>The voices, in article order, without duplicates.</returns>
    public static IReadOnlyList<Voice> Parse(string wikitext)
    {
        var voices = new List<Voice>();
        var section = new Section(0, 0);
        var character = string.Empty;
        WikitextTable? table = null;

        foreach (var line in WikitextCleaner.Clean(wikitext).Split('\n', StringSplitOptions.TrimEntries))
        {
            var heading = HeadingRegex().Match(line);
            if (heading.Success)
            {
                section = section.After(heading.Groups["level"].Length, heading.Groups["title"].Value);
                character = string.Empty;
            }
            else if (line.StartsWith("{|", StringComparison.Ordinal))
            {
                table = new WikitextTable();
            }
            else if (line.StartsWith("|}", StringComparison.Ordinal))
            {
                voices.AddRange(CastTable.Read(table?.End() ?? []).SelectMany(ReadRow));
                table = null;
            }
            else if (line.StartsWith(';'))
            {
                character = ReadCharacter(line.TrimStart(';', ' '));
            }
            else if (line.StartsWith(':') && character.Length > 0)
            {
                voices.AddRange(ReadInlineCredit(line.TrimStart(':', ' '), character));
            }
            else
            {
                table?.Add(line);
                if (line.StartsWith('*')) // Lists can also be laid out in a table.
                {
                    voices.AddRange(ReadBullet(line.TrimStart('*', ';', ' '), section.HasVoices));
                }
            }
        }

        return voices.Distinct().ToList();
    }

    private static IEnumerable<Voice> ReadBullet(string text, bool inVoicesSection)
    {
        if (InlineCreditRegex().IsMatch(text))
        {
            return ReadInlineCredit(text, string.Empty);
        }

        var parts = text.Split(':', 2);
        return inVoicesSection && parts.Length == 2 && !CrewRegex().IsMatch(text)
            ? ReadNames(parts[0], null).Select(name => new Voice(name, ReadCharacter(parts[1]), null))
            : [];
    }

    // "Actor (VF : names) : character". The character can also be the title above the credit.
    private static IEnumerable<Voice> ReadInlineCredit(string text, string title)
    {
        var credit = InlineCreditRegex().Match(text);
        var original = ParenthesesRegex().Replace(credit.Groups["original"].Value, string.Empty).Trim();
        var character = ReadCharacter(credit.Groups["character"].Value);
        return ReadNames(credit.Groups["names"].Value, original)
            .Select(name => new Voice(name, character.Length > 0 ? character : title, original));
    }

    private static IEnumerable<Voice> ReadRow(CastTable.Credit credit)
    {
        var original = ReadNames(credit.Original, null).FirstOrDefault();
        return ReadNames(credit.Names, original).Select(name => new Voice(name, ReadCharacter(credit.Character), original));
    }

    private static IEnumerable<string> ReadNames(string names, string? original)
    {
        var french = OtherVersionRegex().Replace(names, string.Empty);
        return NameSeparatorRegex().Split(ParenthesesRegex().Replace(french, string.Empty))
            .Select(name => name.Trim())
            .Select(name => original is not null && SelfRegex().IsMatch(name) ? original : name)
            .Where(name => name.Length > 0 && char.IsUpper(name[0]) && !NotANameRegex().IsMatch(name)); // Drops "?" and "non doublé" too.
    }

    // Articles often follow the name with a description: "Eames, le faussaire".
    private static string ReadCharacter(string text)
        => ParenthesesRegex().Replace(text, string.Empty).Split(',')[0].Trim(' ', ':', '.');

    [GeneratedRegex(@"^(?<level>=+)\s*(?<title>.*?)\s*=+$", RegexOptions.None, 1000)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^Voix fran[cç]aises?\b", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex VoicesHeadingRegex();

    // Too vague on their own: "Version française" can also be about books or discs.
    [GeneratedRegex(@"^(?:Version|(?:\w+ )?doublage) fran[cç]aise?\b", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex FrenchVersionHeadingRegex();

    [GeneratedRegex(@"^(?:Distribution|Doublage|Casting|Voix|Interprétation)\b", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex CastHeadingRegex();

    // No colon before the credit: "Actor : Bubbles (VF : Bubulles)" translates the character's name.
    // Other versions can come first: "(VA : name ; VF : name)".
    [GeneratedRegex(@"^(?<original>[^:]+?)[\s,]*\(\s*(?:(?:[^()]|\([^()]*\))*?(?:[;,/]|\bet\b)\s*)?VF(?: et VQ)?\s*:(?<names>(?:[^()]|\([^()]*\))*)\)(?<character>.*)$", RegexOptions.None, 1000)]
    private static partial Regex InlineCreditRegex();

    // Quebec, English, original or Japanese version, when listed after the French one.
    [GeneratedRegex(@"[\s;,/]*(?:\bet\s+)?\bV[QAOJ]\b.*$", RegexOptions.None, 1000)]
    private static partial Regex OtherVersionRegex();

    [GeneratedRegex(@"\s+(?:et|puis|&)\s+|\s*[;,/]\s*", RegexOptions.None, 1000)]
    private static partial Regex NameSeparatorRegex();

    [GeneratedRegex(@"^(?:Voix|Non|Aucune?|Inconnue?)\b|\d", RegexOptions.None, 1000)]
    private static partial Regex NotANameRegex();

    [GeneratedRegex(@"\s*\([^()]*\)", RegexOptions.None, 1000)]
    private static partial Regex ParenthesesRegex();

    [GeneratedRegex(@"^(?:elle|lui)-même$", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex SelfRegex();

    [GeneratedRegex(@"^(?:Studio|Société|Direct(?:ion|eur|rice)|Adapt(?:ation|ateur|atrice)|Dialogues|Traduction|Enregistrement|Mixage|Montage|Supervision|Source|Version|Doublage)s?\b", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex CrewRegex();

    // The levels of the cast and French voices headings we are under, or 0. Deeper headings stay inside them.
    private readonly record struct Section(int CastLevel, int VoicesLevel)
    {
        public bool HasVoices => VoicesLevel > 0;

        public Section After(int level, string title)
        {
            var cast = level > CastLevel ? CastLevel : 0;
            var isVoices = VoicesHeadingRegex().IsMatch(title) || (cast > 0 && FrenchVersionHeadingRegex().IsMatch(title));
            var voices = level > VoicesLevel ? VoicesLevel : 0;
            return new Section(cast == 0 && CastHeadingRegex().IsMatch(title) ? level : cast, isVoices ? level : voices);
        }
    }
}
