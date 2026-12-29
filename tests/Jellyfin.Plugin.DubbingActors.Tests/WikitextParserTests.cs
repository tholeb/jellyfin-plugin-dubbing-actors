using Jellyfin.Plugin.DubbingActors.Voices;

namespace Jellyfin.Plugin.DubbingActors.Tests;

public class WikitextParserTests
{
    // Lines copied from French Wikipedia articles.
    [Theory]
    [InlineData("* [[Keanu Reeves]] {{Doublage|VF=Jean-Pierre Michaël|VQ=}} : [[Neo (Matrix)|Neo]]", "Jean-Pierre Michaël", "Neo", "Keanu Reeves")]
    [InlineData("*[[Bill Paxton]] {{Doublage|VF= Bruno Choël|VF_lien=non|VQ=Benoit Éthier|VQ_lien=non}} : Brock Lovett, le coordinateur", "Bruno Choël", "Brock Lovett", "Bill Paxton")]
    [InlineData("*[[Gloria Stuart]] {{Doublage|VF=Lita Recio|VQ=[[Françoise Faucher]] (Cinéma) et [[Béatrice Picard]] (Vidéo)|VQ_lien=non}} : Rose Calvert", "Lita Recio", "Rose Calvert", "Gloria Stuart")]
    [InlineData("** {{lien|Michael Conner Humphreys}} {{Doublage|VF=Pascal Grull|VF_lien=non}} : Forrest enfant", "Pascal Grull", "Forrest enfant", "Michael Conner Humphreys")]
    [InlineData("* [[Joe Pantoliano]] {{Doublage|VF=Gilles Tamiz|VQ=}} : Cypher ou {{Mr.|Reagan}}", "Gilles Tamiz", "Cypher ou Mr. Reagan", "Joe Pantoliano")]
    [InlineData("* [[Elijah Wood]] <small>(VF : [[Alexandre Gillet]])</small> : [[Frodon Sacquet]]", "Alexandre Gillet", "Frodon Sacquet", "Elijah Wood")]
    [InlineData("* [[Mark Hamill]] <small>({{VF}} : [[Dominique Collignon-Maurin]]<ref group=Note>Note : ici</ref>)</small> : [[Luke Skywalker]]", "Dominique Collignon-Maurin", "Luke Skywalker", "Mark Hamill")]
    [InlineData("* [[Gemma Jones]] <small>(VF&nbsp;: [[Denise Metmer]] ; VQ : [[Élisabeth Chouvalidzé]])</small> : [[Personnel de Poudlard#Poppy|Madame Pomfresh]]", "Denise Metmer", "Madame Pomfresh", "Gemma Jones")]
    [InlineData("* [[Brad Pitt]] <small>(VF : [[Éric Herson-Macarel]] et VQ : [[Alain Zouvi]])</small> : Tyler Durden<ref group=\"N\">Classé.</ref>", "Éric Herson-Macarel", "Tyler Durden", "Brad Pitt")]
    [InlineData("* [[Marion Cotillard]] <small>(VF et VQ : elle-même)</small> : Mallorie « Mal » Cobb, l'ombre", "Marion Cotillard", "Mallorie « Mal » Cobb", "Marion Cotillard")]
    [InlineData("* [[Lupita Nyong'o]] {{Doublage|VF=elle-même}} : Maz", "Lupita Nyong'o", "Maz", "Lupita Nyong'o")]
    [InlineData("* [[Mark Hamill]] {{Doublage|VF=Luc Hamet}} : '''Luke'''<ref name=\"a\" />", "Luc Hamet", "Luke", "Mark Hamill")]
    [InlineData("* [[Ian Holm]] {{Doublage|VF=Marc Cassot}}", "Marc Cassot", "", "Ian Holm")]
    [InlineData("* {{lien|Paul Goddard (acteur)}} {{Doublage|VF=Jean-Pol Brissart}} : l'agent Brown", "Jean-Pol Brissart", "l'agent Brown", "Paul Goddard")]
    public void ReadsInlineCredit(string line, string actor, string character, string original)
    {
        Assert.Equal([new Voice(actor, character, original)], WikitextParser.Parse(line));
    }

