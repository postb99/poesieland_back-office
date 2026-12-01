using System.Text;
using System.Xml.Serialization;

namespace Toolbox.Domain;

public class Paragraph
{
    [XmlElement("vers")] public List<string> Verses { get; set; } = [];

    public string FileContent(bool isLastParagraph)
    {
        StringBuilder s = new();
        for (var i = 0; i < Verses.Count; i++)
        {
            s.Append(Verses[i]);
            s.Append(Environment.NewLine);
            if (i < Verses.Count - 1 || !isLastParagraph)
                s.Append(Environment.NewLine);
        }

        if (!isLastParagraph)
        {
            s.Append(" \\");
            s.Append(Environment.NewLine);
        }

        return s.ToString();
    }
}
