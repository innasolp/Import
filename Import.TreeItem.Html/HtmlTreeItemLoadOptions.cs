using Import.Html;

namespace Import.TreeItem.Html;

public class HtmlTreeItemLoadOptions : ITreeItemLoadOptions
{
    public HtmlSearchOptions HtmlSearchOptions { get; set; }

    public Dictionary<string, PropertyPath> PropertyPaths { get; set; }

    public string[] FirstNodePath { get; set; }
}
