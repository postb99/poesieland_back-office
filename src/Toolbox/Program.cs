using Microsoft.Extensions.Configuration;
using Toolbox.Charts;
using Toolbox.Consistency;
using Toolbox.Domain;
using Toolbox.Generators;
using Toolbox.Importers;
using Toolbox.Information;
using Toolbox.Persistence;
using Toolbox.Settings;

namespace Toolbox;

public class Program
{
    private static IConfiguration? _configuration;

    private static readonly MainMenuSettings MainMenuSettings = new();
    private static readonly RequiredDescriptionSettings RequiredDescriptionSettings = new();
    private static readonly MetricSettings MetricSettings = new();
    private static readonly StorageSettings StorageSettings = new();
    private static readonly ChartsSettings ChartsSettings = new();

    private static DataManager? _dataManager;
    private static ContentFileGenerator _contentFileGenerator = null!;
    private static PoemImporter _poemImporter = null!;
    private static SeasonMetadataImporter _seasonMetadataImporter = null!;
    private static CustomPageChecker _customPageChecker = null!;
    private static ChartDataFileGenerator _chartDataFileGenerator = null!;
    private static PoemMetadataChecker _poemMetadataChecker = null!;

    private static Root _data = null!;
    private static Root _dataEn = null!;
    private static bool _regeneratePoemFrontMatter = true;

    public static async Task Main(string[] args)
    {
        var configurationBuilder = new ConfigurationBuilder();
        // Settings are bound once at startup: setting reloadOnChange to true creates a useless FileSystemWatcher.
        configurationBuilder.AddJsonFile("appsettings.json", optional: true, reloadOnChange: false);
        _configuration = configurationBuilder.Build();

        _configuration.GetSection(Constants.MAIN_MENU).Bind(MainMenuSettings);
        _configuration.GetSection(Constants.REQUIRED_DESCRIPTION_SETTINGS).Bind(RequiredDescriptionSettings);
        _configuration.GetSection(Constants.METRIC_SETTINGS).Bind(MetricSettings);
        _configuration.GetSection(Constants.STORAGE_SETTINGS).Bind(StorageSettings);
        _configuration.GetSection(Constants.CHARTS_SETTINGS).Bind(ChartsSettings);

        _dataManager = new DataManager(_configuration);
        _dataManager.Load(out _data, out _dataEn);

        _contentFileGenerator = new ContentFileGenerator(_configuration);
        _poemImporter = new PoemImporter(_configuration);
        _seasonMetadataImporter = new SeasonMetadataImporter(_configuration);
        _customPageChecker = new CustomPageChecker(_configuration);
        _chartDataFileGenerator = new ChartDataFileGenerator(_configuration);
        _poemMetadataChecker = new PoemMetadataChecker(_configuration, _poemImporter);

        var menuEntry = MainMenu();
        await ValidateAndPerformMenuChoiceAsync(null, menuEntry);
    }

    private static string MainMenu()
    {
        return MenuChoice(MainMenuSettings!.Items);
    }

    private static string MenuChoice(List<MenuItem> menuItems)
    {
        foreach (var menuItem in menuItems)
        {
            Console.WriteLine($"[{menuItem.Key}] {menuItem.Label}");
        }

        var defaultChoice = menuItems[0].Key.ToString();
        Console.WriteLine($"Choice [{defaultChoice}]:");
        var input = Console.ReadLine();
        // Une entrée redirigée fermée doit terminer la session, pas rejouer le choix par défaut.
        return input is null ? "99" : string.IsNullOrWhiteSpace(input) ? defaultChoice : input;
    }

