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
}
