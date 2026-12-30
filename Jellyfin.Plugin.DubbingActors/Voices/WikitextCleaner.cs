using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Turns wikitext into plain lines, keeping bullets and headings.
/// </summary>
internal static partial class WikitextCleaner
{
    // Every VF credit comes out as "(VF : name)", so the parser knows one inline layout.
    private static readonly Dictionary<string, Func<string[], string>> _templates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Doublage"] = parts => Argument(parts, "VF") is { Length: > 0 } names ? $"(VF : {names})" : string.Empty,
        ["Doublage japonais"] = parts => parts.ElementAtOrDefault(2) is { Length: > 0 } names ? $"{parts[1]} (VF : {names})" : string.Empty,
        ["Japonais"] = parts => Positional(parts).FirstOrDefault() ?? string.Empty,
        ["VF"] = _ => "VF",
        ["Lien"] = parts => Argument(parts, "texte") ?? Positional(parts).FirstOrDefault() ?? Argument(parts, "fr") ?? string.Empty,
        ["Langue"] = parts => Positional(parts).LastOrDefault() ?? string.Empty,
        ["Nobr"] = parts => Positional(parts).FirstOrDefault() ?? string.Empty,
        ["Nombre"] = parts => string.Join(' ', Positional(parts)),
        ["M."] = WithName,
        ["Mr."] = WithName,
        ["Mme"] = WithName,
        ["Mlle"] = WithName,
        ["Dr"] = WithName,
        ["Dre"] = WithName,
        ["Pr"] = WithName
    };

    public static string Clean(string wikitext)
    {
        var text = NoiseRegex().Replace(wikitext, string.Empty);
        text = LinkRegex().Replace(text, "$1");
        text = ResolveTemplates(text);
        text = LineBreakRegex().Replace(text, ", ");
        text = TagRegex().Replace(text, string.Empty);
        text = QuotesOrBracesRegex().Replace(text, string.Empty);
        text = SpaceRegex().Replace(WebUtility.HtmlDecode(text), " ");
        return DottedVersionRegex().Replace(text, "V$1");
    }

    private static string ResolveTemplates(string text)
    {
        // Innermost first, so nested templates are plain text when their parent is read.
        string previous;
        do
        {
            previous = text;
            text = TemplateRegex().Replace(text, match => Render(match.Groups[1].Value));
        }
        while (text != previous);

        return text;
    }

    private static string Render(string template)
    {
        var parts = template.Split('|', StringSplitOptions.TrimEntries);
        return _templates.TryGetValue(parts[0], out var render) ? render(parts) : string.Empty;
    }

    private static string WithName(string[] parts) => string.Join(' ', Positional(parts).Prepend(parts[0]));

    private static IEnumerable<string> Positional(string[] parts)
        => parts.Skip(1).Where(part => part.Length > 0 && !part.Contains('=', StringComparison.Ordinal));

    private static string? Argument(string[] parts, string name)
        => parts.Select(part => part.Split('=', 2, StringSplitOptions.TrimEntries))
            .FirstOrDefault(pair => pair.Length == 2 && pair[0] == name)?[1];

    [GeneratedRegex(@"<!--.*?-->|<ref[^>]*/>|<ref[^>]*>.*?</ref>", RegexOptions.Singleline | RegexOptions.IgnoreCase, 1000)]
    private static partial Regex NoiseRegex();

    [GeneratedRegex(@"\[\[(?:[^|\[\]]*\|)?([^\[\]]*)\]\]", RegexOptions.None, 1000)]
    private static partial Regex LinkRegex();

    // One line only: column templates wrap whole lists and must not swallow them.
    [GeneratedRegex(@"\{\{([^{}\n]*)\}\}", RegexOptions.None, 1000)]
    private static partial Regex TemplateRegex();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex LineBreakRegex();

    // "V. F. :" and "V.Q. :".
    [GeneratedRegex(@"\bV\. ?([A-Z])\.(?=\s*(?::|et\b))", RegexOptions.None, 1000)]
    private static partial Regex DottedVersionRegex();

    [GeneratedRegex(@"<[^<>\n]*>", RegexOptions.None, 1000)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"'{2,}|\{\{|\}\}", RegexOptions.None, 1000)]
    private static partial Regex QuotesOrBracesRegex();

    [GeneratedRegex(@"[^\S\n]+", RegexOptions.None, 1000)]
    private static partial Regex SpaceRegex();
}