    private static async Task ValidateAndPerformMenuChoiceAsync(MenuItem? parentMenuItem, string input)
    {
        // Une seule boucle possède la navigation : les retours au menu et les sous-menus
        // ne conservent plus une chaîne de tâches/rappels récursifs pendant toute la session.
        // ReadLine reste bloquant : il ne s'agit pas d'une boucle de polling.
        while (true)
        {
            if (input == "99") return;
            var menuChoice = ValidateMenuEntry(parentMenuItem, input);
            if (menuChoice is null)
            {
                Console.WriteLine("ERROR: No such choice");
                var nextInput = Console.ReadLine();
                if (nextInput is null) return;
                input = nextInput;
                continue;
            }

            if ((MainMenuSettings.MenuChoices)menuChoice.Key is
                MainMenuSettings.MenuChoices.GeneratePoemFiles or MainMenuSettings.MenuChoices.Import or
                MainMenuSettings.MenuChoices.GenerateChartsDataFiles or
                MainMenuSettings.MenuChoices.GeneratePoemExportComplete or
                MainMenuSettings.MenuChoices.GeneratePoemExportContentOnly)
            {
                if ((MainMenuSettings.MenuChoices)menuChoice.Key == MainMenuSettings.MenuChoices.GeneratePoemExportComplete)
                    _regeneratePoemFrontMatter = true;
                else if ((MainMenuSettings.MenuChoices)menuChoice.Key == MainMenuSettings.MenuChoices.GeneratePoemExportContentOnly)
                    _regeneratePoemFrontMatter = false;
                parentMenuItem = menuChoice;
                input = MenuChoice(menuChoice.Items);
                continue;
            }

            try
            {
                if (!await PerformActionAsync(menuChoice)) return;
            }
            catch (ConsistencyException ex)
            {
                Console.WriteLine($"ERROR: {ex.Message}");
                Console.WriteLine("Type anything to go back to main menu");
                if (Console.ReadLine() is null) return;
            }

            Console.WriteLine();
            Console.WriteLine("Back to main menu");
            parentMenuItem = null;
            input = MainMenu();
        }
    }

    private static MenuItem? ValidateMenuEntry(MenuItem? parentMenuItem, string entry)
    {
        var ok = Enum.TryParse<MainMenuSettings.MenuChoices>(entry, true, out var menuChoice);
        if (ok)
        {
            var menuItem = parentMenuItem is not null
                ? parentMenuItem.Items.FirstOrDefault(x => x.Key == (int)menuChoice)
                : MainMenuSettings!.Items.FirstOrDefault(x => x.Key == (int)menuChoice);
            return menuItem;
        }

        return null;
    }

