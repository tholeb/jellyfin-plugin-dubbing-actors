using Jellyfin.Data.Enums;
using Jellyfin.Plugin.DubbingActors.Voices;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.DubbingActors.Tests;

public class VoiceCreditsTests
{
    private static readonly PersonInfo _keanu = Person("Keanu Reeves", "Neo", PersonKind.Actor);
    private static readonly PersonInfo _guest = Person("Some Guest", "Themself (voice)", PersonKind.GuestStar);
    private static readonly Voice _neo = new("Jean-Pierre Michaël", "Neo", "Keanu Reeves");
    private static readonly Voice _woody = new("Jean-Philippe Puymartin", "Woody", null);

    [Fact]
    public void AddsVoicesAfterExistingPeople()
    {
        var people = VoiceCredits.Merge([_keanu, _guest], [_neo, _woody]);

        Assert.Equal(
            [
                ("Keanu Reeves", "Neo", PersonKind.Actor),
                ("Some Guest", "Themself (voice)", PersonKind.GuestStar),
                ("Jean-Pierre Michaël", "Neo (voix de Keanu Reeves)", PersonKind.GuestStar),
                ("Jean-Philippe Puymartin", "Woody (voix française)", PersonKind.GuestStar)
            ],
            people.Select(Describe));
    }

    [Fact]
    public void OmitsUnknownCharacter()
    {
        var person = Assert.Single(VoiceCredits.Merge([], [_neo with { Character = string.Empty }]));

        Assert.Equal("(voix de Keanu Reeves)", person.Role);
    }

    [Theory]
    [InlineData("Aaron Paul", "Bob (voix d'Aaron Paul)")]
    [InlineData("Élodie Yung", "Bob (voix d'Élodie Yung)")]
    [InlineData("Hugo Weaving", "Bob (voix de Hugo Weaving)")]
    public void ElidesBeforeAVowel(string original, string role)
    {
        var people = VoiceCredits.Merge([], [new Voice("X", "Bob", original)]);

        Assert.Equal(role, Assert.Single(people).Role);
        Assert.Empty(VoiceCredits.Merge(people, []));
    }

    [Fact]
    public void MergingTwiceChangesNothing()
    {
        var once = VoiceCredits.Merge([_keanu], [_neo, _woody]);

        Assert.Equal(once.Select(Describe), VoiceCredits.Merge(once, [_neo, _woody]).Select(Describe));
    }

    [Fact]
    public void OrdersVoicesLikeTheActors()
    {
        var people = VoiceCredits.Merge(
            [
                Person("Director", string.Empty, PersonKind.Director),
                Person("Zoë Bell", "Trinity", PersonKind.Actor),
                Person("Keanu Reeves", "Neo", PersonKind.Actor)
            ],
            [Dubs("Third", "Unknown"), _neo, Dubs("First", "zoe bell"), Dubs("Fourth", "Nobody")]);

        Assert.Equal(["First", "Jean-Pierre Michaël", "Third", "Fourth"], people.Skip(3).Select(person => person.Name));
    }

    [Fact]
    public void OrdersByTheOrderJellyfinShows()
    {
        var second = new PersonInfo { Name = "B", Type = PersonKind.Actor, SortOrder = 2 };
        var first = new PersonInfo { Name = "A", Type = PersonKind.Actor, SortOrder = 1 };
        var guest = Person("C", string.Empty, PersonKind.GuestStar);
        var last = Person("D", string.Empty, PersonKind.Actor);

        var people = VoiceCredits.Merge([guest, second, last, first], [Dubs("4", "C"), Dubs("3", "D"), Dubs("2", "B"), Dubs("1", "A")]);

        Assert.Equal(["1", "2", "3", "4"], people.Skip(4).Select(person => person.Name));
    }

