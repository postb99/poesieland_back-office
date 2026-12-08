using Microsoft.Extensions.Configuration;
using Toolbox.Consistency;
using Toolbox.Domain;
using Toolbox.Settings;
using Xunit;

namespace Tests.Domain;

public class PoemTest : IClassFixture<BasicFixture>
{
    readonly MetricSettings _metricSettings = new();

    public PoemTest(BasicFixture fixture)
    {
        fixture.Configuration.GetSection(Constants.METRIC_SETTINGS).Bind(_metricSettings);
    }

    [Fact]
    [Trait("UnitTest", "Computation")]
    public void ShouldHaveIntegerDetailedVerseLength()
    {
        var poem = new Poem
        {
            VerseLength = "8"
        };

        Assert.Equal("8", poem.DetailedMetric);
    }

    [Theory]
    [Trait("UnitTest", "Computation")]
    [InlineData("Métrique variable : 6, 3")]
    [InlineData("Métrique variable : 6, 3.")]
    [InlineData("Métrique variable : 6, 3. Autre info.")]
    public void ShouldHaveMultipleIntegersDetailedVerseLength(string info)
    {
        var poem = new Poem
        {
            VerseLength = "-1",
            Info = info
        };

        Assert.Equal("6, 3", poem.DetailedMetric);
    }

    [Theory]
    [Trait("UnitTest", "Computation")]
    [InlineData("6, 3", 6, true)]
    [InlineData("6, 3", 3, true)]
    [InlineData("6", 6, true)]
    [InlineData("Poème en prose", 6, false)]
    public void ShouldHaveMetric(string verseLength, int metric, bool expected)
    {
        var poem = new Poem
        {
            VerseLength = verseLength
        };

        Assert.Equal(expected, poem.HasMetric(metric));
    }

    [Fact]
    [Trait("UnitTest", "Computation")]
    public void ShouldThrowNullInfo()
    {
        var poem = new Poem
        {
            VerseLength = "-1",
            Info = null
        };

        var func = () => poem.DetailedMetric;
        Assert.Throws<MetadataConsistencyException>(func);
    }

    [Fact]
    [Trait("UnitTest", "Computation")]
    public void ShouldThrowInfoWithoutVariableMetric()
    {
        var poem = new Poem
        {
            VerseLength = "-1",
            Info = "Some info"
        };

        var func = () => poem.DetailedMetric;
        Assert.Throws<MetadataConsistencyException>(func);
    }

    [Fact]
    [Trait("UnitTest", "ContentGeneration")]
    public void ShouldGenerateExpectedExtraAndMetricTags()
    {
        var poem = new Poem
        {
            Id = "poem_25",
            TextDate = "01.01.2025",
            Acrostiche = "Something",
            ExtraTags = ["wonderful"],
            VerseLength = "12"
        };
        Assert.Contains("tags = [\"wonderful\", \"2025\", \"acrostiche\", \"alexandrin\"]", poem.FileContent(-1, _metricSettings));
    }

    [Fact]
    [Trait("UnitTest", "ContentGeneration")]
    public void ShouldGenerateExpectedMultipleMetricTags()
    {
        var poem = new Poem
        {
            Id = "poem_25",
            TextDate = "01.01.2025",
            VerseLength = "6, 3"
        };
        Assert.Contains("tags = [\"2025\", \"métrique variable\", \"hexasyllabe\", \"trisyllabe\"]", poem.FileContent(-1, _metricSettings));
    }

    [Fact]
    [Trait("UnitTest", "ContentGeneration")]
    public void ShouldGenerateExpectedLocations()
    {
        var poem = new Poem
        {
            Id = "poem_25",
            TextDate = "01.01.2025",
            VerseLength = "8",
            Locations = ["Ici", "Là", "ailleurs"]
        };
        Assert.Contains("locations = [\"Ici\", \"Là\", \"ailleurs\"]", poem.FileContent(-1, _metricSettings));
    }

    [Fact]
    [Trait("UnitTest", "ContentGeneration")]
    public void ShouldGenerateExpectedSymbolicDays()
    {
        var poem = new Poem
        {
            Id = "poem_25",
            TextDate = "01.01.2025",
            VerseLength = "8",
            SymbolicDays = ["1er janvier : Jour de l'an", "6 janvier : Épiphanie"]
        };
        Assert.Contains("symbolicDays = [\"1er janvier : Jour de l'an\", \"6 janvier : Épiphanie\"]", poem.FileContent(-1, _metricSettings));
    }

    [Fact]
    [Trait("UnitTest", "ContentGeneration")]
    public void ShouldGenerateMarkdownFromFiguresAndParagraphs()
    {
        var poem = new Poem
        {
            Id = "poem_25",
            Title = "Traversée",
            TextDate = "01.01.2025",
            VerseLength = "12",
            Paragraphs = [new Paragraph { Verses = ["Premier vers", "Dernier vers"] }],
            Figures =
            [
                new Figure
                {
                    FilePath = "/images/poem_25_0.jpg",
                    Title = "Vue de Paris",
                    Caption = "Depuis la place d'Italie"
                }
            ]
        };

        var content = poem.FileContent(-1, _metricSettings);

        Assert.Contains("categories = []", content);
        Assert.Contains("Premier vers" + Environment.NewLine + Environment.NewLine + "Dernier vers" + Environment.NewLine, content);
        Assert.Contains("{{< figure src=\"/images/poem_25_0.jpg\" title=\"Vue de Paris\" caption=\"Depuis la place d'Italie\" >}}", content);
    }

    [Fact]
    [Trait("UnitTest", "ContentGeneration")]
    public void ShouldGenerateFootNotesAfterParagraphsAndBeforeFiguresAndNotices()
    {
        var poem = new Poem
        {
            Id = "poem_25",
            Title = "Poème",
            TextDate = "01.01.2025",
            VerseLength = "12",
            Acrostiche = "ABC",
            Paragraphs = [new Paragraph { Verses = ["Dernier vers"] }],
            FootNotes = ["Première note.", "Deuxième note."],
            Figures = [new Figure { FilePath = "/image.jpg", Title = "Image" }]
        };

        var content = poem.FileContent(-1, _metricSettings);

        var lastVerseIndex = content.IndexOf("Dernier vers", StringComparison.Ordinal);
        var firstFootNoteIndex = content.IndexOf("[^1]: Première note.", StringComparison.Ordinal);
        var secondFootNoteIndex = content.IndexOf("[^2]: Deuxième note.", StringComparison.Ordinal);
        var calloutIndex = content.IndexOf("{{% callout", StringComparison.Ordinal);
        var figureIndex = content.IndexOf("{{< figure", StringComparison.Ordinal);

        Assert.True(lastVerseIndex < firstFootNoteIndex);
        Assert.True(firstFootNoteIndex < secondFootNoteIndex);
        Assert.True(secondFootNoteIndex < figureIndex);
        Assert.True(figureIndex < calloutIndex);
    }
}