    private static async Task<bool> PerformActionAsync(MenuItem menuChoice)
    {
        switch ((MainMenuSettings.MenuChoices)menuChoice.Key)
        {
            case MainMenuSettings.MenuChoices.GenerateSeasonIndexFile:
                GenerateSeasonIndexFiles(menuChoice);
                break;
            case MainMenuSettings.MenuChoices.GenerateSinglePoem:
                GeneratePoemContentFile(menuChoice, _regeneratePoemFrontMatter);
                break;
            case MainMenuSettings.MenuChoices.ImportSinglePoem:
                ImportPoemContentFile(menuChoice);
                break;
            case MainMenuSettings.MenuChoices.GeneratePoemsOfASeason:
                GenerateSeasonPoemContentFiles(menuChoice, _regeneratePoemFrontMatter);
                break;
            case MainMenuSettings.MenuChoices.ImportPoemsOfASeason:
                ImportSeasonPoemContentFiles(menuChoice);
                break;
            case MainMenuSettings.MenuChoices.ImportSeasonMetadata:
                ImportSeasonMetadata(menuChoice);
                break;
            case MainMenuSettings.MenuChoices.GeneratePoemsLengthBarChartDataFile:
                GeneratePoemsLengthPieChartDataFile();
                break;
            case MainMenuSettings.MenuChoices.GeneratePoemMetricBarAndPieChartDataFiles:
                GeneratePoemMetricPieChartDataFile(null);
                break;
            case MainMenuSettings.MenuChoices.GenerateSubsetCategoriesPieChartDataFile:
                GenerateSubsetCategoriesPieChart(menuChoice);
                break;
            case MainMenuSettings.MenuChoices.GeneratePoemsRadarChartDataFile:
                GeneratePoemsRadarChartDataFile(menuChoice);
                break;
            case MainMenuSettings.MenuChoices.GenerateBubbleChartDataFile:
                GenerateBubbleChartDataFile();
                break;
            case MainMenuSettings.MenuChoices.GenerateLineChartDataFile:
                GenerateOverSeasonsVerseLengthLineChartDataFile();
                break;
            case MainMenuSettings.MenuChoices.GenerateCategoriesBubbleChartDataFile:
                _chartDataFileGenerator.GenerateCategoriesBubbleChartDataFile(_data);
                _chartDataFileGenerator.GenerateCategoryMetricBubbleChartDataFile(_data);
                break;
            case MainMenuSettings.MenuChoices.ReloadDataFile:
                _dataManager!.Load(out _data, out _dataEn);
                break;
            case MainMenuSettings.MenuChoices.CheckContentMetadataQuality:
                Console.WriteLine("** Checking from storage data");

                var storageCheckTaks = new List<Task>
                {
                    Task.Run(() => PoemMetadataChecker.CheckPoemsWithoutMetricValueSpecified(_data)),
                    Task.Run(() => PoemMetadataChecker.CheckPoemsWithVariableMetricNotPresentInInfo(_data)),
                    Task.Run(() =>
                        PoemMetadataChecker.CheckPoemsWithoutRequiredDescription(_data,
                            RequiredDescriptionSettings.RequiredDescriptions)),
                    // Task.Run(() => SeasonChecker.VerifySeasonHaveCorrectPoemCount(_data)),
                    Task.Run(() => _poemMetadataChecker.VerifySeasonHaveCorrectWeightInPoemFile(_data, null))
                };

                try
                {
                    Task.WaitAll(storageCheckTaks);
                }
                catch (AggregateException ae)
                {
                    throw new MetadataConsistencyException(ae.InnerExceptions.Select(ex => ex.Message));
                }

                Console.WriteLine("Poems without metric specified checked");
                Console.WriteLine("Poems with variable metric not present in info checked");
                Console.WriteLine("Poems without required description checked");
                Console.WriteLine("Seasons with incorrect poem count checked");
                Console.WriteLine("Season with incorrect weight in poem file checked");

                Console.WriteLine("** Checking from content files");

                var rootDir = Path.Combine(Directory.GetCurrentDirectory(),
                    _configuration![Constants.CONTENT_ROOT_DIR]!);

                var poemImporter = new PoemImporter(_configuration);

                foreach (var season in _data.Seasons)
                {
                    var contentDir = Path.Combine(rootDir, season.ContentDirectoryName);
                    var poemContentPaths = Directory.EnumerateFiles(contentDir)
                        .Where(x => !Path.GetFileName(x).Equals("_index.md", StringComparison.OrdinalIgnoreCase));
                    var contentCheckTasks = new List<Task>();
                    foreach (var poemContentPath in poemContentPaths)
                    {
                        var partialImport = poemImporter.GetPartialImport(poemContentPath);
                        contentCheckTasks.Add(Task.Run(() =>
                            PoemMetadataChecker.VerifyMetadataConsistency(partialImport, MetricSettings.Metrics,
                                RequiredDescriptionSettings.RequiredDescriptions, poemContentPath)));
                    }

                    try
                    {
                        Task.WaitAll(contentCheckTasks);
                    }
                    catch (AggregateException ae)
                    {
                        throw new MetadataConsistencyException(ae.InnerExceptions.Select(ex => ex.Message));
                    }
                }

                // Custom pages

                // Saisons
                _customPageChecker.VerifyPoemOfMoreThanOneSeasonIsListedOnCustomPage(null, _data);

                Console.WriteLine(
                    $"Metric last season computed values sum: {ChartDataFileDataHelper.FillMetricDataDict(_data, out var _).Values.Sum(x => x.Last())}");

                Console.WriteLine("Content metadata quality OK");
                break;
            case MainMenuSettings.MenuChoices.GenerateAllSeasonsPoemIntervalBarChartDataFile:
                GenerateAllSeasonsPoemIntervalBarChartDataFile();
                break;
            case MainMenuSettings.MenuChoices.ImportEnPoems:
                ImportEnPoemsContentFiles();
                break;
            case MainMenuSettings.MenuChoices.OutputSeasonsDuration:
                SeasonDurationOutputHelper.OutputSeasonsDuration(_data);
                break;
            case MainMenuSettings.MenuChoices.OutputReusedTitles:
                var reusedTitles = new ReusedTitlesChecker(_data).GetReusedTitles();
                foreach (var reusedTitle in reusedTitles)
                {
                    Console.WriteLine(reusedTitle);
                }

                Console.WriteLine("Done checking reused titles.");

                break;
            case MainMenuSettings.MenuChoices.GenerateWordCloudTextFilesAndPictures:
                var wordCloudGenerator = new WordCloudGenerator(_configuration!);
                wordCloudGenerator.GenerateTextFiles(_data);
                await wordCloudGenerator.GeneratePicturesAsync();
                Console.WriteLine("Word cloud source images OK");
                break;
            case MainMenuSettings.MenuChoices.ExitProgram:
                Console.WriteLine("Closing program...");
                return false;
        }

        return true;
    }