    [Theory]
    [InlineData("{{Lien|fr=Bob Un|lang=en|trad=Bob One}}", "Bob Un")]
    [InlineData("{{Lien|lang=en|Bob Un}}", "Bob Un")]
    [InlineData("{{langue|en|Bob Un}}", "Bob Un")]
    [InlineData("{{nobr|Bob Un}}", "Bob Un")]
    [InlineData("{{M.|Un}}", "M. Un")]
    [InlineData("{{Mme|Un}}", "Mme Un")]
    [InlineData("{{Mlle|Un}}", "Mlle Un")]
    [InlineData("{{Dr|Un}}", "Dr Un")]
    [InlineData("{{Dre|Un}}", "Dre Un")]
    [InlineData("{{Pr|Un}}", "Pr Un")]
    [InlineData("{{Dr}} Un", "Dr Un")]
    [InlineData("Bob Un {{unknown|text}}", "Bob Un")]
    [InlineData("{{langue|}}{{nobr|}}{{lien|}}Bob Un", "Bob Un")]
    public void ReadsCharacterWrittenWithATemplate(string character, string expected)
    {
        var voice = Assert.Single(WikitextParser.Parse($"* [[X]] {{{{Doublage|VF=Luc Hamet}}}} : {character}"));

        Assert.Equal(expected, voice.Character);
    }

    [Theory]
    [InlineData("* [[Someone]] {{Doublage|VF=|VQ=Luc Durand}} : Bob")]
    [InlineData("* [[Someone]] {{Doublage|VQ=Luc Durand}} : Bob")]
    [InlineData("* [[Someone]] <small>(VQ : Luc Durand)</small> : Bob")]
    [InlineData("* [[Someone]] {{Doublage|VF=non doublé}} : Bob")]
    [InlineData("* [[Someone]] {{Doublage|VF=?}} : Bob")]
    [InlineData("* [[Stephen Root]] : Bubbles (VF / VQ : Bubulles)")]
    [InlineData("* [[Stephen Root]] : Bubbles (VF : Bubulles)")]
    [InlineData("* [[Someone]] : Bob")]
    [InlineData("Un paragraphe (VF : Luc Durand) : Bob")]
    [InlineData("<!-- * [[Someone]] {{Doublage|VF=Luc Hamet}} : Bob -->")]
    [InlineData("")]
    public void IgnoresLineWithoutFrenchVoice(string line)
    {
        Assert.Empty(WikitextParser.Parse(line));
    }

    [Theory]
    [InlineData("* [[X]] {{Doublage|VF=Gauthier Battoue (dialogues) ; Robin Morgenthaler (chants)}} : Bob", "Gauthier Battoue", "Robin Morgenthaler")]
    [InlineData("* [[X]] {{Doublage|VF=Anne Un et Paul Deux}} : Bob", "Anne Un", "Paul Deux")]
    [InlineData("* [[X]] <small>(VF : Anne Un / Paul Deux)</small> : Bob", "Anne Un", "Paul Deux")]
    [InlineData("* [[X]] <small>(VF : Anne Un puis Paul Deux ; VQ : Luc Trois)</small> : Bob", "Anne Un", "Paul Deux")]
    public void SplitsVoicesSharingACharacter(string line, string first, string second)
    {
        Assert.Equal([new Voice(first, "Bob", "X"), new Voice(second, "Bob", "X")], WikitextParser.Parse(line));
    }

    [Fact]
    public void ReadsVoicesSection()
    {
        const string Article = """
            == Distribution ==
            === Voix originales ===
            * [[Tom Hanks]] : Woody
            === Voix françaises ===
            {{colonnes|nombre=2|taille=20|
            * [[Jean-Philippe Puymartin]] : Woody
            * [[Jacques Ferrière]] : [[M. Patate (jouet)|{{M.|Patate}}]]
            * [[Pascal Casanova]] <small>(dialogues)</small>, [[Daniel Beretta]] <small>(chant)</small> : le troll
            * [[Coralie Thuilier]] : Anna à {{nombre|5|ans}}
            * voix additionnelles :
            }}
            : {{Source RS Doublage}}
            ==== Second doublage ====
            * [[Luc Hamet]] : Woody
            === Voix québécoises ===
            * [[Alain Zouvi]] : Woody
            """;

        Assert.Equal(
            [
                new Voice("Jean-Philippe Puymartin", "Woody", null),
                new Voice("Jacques Ferrière", "M. Patate", null),
                new Voice("Pascal Casanova", "le troll", null),
                new Voice("Daniel Beretta", "le troll", null),
                new Voice("Coralie Thuilier", "Anna à 5 ans", null),
                new Voice("Luc Hamet", "Woody", null)
            ],
            WikitextParser.Parse(Article));
    }

    [Fact]
    public void IgnoresCrewListedInVoicesSection()
    {
        const string Article = """
            == Voix françaises ==
            * Studio de doublage : Dubbing Brothers
            * Direction artistique : Luc Hamet
            * Adaptation : Anne Un
            *; Version française :
            * Rex Harrison : Rex
            """;

        Assert.Equal([new Voice("Rex Harrison", "Rex", null)], WikitextParser.Parse(Article));
    }

    [Fact]
    public void ListsARepeatedCreditOnce()
    {
        const string Line = "* [[X]] {{Doublage|VF=Luc Hamet}} : Bob\n";

        Assert.Single(WikitextParser.Parse(Line + Line));
    }
}
