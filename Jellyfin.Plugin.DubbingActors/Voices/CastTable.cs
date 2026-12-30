using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Finds the French voices in a table whose header names the characters and their voices.
/// </summary>
internal static partial class CastTable
{
    /// <summary>
    /// Reads the credits of a table.
    /// </summary>
    /// <param name="rows">The rows of the table.</param>
    /// <returns>The credits as written, one for each French cell. None when the table is about something else.</returns>
    public static IEnumerable<Credit> Read(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var headerRow = rows.ToList().FindIndex(row => row.Any(IsFrench));
        var header = rows.ElementAtOrDefault(headerRow) ?? [];
        var character = CharacterColumn(header);
        if (character < 0)
        {
            return [];
        }

        var original = OriginalColumn(header);
        var french = Enumerable.Range(0, header.Count).Where(column => IsFrench(header[column])).ToList();
        return rows.Skip(headerRow + 1)
            .Where(row => Cell(row, character) != header[character]) // The second line of a header.
            .SelectMany(row => french.Select(column => new Credit(Cell(row, column), Cell(row, character), Cell(row, original))))
            .Where(credit => credit.Names != credit.Original && credit.Names != credit.Character); // One merged cell: not a French voice.
    }

    private static string Cell(IReadOnlyList<string> row, int column) => row.ElementAtOrDefault(column) ?? string.Empty;

    private static bool IsFrench(string heading) => FrenchRegex().IsMatch(heading) && !QuebecRegex().IsMatch(heading);

    // Some tables leave the heading above the characters blank.
    private static int CharacterColumn(IReadOnlyList<string> header)
    {
        var named = IndexOf(header, CharacterRegex().IsMatch);
        return named < 0 && header.Count > 0 && header[0].Length == 0 ? 0 : named;
    }

    // The voices of the original version, rather than those of another dub.
    private static int OriginalColumn(IReadOnlyList<string> header)
    {
        var certain = IndexOf(header, OriginalRegex().IsMatch);
        return certain < 0 ? IndexOf(header, EnglishRegex().IsMatch) : certain;
    }

    private static int IndexOf(IReadOnlyList<string> header, Predicate<string> matches) => header.ToList().FindIndex(matches);

    [GeneratedRegex(@"^(?:(?:Voix|Versions?|Doublages?|Doubl(?:eur|euse)s?|Act(?:eur|rice)s?|Comédiens?|Interprètes?)\b.*\b)?fran[cç]ais|^VF\b", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex FrenchRegex();

    [GeneratedRegex(@"qu[ée]b|canad|\bVF?Q\b", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex QuebecRegex();

    [GeneratedRegex(@"^(?:Personnages?|Rôles?)\b", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex CharacterRegex();

    [GeneratedRegex(@"^(?:VO\b|Japonais|(?:Voix|Version|Doublage|Doubleurs?|Seiyūs?)\b.*\b(?:originale?|japonaise?)|(?:Act(?:eur|rice)s?|Interprètes?|Comédiens?)(?! fran))", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex OriginalRegex();

    [GeneratedRegex(@"^(?:Voix|Version)\b.*\b(?:anglaise|américaine)", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex EnglishRegex();

    /// <summary>
    /// A row of the table, as written.
    /// </summary>
    /// <param name="Names">The French voices.</param>
    /// <param name="Character">The character.</param>
    /// <param name="Original">The original actors, or empty.</param>
    internal sealed record Credit(string Names, string Character, string Original);
}
