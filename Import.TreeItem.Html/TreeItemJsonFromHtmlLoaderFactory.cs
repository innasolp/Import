using Import.Html.Factory;

namespace Import.TreeItem.Html;

public class TreeItemJsonFromHtmlLoaderFactory<TTreeItem>(HtmlSearchFactoryOptions htmlSearchFactoryOptions) : ITreeItemLoaderFactory<TTreeItem>
    where TTreeItem : TreeItem, new()
{
    ITreeItemLoader<TTreeItem> ITreeItemLoaderFactory<TTreeItem>.CreateTreeItemLoader()
    {
        return CreateTreeItemLoader();
    }

    public TreeItemJsonFromHtmlLoader<TTreeItem> CreateTreeItemLoader()
    {
        var htmlSearcher = HtmlSearchFactory.CreateSearcher(htmlSearchFactoryOptions.SearchMatchType,
            htmlSearchFactoryOptions.SearchElementType);

        return new TreeItemJsonFromHtmlLoader<TTreeItem>(htmlSearcher);
    }
}