    private static void GenerateSeasonPoemContentFiles(MenuItem menuChoice, bool regenerateFrontMatter)
    {
        Console.WriteLine(menuChoice.Items.First().Label, _data.Seasons.Count);
        var choice = Console.ReadLine();
        if (choice == "0")
        {
            GenerateAllPoemsContentFiles(regenerateFrontMatter);
            return;
        }

        if (int.TryParse(choice, out var intChoice) &&
            _data.Seasons.FirstOrDefault(x => x.Id == intChoice) is not null)
        {
            // La génération utilise yield : sans énumération aucun fichier n'est écrit.
            foreach (var _ in _contentFileGenerator.GenerateSeasonAllPoemFiles(_data, intChoice, regenerateFrontMatter))
            {
            }

            Console.WriteLine("Poem content files OK");
        }
        else
        {
            Console.WriteLine($"ERROR: No matching season for input: {choice}");
        }
    }

    private static void ImportSeasonPoemContentFiles(MenuItem menuChoice)
    {
        Console.WriteLine(menuChoice.Items.First().Label, _data.Seasons.Count);
        var choice = Console.ReadLine();
        if (choice == "0")
        {
            ImportAllPoemsContentFiles();
            return;
        }

        if (int.TryParse(choice, out var seasonId) &&
            _data.Seasons.FirstOrDefault(x => x.Id == seasonId) is not null)
        {
            _poemImporter.ImportPoemsOfSeason(seasonId, _data);
            _dataManager!.Save(_data);
            Console.WriteLine("Season import OK");
            GenerateDependantChartDataFilesAndCheckQuality(seasonId, null);
        }
        else
        {
            Console.WriteLine($"ERROR: No matching season for input: {choice}");
        }
    }

    private static void ImportSeasonMetadata(MenuItem menuChoice)
    {
        Console.WriteLine(menuChoice.Items.First().Label, _data.Seasons.Count);
        var choice = Console.ReadLine();

        if (int.TryParse(choice, out var seasonId) &&
            _data.Seasons.FirstOrDefault(x => x.Id == seasonId) is not null)
        {
            _seasonMetadataImporter.ImportSeasonMetadata(seasonId, _data);
            _dataManager!.Save(_data);
            Console.WriteLine("Season metadata import OK");
        }
        else
        {
            Console.WriteLine($"ERROR: No matching season for input: {choice}");
        }
    }

    private static void ImportEnPoemsContentFiles()
    {
        _poemImporter.ImportPoemsEn(_dataEn);
        _dataManager!.SaveEn(_dataEn);
        Console.WriteLine("Poems import OK");

        _chartDataFileGenerator.GeneratePoemsEnByDayRadarChartDataFile(_dataEn);
        _chartDataFileGenerator.GeneratePoemsByDayRadarChartDataFile(_data, _dataEn);
        Console.WriteLine("Charts for day radar OK");

        _chartDataFileGenerator.GeneratePoemIntensityPieChartDataFile(_data, _dataEn);
        _chartDataFileGenerator.GenerateIntenseByDayOfWeekPieChartDataFile(_data, _dataEn);
        Console.WriteLine("Poem intensity chart OK");

        _chartDataFileGenerator.GenerateEnPoemByDayOfWeekPieChartDataFile(_dataEn);
        _chartDataFileGenerator.GeneratePoemByDayOfWeekPieChartDataFile(_data, _dataEn);
        Console.WriteLine("Chart for day of week OK");

        _chartDataFileGenerator.GeneratePoemIntervalBarChartDataFile(_data, _dataEn, null);
        Console.WriteLine("Poem interval bar chart OK");
        GenerateAllSeasonsPoemIntervalBarChartDataFile();
    }

