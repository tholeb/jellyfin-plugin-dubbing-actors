using Jellyfin.Plugin.DubbingActors.Voices;

namespace Jellyfin.Plugin.DubbingActors.Tests;

/// <summary>Credit lines copied from real French Wikipedia pages of voice actors.</summary>
public class FilmographyParserTests
{
    [Theory]
    [InlineData("Facing El Chapo", "* 2026 : ''{{Lien|trad=Facing El Chapo|fr=La Captura}}'' : Hector Rosales ({{Lien|trad=Noé Hernández (actor)|fr=Noé Hernández (acteur)|texte=Noé Hernández}})", "Hector Rosales", "Noé Hernández")]
    [InlineData("Facing El Chapo", "* [[2026 au cinéma|2026]] : ''{{Lien|trad=Facing El Chapo|fr=La Captura}}'' : [[Joaquín Guzmán|El Chapo]] ({{Lien|langue=es|Héctor Kotsifakis}})", "El Chapo", "Héctor Kotsifakis")]
    [InlineData("Dark Country", "* 2009 : ''{{Lien|Dark Country}}'' : Gina ([[Lauren German]])", "Gina", "Lauren German")]
    [InlineData("Zootopia+", "* 2022 : ''{{Lien|trad=Zootopia+|fr=Zootopie+}}'' : Bonnie <small>(mini-série)</small>", "Bonnie", null)]
    [InlineData("Our Son", "* [[Luke Evans]]<ref name=\"rsdoublage\"/> dans <small>(9 films)</small> :\n** ''{{Lien|trad=Our Son|fr=Notre fils}}'' (2023) : Nicky", "Nicky", "Luke Evans")]
    [InlineData("Catherine Called Birdy (film)", "* [[Andrew Scott (acteur)|Andrew Scott]] dans :\n** ''{{Lien|langue=en|trad=Catherine Called Birdy (film)|fr=Le Livre de Catherine}}'' (2022) : Sir Rollo", "Sir Rollo", "Andrew Scott")]
    public void ReadsTheCreditForTheFilm(string film, string lines, string character, string? original)
        => Assert.Equal([new Voice("Boris Rehlinger", character, original)], Parse(film, "== Doublage ==\n=== Cinéma ===\n" + lines));

    [Theory]
    [InlineData("* 2026 : ''{{Lien|trad=Facing El Chapo|fr=La Captura}}'' : ? (?)")] // The role is not known.
    [InlineData("* 2026 : ''{{Lien|trad=Facing El Chapo (book)|fr=La Captura}}'' : Hector (Someone)")] // Another work.
    [InlineData("* 2012 : ''{{Lien|langue=es|trad=Facing El Chapo|fr=La Captura}}'' : Hector (Someone)")] // Article in another Wikipedia.
    [InlineData("* 2026 : ''[[La Captura]]'' : Hector (Someone)")] // The French title alone can be any film.
    [InlineData("* 2026 : ''{{Lien|trad=Facing El Chapo|fr=La Captura}}''")]
    public void IgnoresLinesThatDoNotGiveARoleInTheFilm(string line)
        => Assert.Empty(Parse("Facing El Chapo", "== Doublage ==\n" + line));

    [Fact]
    public void IgnoresRolesPlayedOnScreen()
        => Assert.Empty(Parse("Dark Country", "== Doublage ==\n== Filmographie ==\n=== Cinéma ===\n* 2009 : ''{{Lien|Dark Country}}'' : Gina ([[Lauren German]])"));

    [Fact]
    public void ForgetsTheDubbedActorAfterTheirFilms()
        => Assert.Equal(
            [new Voice("Boris Rehlinger", "Bonnie", null)],
            Parse("Zootopia+", "== Doublage ==\n* [[Luke Evans]] dans :\n** ''[[Dracula Untold]]'' (2014) : Vlad\n* 2022 : ''{{Lien|trad=Zootopia+|fr=Zootopie+}}'' : Bonnie"));

    [Fact]
    public void LeavesTheDisambiguationOutOfTheVoiceActorsName()
        => Assert.Equal("Alain Dorval", FilmographyParser.Parse("Alain Dorval (acteur)", "== Doublage ==\n* 2009 : ''{{Lien|Dark Country}}'' : Gina ([[Lauren German]])", "Dark Country").Single().Actor);

    private static IEnumerable<Voice> Parse(string film, string wikitext) => FilmographyParser.Parse("Boris Rehlinger", wikitext, film);
}
