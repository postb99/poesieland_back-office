using Microsoft.Extensions.Configuration;
using Tests.Customizations;
using Toolbox.Domain;
using Toolbox.Generators;
using Toolbox.Settings;
using Xunit;

namespace Tests.Generators;

public sealed class ContentFileGeneratorTest : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "content-generator-test-" + Guid.NewGuid().ToString("N"));
    private readonly IConfiguration _configuration;

    public ContentFileGeneratorTest()
    {
        Directory.CreateDirectory(_directory);
        _configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [Constants.CONTENT_ROOT_DIR] = Path.Combine(_directory, "seasons"),
            [Constants.CHART_DATA_FILES_ROOT_DIR] = Path.Combine(_directory, "charts")
        }).Build();
    }

    [Theory]
    [Trait("UnitTest", "ContentGeneration")]
    [AutoDomainData]
    public void ShouldGenerateSeasonIndexFile(Root data)
    {
        var path = new ContentFileGenerator(_configuration).GenerateSeasonIndexFile(data, data.Seasons.First().Id);
        Assert.True(File.Exists(path));
    }

    [Theory]
    [Trait("UnitTest", "ContentGeneration")]
    [AutoDomainData]
    public void ShouldGeneratePoemIndexFile(Root data)
    {
        var poem = data.Seasons.First().Poems.First();
        // SeasonId is derived from the suffix of Id; keep fixture IDs aligned with the season.
        poem.Id = $"{poem.Id[..poem.Id.LastIndexOf('_')]}_{data.Seasons.First().Id}";
        var path = new ContentFileGenerator(_configuration).GeneratePoemFile(data, poem);
        Assert.True(File.Exists(path));
    }

    [Theory]
    [Trait("UnitTest", "ContentGeneration")]
    [AutoDomainData]
    public void ShouldGenerateSeasonAllPoemFiles(Root data)
    {
        var season = data.Seasons.First();
        foreach (var poem in season.Poems)
            poem.Id = $"{poem.Id[..poem.Id.LastIndexOf('_')]}_{season.Id}";
        var paths = new ContentFileGenerator(_configuration).GenerateSeasonAllPoemFiles(data, season.Id).ToList();
        Assert.Equal(season.Poems.Count, paths.Count);
        Assert.All(paths, path => Assert.True(File.Exists(path)));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
