using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml.Serialization;
using Toolbox.Consistency;
using Toolbox.Settings;

namespace Toolbox.Domain;

public class Poem
{
    [XmlAttribute("id")] public string Id { get; set; } = string.Empty;

    [XmlAttribute("type")] public string? PoemType { get; set; }

    [XmlElement("titre")] public string Title { get; set; } = string.Empty;

    [XmlElement("date")] public string TextDate { get; set; } = string.Empty;

    [XmlIgnore] public const string TextDateToIgnore = "01.01.1994";

    [XmlElement("categorie")] public List<Category> Categories { get; set; } = [];

    /// <summary>
    /// When coming from storage, equal to <see cref="DetailedMetric"/>.
    /// When importing poem, integer value or -1 when variable, because detailed metric is then determined by imported Info property.
    /// </summary>
    [XmlAttribute("longueurVers")]
    public string? VerseLength { get; set; }

    [XmlElement("info")] public string? Info { get; set; }

    [XmlElement("description")] public string? Description { get; set; }

    [XmlElement("picture")] public List<string> Pictures { get; set; } = [];

    [XmlElement("extraTag")] public List<string> ExtraTags { get; set; } = [];

    [XmlElement("location")] public List<string> Locations { get; set; } = [];

    [XmlElement("symbolicDay")] public List<string> SymbolicDays { get; set; } = [];

    [XmlElement("acrostiche")] public string? Acrostiche { get; set; }

    [XmlElement("acrosticheDouble")] public DoubleAcrostiche? DoubleAcrostiche { get; set; }
    
    [XmlElement("wordcloud")] public string? WordCloud { get; set; }
    
    [XmlElement("figure")] public List<Figure> Figures { get; set; } = [];
    
    [XmlElement("footNote")] public List<string> FootNotes { get; set; } = [];

    [XmlElement("para")] public List<Paragraph> Paragraphs { get; set; } = [];

    [XmlIgnore] public DateTime Date => TextDate.ToDateTime();
    
    [XmlIgnore] public bool IsSonnet => HasType(Domain.PoemType.Sonnet);

    [XmlIgnore] public string ContentFileName => $"{Id.GetStringBeforeLastUnderscore()}.md";
    
    [XmlIgnore] public bool HasVerseLength => !string.IsNullOrEmpty(VerseLength) && VerseLength != "0";

    [XmlIgnore]
    public bool HasVariableMetric => VerseLength is not null &&
                                     (VerseLength == "-1" || VerseLength.Contains(',') || VerseLength.Contains(' '));

    public bool HasMetric(int metric)
    {
        if (VerseLength!.Contains(','))
        {
            return VerseLength.ToIntArray().Contains(metric);
        }

        if (VerseLength.Contains(' '))
        {
            return false;
        }

        return int.Parse(VerseLength) == metric;
    }

    /// <summary>
    /// Real metric, either an integer or integers separated by comma + space.
    /// Useful for poem import from content files, because detailed metric is determined by imported Info property.
    /// </summary>
    [XmlIgnore]
    public string DetailedMetric
    {
        get
        {
            if (!HasVariableMetric)
                return VerseLength!;

            if (Info == null || !Info.StartsWith("Métrique variable : "))
            {
                throw new MetadataConsistencyException(
                    $"When metric is -1, info should begin with variable length indication: 'Métrique variable : ...'. Poem id: {Id}");
            }

            return Info.IndexOf('.') > -1 ? Info.Substring(20, Info.IndexOf('.') - 20) : Info.Substring(20);
        }
    }

    [XmlIgnore]
    public int SeasonId
    {
        get
        {
            if (int.TryParse(Id.Substring(Id.LastIndexOf('_') + 1), out var id))
            {
                return id;
            }

            throw new ArgumentException($"No season ID can be guessed from poem ID {Id}");
        }
    }

    [XmlIgnore] public int VersesCount => Paragraphs.SelectMany(x => x.Verses).Count();
    
    /// <summary>
    /// Filled from poem import only. Starts from 0, equal to imported weight - 1.
    /// </summary>
    [XmlIgnore] public int ContentFileIndex { get; set; }
    
    public bool HasType(PoemType poemType) => PoemType?.ToLowerInvariant() == poemType.ToString().ToLowerInvariant();

    public string FileContent(int poemIndex, MetricSettings metricSettings)
    {
        var content = new StringBuilder();
        AppendFrontMatter(content, poemIndex, metricSettings);
        AppendMarkdownContent(content);
        return content.ToString();
    }

    public string FrontMatterContent(int poemIndex, MetricSettings metricSettings)
    {
        var content = new StringBuilder();
        AppendFrontMatter(content, poemIndex, metricSettings);
        return content.ToString();
    }

    public string MarkdownContent()
    {
        var content = new StringBuilder();
        AppendMarkdownContent(content);
        return content.ToString();
    }

    private void AppendMarkdownContent(StringBuilder content)
    {
        AppendPoemBody(content);
        AppendFootNotes(content);
        AppendFigures(content);
        AppendNotice(content);
    }