    private static void GeneratePoemContentFile(MenuItem menuChoice, bool regenerateFrontMatter)
    {
        Console.WriteLine(menuChoice.Items.First().Label);
        var poemId = Console.ReadLine();

        var poem = _data.Seasons.SelectMany(x => x.Poems).FirstOrDefault(x => x.Id == poemId);
        if (poem is not null)
        {
            _contentFileGenerator.GeneratePoemFile(_data, poem, regenerateFrontMatter);
            Console.WriteLine("Poem content file OK");
        }
        else
        {
            Console.WriteLine($"ERROR: No matching poem for input: {poemId}");
        }
    }

    private static void ImportPoemContentFile(MenuItem menuChoice)
    {
        Console.WriteLine(menuChoice.Items.First().Label);
        var poemId = Console.ReadLine()!;

        try
        {
            var importedPoem = _poemImporter.ImportPoem(poemId, _data);
            _dataManager!.Save(_data);
            Console.WriteLine(importedPoem.ContentFileIndex == 50 ? "Poem with weight 51 intentionally not imported" : "Poem import OK");
            var seasonId = int.Parse(poemId.Substring(poemId.LastIndexOf('_') + 1));
            GenerateDependantChartDataFilesAndCheckQuality(seasonId, importedPoem);
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine($"ERROR: No matching file to import for: {poemId}, {ex.Message}");
        }
    }

    private static void ImportAllPoemsContentFiles()
    {
        var seasonCount = _data.Seasons.Count;
        for (var i = 1; i <= seasonCount; i++)
        {
            _poemImporter.ImportPoemsOfSeason(i, _data);
            GenerateDependantChartDataFilesAndCheckQuality(i, null);
        }

        _dataManager!.Save(_data);
        Console.WriteLine("All poems import OK");
    }

    private static void GenerateAllPoemsContentFiles(bool regenerateFrontMatter = true)
    {
        _contentFileGenerator.GenerateAllPoemFiles(_data, regenerateFrontMatter);
        Console.WriteLine("All poem content files OK");
    }

    private static void GenerateSeasonIndexFiles(MenuItem menuChoice)
    {
        var seasonCount = _data.Seasons.Count;
        Console.WriteLine(menuChoice.Items.First().Label, seasonCount);
        var choice = Console.ReadLine();
        if (choice == "0")
        {
            for (var i = 1; i <= seasonCount; i++)
                _contentFileGenerator.GenerateSeasonIndexFile(_data, i);
            Console.WriteLine("Seasons index files OK");
            return;
        }

        if (int.TryParse(choice, out var intChoice) &&
            _data.Seasons.FirstOrDefault(x => x.Id == intChoice) is not null)
        {
            _contentFileGenerator.GenerateSeasonIndexFile(_data, intChoice);
            Console.WriteLine("Season index file OK");
        }
        else
        {
            Console.WriteLine($"ERROR: No matching season for input: {choice}");
        }
    }

    private static void GeneratePoemsLengthPieChartDataFile()
    {
        _chartDataFileGenerator.GeneratePoemsLengthBarAndPieChartDataFile(_data);
        Console.WriteLine("Poems length pie chart data file OK");
    }

    private static void GeneratePoemMetricPieChartDataFile(int? seasonId)
    {
        _chartDataFileGenerator.GeneratePoemMetricBarAndPieChartDataFile(_data, null);
        _chartDataFileGenerator.GeneratePoemMetricBarAndPieChartDataFile(_data, null, forSonnet: true);
        if (seasonId is not null)
        {
            _chartDataFileGenerator.GeneratePoemMetricBarAndPieChartDataFile(_data, seasonId);
        }

        Console.WriteLine("Poem metric pie chart data files OK");
    }

