using Toolbox.Importers;
using Toolbox.Settings;
using Xunit;

namespace Tests.Processors;

public class PoemContentProcessorTest(BasicFixture fixture) : IClassFixture<BasicFixture>
{
    [Theory]
    [Trait("UnitTest", "ContentImport")]
    [InlineData("16_seizieme_saison/oiseaux_de_juillet.md", 3, 4)]
    [InlineData("16_seizieme_saison/sur_les_toits_la_pluie.md", 1, 18)]
    public void ShouldImportParagraphs(string poemContentPath, int paragraphs, int verses)
    {
        var poemContentFilePath = Path.Combine(Directory.GetCurrentDirectory(),
            fixture.Configuration[Constants.CONTENT_ROOT_DIR]!, poemContentPath);
        var poemContentImporter = new PoemImporter(fixture.Configuration);
        var poem = poemContentImporter.Import(poemContentFilePath);
        Assert.Equal(paragraphs, poem.Paragraphs.Count);
        poem.Paragraphs.ForEach(p => Assert.Equal(verses, p.Verses.Count));
        poemContentImporter.VerifyAnomaliesAfterImport();
    }

    [Fact]
    [Trait("UnitTest", "ContentImport")]
    public void ShouldImportVersesEndingWithTwoSpaces()
    {
        var path = Path.Combine(Directory.GetCurrentDirectory(), fixture.Configuration[Constants.CONTENT_ROOT_DIR]!,
            "1_premiere_saison/amitie_d_enfance.md");
        var poem = new PoemImporter(fixture.Configuration).Import(path);

        Assert.Equal(3, poem.Paragraphs.Count);
        Assert.All(poem.Paragraphs, paragraph => Assert.Equal(4, paragraph.Verses.Count));
        Assert.Equal("Que n'es-tu là, ma belle amie", poem.Paragraphs[0].Verses[0]);
    }

    [Fact]
    [Trait("UnitTest", "ContentImport")]
    public void ShouldImportFiguresAndKeepAllVerses()
    {
        var poemContentFilePath = Path.Combine(Directory.GetCurrentDirectory(),
            fixture.Configuration[Constants.CONTENT_ROOT_DIR]!, "35_trente_cinquieme_saison/traversee_de_paris.md");
        var poem = new PoemImporter(fixture.Configuration).Import(poemContentFilePath);

        Assert.Equal(2, poem.Figures.Count);
        Assert.Equal("/images/traversee_de_paris_35_0.jpg", poem.Figures[0].FilePath);
        Assert.Equal("Paris, 2004", poem.Figures[0].Title);
        Assert.StartsWith("Vue vers le nord depuis la place d'Italie, le 14 mars. Au centre gauche, l'immense Panthéon.", poem.Figures[0].Caption);
        Assert.Equal("/images/traversee_de_paris_35_1.jpg", poem.Figures[1].FilePath);
        Assert.Equal("Paris, 2004", poem.Figures[1].Title);
        Assert.StartsWith("Vue vers l'est depuis la place d'Italie, le 14 mars. Une vue à couper le souffle", poem.Figures[1].Caption);
        Assert.Equal(20, poem.Paragraphs.Sum(paragraph => paragraph.Verses.Count));
    }

    [Fact]
    [Trait("UnitTest", "ContentImport")]
    public void ShouldLeaveFiguresEmptyWhenThereAreNoFigureShortcodes()
    {
        var poemContentFilePath = Path.Combine(Directory.GetCurrentDirectory(),
            fixture.Configuration[Constants.CONTENT_ROOT_DIR]!, "16_seizieme_saison/oiseaux_de_juillet.md");
        var poem = new PoemImporter(fixture.Configuration).Import(poemContentFilePath);

        Assert.Empty(poem.Figures);
    }

    [Theory]
    [Trait("UnitTest", "ContentImport")]
    [InlineData("13_treizieme_saison/a_toi_la_gloire.md", "L'île de la Cité et l'île Saint-Louis 😊")]
    [InlineData("15_quinzieme_saison/au_parc.md", "La tour Rubis, de laquelle a été prise cette vue du parc de Choisy.")]
    [InlineData("28_vingt_huitieme_saison/equinoxes.md", "Clin d'oeil au titre de la [trentième](../30_trentieme_saison/) Saison.")]
    public void ShouldImportFootNotesAfterContentBlocks(string poemContentPath, string expectedFootNote)
    {
        var poemContentFilePath = Path.Combine(Directory.GetCurrentDirectory(),
            fixture.Configuration[Constants.CONTENT_ROOT_DIR]!, poemContentPath);
        var poem = new PoemImporter(fixture.Configuration).Import(poemContentFilePath);

        Assert.Equal([expectedFootNote], poem.FootNotes);
        Assert.NotEmpty(poem.Paragraphs);
    }

    [Fact]
    [Trait("UnitTest", "ContentImport")]
    public void ShouldImportMultipleFootNotes()
    {
        var poemContentFilePath = Path.Combine(Directory.GetCurrentDirectory(),
            fixture.Configuration[Constants.CONTENT_ROOT_DIR]!, "30_trentieme_saison/fripouille.md");
        var poem = new PoemImporter(fixture.Configuration).Import(poemContentFilePath);

        Assert.Equal(
        [
            "Il s'appelait Grisouille mais ne voulait plus retourner chez ses anciens humains, quelques maisons plus loin.",
            "Gourmand, choyé dans tout le voisinage, un grand gabarit et presque 7kg."
        ], poem.FootNotes);
        Assert.Equal(2, poem.FootNotes.Count);
        Assert.NotEmpty(poem.Paragraphs);
    }
}