    private void AppendFrontMatter(StringBuilder content, int poemIndex, MetricSettings metricSettings)
    {
        content.AppendLine("+++");
        AppendTomlString(content, "title", Title);
        AppendTomlString(content, "id", $"{Title.UnaccentedCleaned()}_{SeasonId}");
        content.AppendLine($"date = {Date:yyyy-MM-dd}");
        content.AppendLine($"weight = {poemIndex + 1}");

        AppendTomlArray(content, "categories", Categories.SelectMany(category => category.SubCategories));
        AppendTomlArray(content, "tags", BuildTags(metricSettings));

        AppendOptionalText(content, "info", Info);
        AppendOptionalText(content, "description", Description);
        AppendOptionalText(content, "wordcloud", WordCloud);
        AppendTomlArrayIfNotEmpty(content, "pictures", Pictures);
        AppendOptionalText(content, "poemType", PoemType is not null && PoemType.ToLowerInvariant() is not "default"
            ? PoemType.ToLowerInvariant()
            : null);
        AppendOptionalText(content, "acrostiche", Acrostiche);
        AppendOptionalText(content, "doubleAcrostiche",
            DoubleAcrostiche is null ? null : $"{DoubleAcrostiche.First} | {DoubleAcrostiche.Second}");

        if (VerseLength is not null)
            content.AppendLine($"verseLength = {(HasVariableMetric ? "-1" : VerseLength)}");

        AppendTomlArrayIfNotEmpty(content, "locations", Locations);
        AppendTomlArrayIfNotEmpty(content, "symbolicDays", SymbolicDays);
        content.AppendLine("LastModifierDisplayName = \"Barbara Post - Licence CC BY-NC-ND 4.0\"");
        content.AppendLine("+++");
        content.AppendLine();
    }

    private IEnumerable<string> BuildTags(MetricSettings metricSettings)
    {
        var tags = Categories.Select(category => category.Name.ToLowerInvariant()).Distinct().ToList();
        tags.AddRange(ExtraTags.Select(tag => tag.ToLowerInvariant()));
        tags.Add(Date.ToString("yyyy"));

        if (Acrostiche is not null)
            tags.Add("acrostiche");
        if (DoubleAcrostiche is not null)
            tags.Add("doubleAcrostiche");
        if (PoemType is not null && PoemType.ToLowerInvariant() is not "default")
            tags.Add(PoemType.ToLowerInvariant());
        if (HasVariableMetric)
            tags.Add("métrique variable");

        foreach (var metric in VerseLength!.Split(','))
        {
            var metricName = metricSettings.Metrics.FirstOrDefault(x => x.Length.ToString() == metric.Trim())?.Name;
            if (metricName is not null)
                tags.Add(metricName.ToLowerInvariant());
        }

        return tags;
    }

    private static void AppendTomlString(StringBuilder content, string key, string value) =>
        content.AppendLine($"{key} = \"{value.Escaped()}\"");

    private static void AppendOptionalText(StringBuilder content, string key, string? value)
    {
        if (value is null)
            return;

        if (key == "info")
        {
            var separator = value.Contains('\n') ? "\"\"\"" + Environment.NewLine
                : value.Contains("include \"", StringComparison.Ordinal) ? "'"
                : "\"";
            var text = separator == "\"" ? value.Escaped() : value;
            content.AppendLine($"{key} = {separator}{text}{separator}");
            return;
        }

        AppendTomlString(content, key, value);
    }

    private static void AppendTomlArrayIfNotEmpty(StringBuilder content, string key, IReadOnlyCollection<string> values)
    {
        if (values.Count > 0)
            AppendTomlArray(content, key, values);
    }

    private static void AppendTomlArray(StringBuilder content, string key, IEnumerable<string> values)
    {
        content.Append($"{key} = [");
        content.AppendJoin(", ", values.Select(value => $"\"{value.Escaped()}\""));
        content.AppendLine("]");
    }

    private void AppendPoemBody(StringBuilder content)
    {
        for (var i = 0; i < Paragraphs.Count; i++)
            content.Append(Paragraphs[i].FileContent(i == Paragraphs.Count - 1));
    }

    private void AppendFootNotes(StringBuilder content)
    {
        for (var i = 0; i < FootNotes.Count; i++)
        {
            content.AppendLine();
            content.AppendLine($"[^{i + 1}]: {FootNotes[i]}");
        }
    }

    private void AppendFigures(StringBuilder content)
    {
        foreach (var figure in Figures)
        {
            content.AppendLine();
            content.AppendLine(figure.FileContent);
        }
    }

    private void AppendNotice(StringBuilder content)
    {
        var infoLines = Info?.Split(Environment.NewLine)
            .Where(line => !line.StartsWith("Métrique variable")).ToList();
        var noticeInfo = infoLines is { Count: > 0 } ? string.Join(Environment.NewLine, infoLines) : null;

        if (noticeInfo is not null && noticeInfo.StartsWith("[^"))
            content.Append(noticeInfo);

        if ((noticeInfo is not null && !noticeInfo.StartsWith("[^"))
            || Acrostiche is not null || DoubleAcrostiche is not null)
        {
            content.AppendLine();
            content.AppendLine("{{% callout style=\"primary\" %}}");

            if (noticeInfo is not null)
            {
                content.Append(noticeInfo);
                if (!noticeInfo.EndsWith('.'))
                    content.Append('.');
            }

            if (Acrostiche is not null || DoubleAcrostiche is not null)
            {
                if (noticeInfo is not null)
                    content.AppendLine().AppendLine();

                if (Acrostiche is not null)
                {
                    content.Append($"Acrostiche : {Acrostiche}");
                    if (!new List<char> { '.', '?', '!' }.Contains(Acrostiche[^1]))
                        content.Append('.');
                }
                else if (DoubleAcrostiche is not null)
                {
                    content.Append(
                        $"Acrostiche croisé (lignes impaires puis paires) : {DoubleAcrostiche.First} / {DoubleAcrostiche.Second}.");
                }
            }

            content.AppendLine();
            content.AppendLine("{{% /callout %}}");
        }
    }
}
