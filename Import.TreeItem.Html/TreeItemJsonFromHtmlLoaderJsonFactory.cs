using System.Text.Json;
using System.Text.Json.Nodes;
using Import.Html.Factory;

namespace Import.TreeItem.Html;

public class TreeItemJsonFromHtmlLoaderJsonFactory<TTreeItem>() : IJsonFactory<ITreeItemLoader<TTreeItem>>
    where TTreeItem : TreeItem, new()
{
    ITreeItemLoader<TTreeItem> IJsonFactory<ITreeItemLoader<TTreeItem>>.Create(JsonObject jsonObject)
    {
        return CreateTreeItemLoader(jsonObject);
    }

    public TreeItemJsonFromHtmlLoader<TTreeItem> CreateTreeItemLoader(JsonObject jsonObject)
    {
        var htmlSearchFactoryOptions = JsonSerializer.Deserialize<HtmlSearchFactoryOptions>(jsonObject.ToJsonString())
            ?? throw new ArgumentException($"Failed to deserialize {nameof(HtmlSearchFactoryOptions)} from JsonObject");
        
        var htmlSearcher = HtmlSearchFactory.CreateSearcher(htmlSearchFactoryOptions.SearchMatchType,
            htmlSearchFactoryOptions.SearchElementType);

        return new TreeItemJsonFromHtmlLoader<TTreeItem>(htmlSearcher);
    }
}