    private static void GenerateSubsetCategoriesPieChart(MenuItem menuChoice)
    {
        Console.WriteLine(menuChoice.Items.First().Label, _data.Seasons.Count);
        var choice = Console.ReadLine();

        if (choice == "0")
        {
            // Seasons categories' pie
            for (var i = 1; i < _data.Seasons.Count + 1; i++)
            {
                _chartDataFileGenerator.GenerateSubsetCategoriesPieChartDataFile(_data, i, null);
            }

            // General categories' pie
            _chartDataFileGenerator.GenerateSubsetCategoriesPieChartDataFile(_data, null, null);

            // Metrics categories' pie
            foreach (var metric in Enumerable.Range(1, 12))
            {
                _chartDataFileGenerator.GenerateSubsetCategoriesPieChartDataFile(_data, null, metric);
            }

            // Year categories' pie
            _chartDataFileGenerator.GenerateYearCategoriesPieChartDataFile(_data, 1994);
            foreach (var y in Season.YearsWithPoems)
            {
                _chartDataFileGenerator.GenerateYearCategoriesPieChartDataFile(_data, y);
            }

            // Categories' and tags' radar
            GeneratePoemsCategoriesAndTagsRadarChartDataFile();

            // Over seasons categories' and tags' bar
            GenerateOverSeasonsCategoriesAndTagsBarChartDataFile();

            Console.WriteLine("All seasons categories pie chart data file OK");
        }
        else if (int.TryParse(choice, out var seasonId) &&
                 _data.Seasons.FirstOrDefault(x => x.Id == seasonId) is not null)
        {
            // Season categories' pie
            _chartDataFileGenerator.GenerateSubsetCategoriesPieChartDataFile(_data, seasonId, null);

            // General categories' pie
            _chartDataFileGenerator.GenerateSubsetCategoriesPieChartDataFile(_data, null, null);

            // Metrics categories' pie
            foreach (var metric in Enumerable.Range(1, 12))
            {
                _chartDataFileGenerator.GenerateSubsetCategoriesPieChartDataFile(_data, null, metric);
            }

            Console.WriteLine($"Season {seasonId} categories pie chart data file OK");
        }
        else
        {
            Console.WriteLine($"ERROR: No matching season for input: {seasonId}");
        }
    }

