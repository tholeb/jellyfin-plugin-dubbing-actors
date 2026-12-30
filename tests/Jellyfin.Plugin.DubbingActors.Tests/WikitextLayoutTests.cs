using Jellyfin.Plugin.DubbingActors.Voices;

namespace Jellyfin.Plugin.DubbingActors.Tests;

/// <summary>Layouts copied from French Wikipedia articles, shortened.</summary>
public class WikitextLayoutTests
{
    [Theory]
    [InlineData("* [[Amy Ryan]] <small>(V.F. : Anne Dolan et V.Q. : [[Mélanie Laberge]])</small> : Lawrie Dayne", "Anne Dolan", "Lawrie Dayne", "Amy Ryan")]
    [InlineData("* [[Nicoye Banks]] <small>(V.F. : Frantz Confiac ; V.Q.: [[François Godin]])</small> : Perry", "Frantz Confiac", "Perry", "Nicoye Banks")]
    [InlineData("* [[Lupita Nyong'o]] <small>(V. F. : Agnès Cirasse, V. Q. : Valérie Cantin)</small> : Gwen Lloyd", "Agnès Cirasse", "Gwen Lloyd", "Lupita Nyong'o")]
    [InlineData("* [[Aoi Yūki]]<ref name=\"VoixVO\"/> <small>(VA : {{Lien|Emi Lo}}<ref name=\"VoixVA\"/>; VF : [[Dorothée Pousséo]]</small><ref name=\"ANN-CAST\"/>) : Lucy ", "Dorothée Pousséo", "Lucy", "Aoi Yūki")]
    [InlineData("* {{lien|Tomoyo Kurosawa}} <small>(VA : [[Alex Cazares]]; VF : [[Lila Lacombe]]</small>) : {{Lien|trad=Rebecca (Cyberpunk: Edgerunners)|texte=Rebecca}}", "Lila Lacombe", "Rebecca", "Tomoyo Kurosawa")]
    [InlineData("* [[X]] (VF : Luc Hamet ; VA : Bob Un) : Bob", "Luc Hamet", "Bob", "X")]
    [InlineData("* [[X]]<br />(VQ : Bob Un et VF : Luc Hamet) : Bob", "Luc Hamet", "Bob", "X")]
    public void ReadsInlineCredit(string line, string actor, string character, string original)
    {
        Assert.Equal([new Voice(actor, character, original)], WikitextParser.Parse(line));
    }

    [Theory]
    [InlineData("* [[Michael O'Neill]] <small>(V.Q. : [[Pierre Chagnon]])</small> : le colonel Bethel")]
    [InlineData(";{{japonais|Toshiki Miyamizu|宮水 俊樹}}\n:{{doublage japonais|Masaki Terasoma}}")]
    [InlineData(";Taki\n:{{doublage japonais||}}")]
    [InlineData(":{{doublage japonais|[[Ryūnosuke Kamiki]]|Yoann Borg}}")]
    [InlineData(";Taki\n== Autre ==\n:{{doublage japonais|[[Ryūnosuke Kamiki]]|Yoann Borg}}")]
    [InlineData("== Voix françaises ==\n* Voix additionnelles : Bob\n* Saison 1 : Bob")]
    public void IgnoresLineWithoutFrenchVoice(string line)
    {
        Assert.Empty(WikitextParser.Parse(line));
    }

    [Fact]
    public void ReadsCreditUnderACharacterName()
    {
        const string Article = """
            == Personnages ==
            ;{{japonais|Taki Tachibana|立花 瀧|Tachibana Taki}}
            :{{doublage japonais|[[Ryūnosuke Kamiki]]<ref name=":0">{{Lien web |titre=Personnages}}.</ref>|Yoann Borg}}
            :Un lycéen vivant à Tokyo.
            """;

        Assert.Equal([new Voice("Yoann Borg", "Taki Tachibana", "Ryūnosuke Kamiki")], WikitextParser.Parse(Article));
    }

