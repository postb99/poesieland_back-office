using Microsoft.Extensions.Configuration;
using Toolbox.Domain;
using Toolbox.Settings;

namespace Toolbox.Generators;

public class ContentFileGenerator
{
    private readonly IConfiguration _configuration;
    private readonly MetricSettings _metricsSettings = new();
    
    public ContentFileGenerator(IConfiguration configuration)
    {
        _configuration = configuration;
        _configuration.GetSection(Constants.METRIC_SETTINGS).Bind(_metricsSettings);
    }

    /// <summary>
    /// Generates _index.md file for a season.
    /// </summary>
    /// <param name="data">The root object containing season data.</param>
    /// <param name="seasonId">An existing season id.</param>
    /// <returns>The generated _index.md file path.</returns>
    public string GenerateSeasonIndexFile(Root data, int seasonId)
    {
        var season = data.Seasons.First(x => x.Id == seasonId);
        var rootDir = Path.Combine(Directory.GetCurrentDirectory(), _configuration[Constants.CONTENT_ROOT_DIR]!);
        var contentDir = Path.Combine(rootDir, season.ContentDirectoryName);
        var indexFile = Path.Combine(contentDir, "_index.md");
        Directory.CreateDirectory(contentDir);
        File.WriteAllText(indexFile, season.IndexFileContent());

        rootDir = Path.Combine(Directory.GetCurrentDirectory(), _configuration[Constants.CHART_DATA_FILES_ROOT_DIR]!);
        contentDir = Path.Combine(rootDir, $"season-{seasonId}");
        Directory.CreateDirectory(contentDir);

        return indexFile;
    }

    /// <summary>
    /// Generates a content file for a specified poem.
    /// </summary>
    /// <param name="data">The root object containing season and poem data.</param>
    /// <param name="poem">The poem object for which the content file is generated.</param>
    /// <returns>The file path of the generated poem content file.</returns>
    public string GeneratePoemFile(Root data, Poem poem)
    {
        var season = data.Seasons.First(x => x.Id == poem.SeasonId);
        var poemIndex = season.Poems.IndexOf(poem);
        var rootDir = Path.Combine(Directory.GetCurrentDirectory(), _configuration[Constants.CONTENT_ROOT_DIR]!);
        var contentDir = Path.Combine(rootDir, season.ContentDirectoryName);
        Directory.CreateDirectory(contentDir);
        var indexFile = Path.Combine(contentDir, poem.ContentFileName);
        File.WriteAllText(indexFile, poem.FileContent(poemIndex, _metricsSettings));

        return indexFile;
    }

    /// <summary>
    /// Generates content files for all poems within a specified season.
    /// </summary>
    /// <param name="data">The root object containing season and poem data.</param>
    /// <param name="seasonId">The ID of the season whose poems' content files will be generated.</param>
    /// <returns>The file path of the generated poem content files.</returns>
    public IEnumerable<string> GenerateSeasonAllPoemFiles(Root data, int seasonId)
    {
        var season = data.Seasons.First(x => x.Id == seasonId);
        var rootDir = Path.Combine(Directory.GetCurrentDirectory(), _configuration[Constants.CONTENT_ROOT_DIR]!);
        var contentDir = Path.Combine(rootDir, season.ContentDirectoryName);
        var names = season.Poems.Select(x => x.ContentFileName).ToList();
        Directory.CreateDirectory(contentDir);
        // L'indice est déjà connu : supprimer IndexOf pour chaque poème évite un parcours
        // quadratique de la saison, ainsi que les recherches et créations de dossier répétées.
        for (var index = 0; index < season.Poems.Count; index++)
        {
            var path = Path.Combine(contentDir, names[index]);
            File.WriteAllText(path, season.Poems[index].FileContent(index, _metricsSettings));
            yield return path;
        }
    }

    /// <summary>
    /// Generates content files for all poems within all seasons.
    /// </summary>
    /// <param name="data">The root object containing season and poem data.</param>
    public void GenerateAllPoemFiles(Root data)
    {
        foreach (var season in data.Seasons)
            foreach (var _ in GenerateSeasonAllPoemFiles(data, season.Id)) { }
    }
}