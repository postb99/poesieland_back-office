using System.Text.RegularExpressions;
using Toolbox.Domain;

namespace Toolbox.Processors;

public class PoemContentProcessor
{
    private List<Paragraph> _paragraphs = [];
    private readonly List<Figure> _figures = [];
    private readonly List<string> _footNotes = [];
    private bool _isNewParagraph = true;
    private bool _paragraphProcessingComplete;
    private bool? _verseEndsWithTwoSpaces;

    public void AddLine(string line)
    {
        // Foot note line
        var footNoteMatch = Regex.Match(line, @"^\[\^[^\]]+\]:\s*(.*)$");
        if (footNoteMatch.Success)
        {
            _footNotes.Add(footNoteMatch.Groups[1].Value);
            CompleteParagraphProcessing();
            return;
        }

        // Figure shortcode line
        if (line.StartsWith($"{MetadataConstants.HUGO_SHORTCODE_START} figure ", StringComparison.Ordinal))
        {
            _figures.Add(ParseFigure(line));
            CompleteParagraphProcessing();
            return;
        }

        if (line.StartsWith(MetadataConstants.CALLOUT_START)
            || line.StartsWith(MetadataConstants.FM_SNIPPET_START)
            || line.StartsWith(MetadataConstants.MARKDOWN_IMAGE_START)
            || line.StartsWith(MetadataConstants.HUGO_SHORTCODE_START))
        {
            CompleteParagraphProcessing();
            return;
        }

        if (_paragraphProcessingComplete)
            return;

        if (_verseEndsWithTwoSpaces is null && !string.IsNullOrWhiteSpace(line))
            _verseEndsWithTwoSpaces = line.EndsWith("  ", StringComparison.Ordinal);
        
        if (_verseEndsWithTwoSpaces != true && line.Trim() == MetadataConstants.PARAGRAPH_BREAK_MARKER)
        {
            _isNewParagraph = true;
            return;
        }

        if (_verseEndsWithTwoSpaces == true && string.IsNullOrWhiteSpace(line))
        {
            _isNewParagraph = true;
            return;
        }

        if (_isNewParagraph)
        {
            var paragraph = new Paragraph { Verses = [] };
            _paragraphs.Add(paragraph);
            _isNewParagraph = false;
        }

        if (!string.IsNullOrWhiteSpace(line))
        {
            var verse = _verseEndsWithTwoSpaces == true ? line.TrimEnd() : line;
            _paragraphs.Last().Verses.Add(verse);
        }
    }

    private static Figure ParseFigure(string line)
    {
        var attributes = Regex.Matches(line, @"(?<name>[A-Za-z][A-Za-z0-9_-]*)=""(?<value>[^""]*)""")
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value,
                StringComparer.Ordinal);

        if (!attributes.TryGetValue("src", out var filePath)
            || !attributes.TryGetValue("title", out var title))
        {
            throw new FormatException($"Malformed figure shortcode: {line}");
        }

        attributes.TryGetValue("caption", out var caption);
        return new Figure { FilePath = filePath, Title = title, Caption = caption };
    }

    private void CompleteParagraphProcessing() =>
        _paragraphProcessingComplete = true;

    public List<Paragraph> Paragraphs => _paragraphs;

    public List<Figure> Figures => _figures;

    public List<string> FootNotes => _footNotes;
}