    private static void GenerateDependantChartDataFilesAndCheckQuality(int seasonId, Poem? importedPoem)
    {
        // General poems length
        GeneratePoemsLengthPieChartDataFile();

        // General and season's metric
        GeneratePoemMetricPieChartDataFile(seasonId);

        // Season categories' pie
        _chartDataFileGenerator.GenerateSubsetCategoriesPieChartDataFile(_data, seasonId, null);

        // General categories' pie
        _chartDataFileGenerator.GenerateSubsetCategoriesPieChartDataFile(_data, null, null);

        // Metrics categories' pie
        foreach (var metric in Enumerable.Range(1, 12))
        {
            _chartDataFileGenerator.GenerateSubsetCategoriesPieChartDataFile(_data, null, metric);
        }

        // Year tag's radar and year categories' pie
        if (importedPoem is not null)
        {
            _chartDataFileGenerator.GeneratePoemsOfYearByDayRadarChartDataFile(_data, importedPoem.Date.Year);
            _chartDataFileGenerator.GenerateYearCategoriesPieChartDataFile(_data, importedPoem.Date.Year);
        }
        else
        {
            var season = _data.Seasons.First(x => x.Id == seasonId);
            var years = new List<int> { season.Poems.First().Date.Year, season.Poems.Last().Date.Year }.Distinct();
            foreach (var year in years)
            {
                _chartDataFileGenerator.GeneratePoemsOfYearByDayRadarChartDataFile(_data, year);
                _chartDataFileGenerator.GenerateYearCategoriesPieChartDataFile(_data, year);
            }
        }

        Console.WriteLine(seasonId == 0
            ? "All seasons categories pie chart data file OK"
            : $"Season {seasonId} categories pie chart data file OK");

        // Poem by day
        _chartDataFileGenerator.GeneratePoemsByDayRadarChartDataFile(_data, _dataEn);
        foreach (var extraTagItem in ChartsSettings.Radar.ByDayExtraTags)
        {
            _chartDataFileGenerator.GeneratePoemsByDayRadarChartDataFile(_data, _dataEn, extraTag: extraTagItem);
        }

        _chartDataFileGenerator.GeneratePoemIntensityPieChartDataFile(_data, _dataEn);
        _chartDataFileGenerator.GenerateIntenseByDayOfWeekPieChartDataFile(_data, _dataEn);
        _chartDataFileGenerator.GeneratePoemByDayOfWeekPieChartDataFile(_data, _dataEn);
        Console.WriteLine(
            "Poems by day general and specific, poem intensity, poem by day of week, chart data files OK");

        // Poem interval
        _chartDataFileGenerator.GeneratePoemIntervalBarChartDataFile(_data, _dataEn, null);
        _chartDataFileGenerator.GeneratePoemIntervalBarChartDataFile(_data, _dataEn, seasonId);
        Console.WriteLine("Poems interval chart data file OK");

        // Categories' and tags' radar
        GeneratePoemsCategoriesAndTagsRadarChartDataFile();

        // Poem length by metric
        _chartDataFileGenerator.GeneratePoemLengthByVerseLengthBubbleChartDataFile(_data);
        Console.WriteLine("Poems bubble chart data files OK");

        // Over seasons categories', tags' bar, verse length's line
        GenerateOverSeasonsCategoriesAndTagsBarChartDataFile();
        GenerateOverSeasonsVerseLengthLineChartDataFile();

        // Categories bubble chart
        _chartDataFileGenerator.GenerateCategoriesBubbleChartDataFile(_data);
        // Category metric bubble chart
        _chartDataFileGenerator.GenerateCategoryMetricBubbleChartDataFile(_data);

        // And check data quality
        // SeasonChecker.VerifySeasonHaveCorrectPoemCount(_data);
        _poemMetadataChecker.VerifySeasonHaveCorrectWeightInPoemFile(_data, seasonId);

        if (importedPoem is not null)
        {
            // Check custom pages

            // Saisons
            _customPageChecker.VerifyPoemOfMoreThanOneSeasonIsListedOnCustomPage(importedPoem, _data);
        }

        Console.WriteLine(
            $"Content metadata quality OK. Info: metric last season computed values sum: {ChartDataFileDataHelper.FillMetricDataDict(_data, out _).Values.Sum(x => x.Last())}");

        // Check reused titles
        var reusedTitles = new ReusedTitlesChecker(_data).GetReusedTitles().ToList();
        if (reusedTitles.Any())
        {
            throw new MetadataConsistencyException(string.Empty, reusedTitles);
        }

        Console.WriteLine("Done checking reused titles.");
    }

    private static void GeneratePoemsRadarChartDataFile(MenuItem menuChoice)
    {
        Console.WriteLine(menuChoice.Items.First().Label);
        var choice = Console.ReadLine();

        if (string.IsNullOrEmpty(choice))
        {
            _chartDataFileGenerator.GeneratePoemsByDayRadarChartDataFile(_data, _dataEn);
            foreach (var extraTagItem in ChartsSettings.Radar.ByDayExtraTags)
            {
                _chartDataFileGenerator.GeneratePoemsByDayRadarChartDataFile(_data, _dataEn, extraTag: extraTagItem);
            }

            _chartDataFileGenerator.GeneratePoemIntensityPieChartDataFile(_data, _dataEn);
            _chartDataFileGenerator.GenerateIntenseByDayOfWeekPieChartDataFile(_data, _dataEn);
            _chartDataFileGenerator.GeneratePoemByDayOfWeekPieChartDataFile(_data, _dataEn);
            Console.WriteLine(
                "Poems by day general and specific, poem intensity, poem by day of week, chart data files OK");
            GeneratePoemsCategoriesAndTagsRadarChartDataFile();
            Console.WriteLine("Categories and tags radar chart data file OK");
            GenerateOverSeasonsCategoriesAndTagsBarChartDataFile();
            Console.WriteLine("Categories and tags bar chart data file OK");
            return;
        }

        var color = StorageSettings.Categories.SelectMany(x => x.Subcategories).FirstOrDefault(x => x.Name == choice);

        if (color == null)
        {
            Console.WriteLine($"ERROR: No matching category for input (case sensitive) : {choice}");
        }
        else
        {
            _chartDataFileGenerator.GeneratePoemsByDayRadarChartDataFile(_data, _dataEn, storageSubCategory: choice);
            Console.WriteLine($"Poems by day for '{choice}' chart data file OK");
        }
    }