    [Fact]
    public void ReadsFrenchVersionListedUnderTheCast()
    {
        const string Article = """
            == Distribution ==
            === Version originale ===
            * [[Trey Parker]] : [[Stan Marsh]]
            === Version française ===
            Les comédiens sont :
            * [[Thierry Wermuth]] : [[Stan Marsh]], Randy Marsh
            === Version québécoise ===
            * [[Xavier Dolan]] : [[Stan Marsh]]
            === Deuxième doublage français ===
            * [[William Coryn]] : [[Kyle Broflovski]]
            == Sorties vidéo ==
            === Version française ===
            * Coffret Un : les épisodes
            """;

        Assert.Equal(
            [new Voice("Thierry Wermuth", "Stan Marsh", null), new Voice("William Coryn", "Kyle Broflovski", null)],
            WikitextParser.Parse(Article));
    }

    [Fact]
    public void ReadsTable()
    {
        const string Article = """
            {|class="wikitable"
            !Personnages
            !Voix françaises<ref>{{lien web |titre=Sonic X}}.</ref>{{,}}<ref name="a" />
            !Voix japonaises<ref name="a" />
            |-
            |[[Sonic]]
            |[[Alexandre Gillet]]
            |[[Jun'ichi Kanemaru|Junichi Kanemaru]]
            |-
            |Chris
            |rowspan="2"|[[Hervé Grull]]
            |[[Sanae Kobayashi]]
            |-
            |Chris <small>(18 ans)</small>
            |[[Masakazu Morita]]
            |-
            |-
            |Nelson <small>(père de Chris)</small>
            |[[Antoine Nouel]] <small>(Marc Bretonnière dans l’épisode 6)</small><br />Paul Deux

            Anne Trois
            |[[Ken Yamaguchi]]
            |-
            |Muet
            |
            |Bob Un
            |}
            * Marie Quatre : Rouge
            """;

        Assert.Equal(
            [
                new Voice("Alexandre Gillet", "Sonic", "Junichi Kanemaru"),
                new Voice("Hervé Grull", "Chris", "Sanae Kobayashi"),
                new Voice("Hervé Grull", "Chris", "Masakazu Morita"),
                new Voice("Antoine Nouel", "Nelson", "Ken Yamaguchi"),
                new Voice("Paul Deux", "Nelson", "Ken Yamaguchi"),
                new Voice("Anne Trois", "Nelson", "Ken Yamaguchi")
            ],
            WikitextParser.Parse(Article));
    }

    [Fact]
    public void ReadsTableWithMergedColumns()
    {
        const string Article = """
            {| class="wikitable" style="text-align:center;"
             ! scope=col colspan="2" | Personnages
             ! scope="col" | Voix japonaises
             ! scope="col" | Voix françaises
             |-
             ! rowspan="2" | Nana Osaki
             ! voix
             | [[Romi Paku]]
             | Claudine Grémy
             |-
             ! chant

            | colspan="2" | [[Anna Tsuchiya]]
             |-
             ! colspan="2" | Ren
             | [[Hidenobu Kiuchi]]
             | Renaud Heine
             |-
            |}
            """;

        Assert.Equal(
            [new Voice("Claudine Grémy", "Nana Osaki", "Romi Paku"), new Voice("Renaud Heine", "Ren", "Hidenobu Kiuchi")],
            WikitextParser.Parse(Article));
    }

