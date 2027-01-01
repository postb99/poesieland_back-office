using Microsoft.Extensions.Configuration;
using Toolbox.Domain;
using Toolbox.Generators;
using Toolbox.Settings;
using Xunit;

namespace Tests.Generators;

public sealed class WordCloudGeneratorTest : IDisposable
{
  private readonly string _directory = Path.Combine(Path.GetTempPath(), "wordcloud-generator-test-" + Guid.NewGuid().ToString("N"));
  private readonly IConfiguration _configuration;

  public WordCloudGeneratorTest()
  {
    var contentRoot = Path.Combine(_directory, "content", "fr", "seasons");
    Directory.CreateDirectory(Path.Combine(_directory, "content", "fr", "other-perspectives", "les-mois"));
    _configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
      [Constants.CONTENT_ROOT_DIR] = contentRoot
    }).Build();
  }

  [Fact]
  [Trait("UnitTest", "ContentGeneration")]
  public void ShouldGenerateWordCloudFiles()
  {
    var months = new[] { "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre" };
    foreach (var month in months)
      Directory.CreateDirectory(Path.Combine(_directory, "content", "fr", "other-perspectives", "les-mois", month));

    new WordCloudGenerator(_configuration).GenerateTextFiles(new Root());
    Assert.All(months, month => Assert.True(File.Exists(Path.Combine(_directory, "content", "fr", "other-perspectives", "les-mois", month, "wordcloud.txt"))));
  }  

  public void Dispose() => Directory.Delete(_directory, recursive: true);
}