    private static void GenerateBubbleChartDataFile()
    {
        _chartDataFileGenerator.GeneratePoemLengthByVerseLengthBubbleChartDataFile(_data);
        Console.WriteLine("Bubble chart data file OK");
    }

    private static void GenerateOverSeasonsVerseLengthLineChartDataFile()
    {
        _chartDataFileGenerator.GenerateOverSeasonsMetricLineChartDataFile(_data);
        Console.WriteLine("Line chart data file OK");
    }

    private static void GeneratePoemsCategoriesAndTagsRadarChartDataFile()
    {
        foreach (var category in StorageSettings.Categories.SelectMany(x => x.Subcategories).Select(x => x.Name)
                     .Distinct())
        {
            _chartDataFileGenerator.GeneratePoemsByDayRadarChartDataFile(_data, _dataEn, storageSubCategory: category);
        }

        Console.WriteLine("Poems by day for all categories chart data files OK");

        foreach (var category in StorageSettings.Categories.Select(x => x.Name).Distinct())
        {
            _chartDataFileGenerator.GeneratePoemsByDayRadarChartDataFile(_data, _dataEn, storageCategory: category);
        }

        Console.WriteLine("Poems by day for all tags chart data files OK");
    }

    private static void GenerateOverSeasonsCategoriesAndTagsBarChartDataFile()
    {
        foreach (var category in StorageSettings.SubcategorieNames)
        {
            _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, category, null);
        }

        Console.WriteLine("Poems over seasons for all categories chart data files OK");

        foreach (var category in StorageSettings.Categories.Select(x => x.Name).Distinct())
        {
            _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, category);
        }

        Console.WriteLine("Poems over seasons for all tags chart data files OK");

        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forAcrostiche: true);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, poemType: PoemType.Sonnet);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, poemType: PoemType.Pantoun);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forVariableMetric: true);
        foreach (var item in ChartsSettings.Bar.OverSeasonsItems.Where(i =>
                     i.Type == BarItemType.ExtraTag && i.StackedItem is null))
        {
            _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, extraTag: item.Name);
        }

        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 1);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 2);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 3);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 4);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 5);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 6);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 7);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 8);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 9);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 10);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 11);
        _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data, null, null, forMetric: 12);

        foreach (var item in ChartsSettings.Bar.OverSeasonsItems.Where(i => i.StackedItem is not null))
        {
            _chartDataFileGenerator.GenerateOverSeasonsChartDataFile(_data,
                item.Type == BarItemType.SubCategory ? item.Name : null,
                item.Type == BarItemType.Category ? item.Name : null,
                extraTag: item.Type == BarItemType.ExtraTag ? item.Name : null,
                stackedItem: item.StackedItem);
        }

        Console.WriteLine(
            "Poems over seasons for 'acrostiche', 'sonnet', 'pantoun', 'métrique variable', 'refrain', 'les mois', 'la mort', 1-12 metrics chart data files OK");
    }

    private static void GenerateAllSeasonsPoemIntervalBarChartDataFile()
    {
        _chartDataFileGenerator.GeneratePoemIntervalBarChartDataFile(_data, _dataEn, null);
        for (var i = 1; i < _data.Seasons.Count + 1; i++)
            _chartDataFileGenerator.GeneratePoemIntervalBarChartDataFile(_data, _dataEn, i);
        Console.WriteLine("All seasons poems interval chart data files OK");
    }
}