    [Fact]
    public void ReadsEveryFrenchDubOfATableWithATwoLineHeader()
    {
        const string Article = """
            {| class="wikitable"
            |-
            ! scope="col" rowspan="2" | Personnage !! scope="col" | Voix japonaises
            ! colspan="2" |Voix françaises{{,}}
            |-
            ! scope="col" | [[Toei Animation]] !! De AB Productions<br /><small>(2004)</small>
            !De Tōei Animation
            |-
            ! scope="row" | [[Monkey D. Luffy]]
            | [[Mayumi Tanaka]]
            | Vincent Barazzoni
            | Stéphane Excoffier
            |}
            """;

        Assert.Equal(
            [new Voice("Vincent Barazzoni", "Monkey D. Luffy", "Mayumi Tanaka"), new Voice("Stéphane Excoffier", "Monkey D. Luffy", "Mayumi Tanaka")],
            WikitextParser.Parse(Article));
    }

    [Theory]
    [InlineData("! Personnages !! ''Voix japonaises'' !! ''Voix françaises''\n|-----align=\"center\"\n! Senna\n| [[Chiwa Saito]]\n| Pascale Chemin")]
    [InlineData("|+\n!Personnages\n!{{drapeau|Japon}} Voix japonaises\n!{{drapeau|France}} Voix françaises\n|-\n|{{japonais|'''Senna'''|茜雫|Senna}}\n|{{Lien|langue=ja|trad=斎藤|fr=Chiwa Saito}}\n|Pascale Chemin")]
    [InlineData("! Rôle !! Voix anglaises !! VO !! {{VF}} !! VFQ\n|-\n| Senna || Bob Un || Chiwa Saito || Pascale Chemin || Luc Trois")]
    [InlineData("! Acteur !! Personnage !! Doublage en français\n|-\n| [[Chiwa Saito]]||Senna||Pascale Chemin <small>(saisons 1 à 8)</small>")]
    [InlineData("! style=\"width: 13%;\" |\n! Voix originale\n! Voix française\n! Voix québécoise\n|-\n! colspan=\"4\" | Famille\n|-\n!Senna\n|Chiwa Saito\n|Pascale Chemin\n|Luc Trois")]
    [InlineData("!Personnages\n!{{drapeau|Japon}} Japonais\n!{{drapeau|France}} Francais\n|-\n|Senna\n|Chiwa Saito (1999)\n[[Megumi Han]] (2011)\n|Pascale Chemin")]
    public void ReadsTableLayout(string rows)
    {
        Assert.Equal([new Voice("Pascale Chemin", "Senna", "Chiwa Saito")], WikitextParser.Parse($"{{| class=\"wikitable\"\n{rows}\n|}}"));
    }

    [Theory]
    [InlineData("! Personnages !! Voix québécoises\n|-\n| Bob || Luc Trois")]
    [InlineData("! Titre original !! Version française\n|-\n| Pilot || Le Début")]
    [InlineData("! Personnages !! Voix françaises\n|-\n| Bob || Non doublé\n|-\n| Luc\n|-\n| colspan=\"2\" | Personnages secondaires")]
    [InlineData("")]
    public void IgnoresTableWithoutFrenchVoice(string rows)
    {
        Assert.Empty(WikitextParser.Parse($"{{|\n{rows}\n|}}"));
    }

    [Fact]
    public void ReadsTableWithoutOriginalVoices()
    {
        Assert.Equal([new Voice("Luc Hamet", "Bob", null)], WikitextParser.Parse("{|\n! Personnages !! Voix françaises\n|-\n| Bob || Luc Hamet\n|}"));
    }

    [Fact]
    public void ReadsListsLaidOutInATable()
    {
        Assert.Equal([new Voice("Luc Hamet", "Bob", "X")], WikitextParser.Parse("{|\n| valign=\"top\" |\n* [[X]] {{Doublage|VF=Luc Hamet}} : Bob\n|}"));
    }

    [Fact]
    public void SurvivesAbsurdSpans()
    {
        Assert.Equal(
            [new Voice("Luc Hamet", "Bob", null)],
            WikitextParser.Parse("{|\n! Personnages !! Voix françaises !! colspan=\"999999999\" | Notes\n|-\n| rowspan=\"99999999999999\" | Bob || Luc Hamet\n|}"));
    }
}