    [Theory]
    [InlineData("Shérif Woody (voix)")]
    [InlineData("WOODY")]
    [InlineData("Buzz / Woody")]
    public void OrdersAnimationByCharacter(string role)
    {
        var people = VoiceCredits.Merge(
            [Person("Tom Hanks", role, PersonKind.Actor), Person("X", "Rex (voice)", PersonKind.Actor), Person("Y", string.Empty, PersonKind.Actor)],
            [new Voice("Other", "Bo", null), new Voice("Rex voice", "Rex le dinosaure", null), new Voice("No character", string.Empty, null), _woody]);

        Assert.Equal(["Other", "Jean-Philippe Puymartin", "Rex voice", "No character"], people.Skip(3).Select(person => person.Name));
    }

    [Fact]
    public void KeepsAnimationWithOtherCharacterNamesInArticleOrder()
    {
        // TMDb in English, Wikipedia in French.
        var people = VoiceCredits.Merge(
            [
                Person("Tom Hanks", "Woody (voice)", PersonKind.Actor),
                Person("Tim Allen", "Buzz Lightyear (voice)", PersonKind.Actor),
                Person("Don Rickles", "Mr. Potato Head (voice)", PersonKind.Actor),
                Person("Wallace Shawn", "Rex (voice)", PersonKind.Actor)
            ],
            [_woody, new Voice("Buzz", "Buzz l'Éclair", null), new Voice("Patate", "M. Patate", null), new Voice("Rex", "Rex", null)]);

        Assert.Equal(["Jean-Philippe Puymartin", "Buzz", "Patate", "Rex"], people.Skip(4).Select(person => person.Name));
    }

    [Fact]
    public void ReordersVoicesStoredInAnotherOrder()
    {
        var trinity = Person("Carrie-Anne Moss", "Trinity", PersonKind.Actor);
        var voice = Dubs("Danièle Douet", "Carrie-Anne Moss");
        var stored = VoiceCredits.Merge([trinity, _keanu], [voice, _neo]);

        var people = VoiceCredits.Merge([_keanu, trinity, .. stored.Skip(2)], [voice, _neo]);

        Assert.Equal(["Jean-Pierre Michaël", "Danièle Douet"], people.Skip(2).Select(person => person.Name));
    }

    [Fact]
    public void RemovesOnlyItsOwnCreditsWhenThereAreNoVoices()
    {
        var actorWithSameSuffix = Person("Tom Hanks", "Woody (voix française)", PersonKind.Actor);
        var withVoices = VoiceCredits.Merge([_keanu, _guest, actorWithSameSuffix], [_neo, _woody]);

        Assert.Equal([_keanu, _guest, actorWithSameSuffix], VoiceCredits.Merge(withVoices, []));
    }

    [Fact]
    public void KeepsGuestWithoutRole()
    {
        var guest = new PersonInfo { Name = "Some Guest", Type = PersonKind.GuestStar };

        Assert.Equal([guest], VoiceCredits.Merge([guest], []));
    }

    [Theory]
    [InlineData("en", "fre", true)]
    [InlineData("en", "fra", true)]
    [InlineData("en", "FR", true)]
    [InlineData("en", "fr-FR", true)]
    [InlineData(null, "fra", true)]
    [InlineData("", "fra", true)]
    [InlineData("fr", "fre", false)]
    [InlineData("en", "eng", false)]
    [InlineData("en", "fry", false)]
    [InlineData("en", null, false)]
    public void IsDubbedOnlyWithForeignOriginalAndFrenchAudio(string? original, string? audio, bool expected)
    {
        Assert.Equal(expected, DubbingRule.IsDubbed(original, ["jpn", audio]));
    }

    private static Voice Dubs(string actor, string original) => new(actor, "Someone", original);

    private static PersonInfo Person(string name, string role, PersonKind type) => new() { Name = name, Role = role, Type = type };

    private static (string Name, string Role, PersonKind Type) Describe(PersonInfo person) => (person.Name, person.Role, person.Type);
}
