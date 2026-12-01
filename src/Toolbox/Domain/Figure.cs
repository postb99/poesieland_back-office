using System.Xml.Serialization;

namespace Toolbox.Domain;

public class Figure
{
    [XmlAttribute("filePath")] public required string FilePath { get; init; }

    [XmlAttribute("title")] public required string Title { get; init; }

    [XmlAttribute("caption")] public string? Caption { get; init; }

    public string FileContent =>
        $"{{{{< figure src=\"{FilePath}\" title=\"{Title.Escaped()}\" caption=\"{Caption?.Escaped()}\" >}}}}";
}
