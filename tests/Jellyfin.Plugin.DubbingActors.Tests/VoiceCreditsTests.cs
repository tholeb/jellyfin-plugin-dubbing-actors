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

    private static PersonInfo Person(string name, string role, PersonKind type) => new() { Name = name, Role = role, Type = type };

    private static (string Name, string Role, PersonKind Type) Describe(PersonInfo person) => (person.Name, person.Role, person.Type);
}
