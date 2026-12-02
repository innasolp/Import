using Import.Html;
using System.Collections.Concurrent;
using System.Text.Json;

namespace Import.TreeItem.Html;

public sealed class TreeItemJsonFromHtmlLoader<TTreeItem>(IHtmlSearcher htmlSearcher)
    : ITreeItemLoader<TTreeItem>
    where TTreeItem : TreeItem, new()
{
    public IHtmlSearcher HtmlSearcher { get; } = htmlSearcher;

    async Task<IEnumerable<TTreeItem>> ITreeItemLoader<TTreeItem>.LoadAsync(TTreeItem? parent, 
    Stream stream, 
    ITreeItemLoadOptions treeItemLoadOptions, 
    CancellationToken cancellationToken)
    {
        if(treeItemLoadOptions is not HtmlTreeItemLoadOptions  htmlTreeItemLoadOptions) 
          throw new ArgumentException($"treeItemLoadOptions must be of type {typeof(HtmlTreeItemLoadOptions).Name} .");

        return await LoadRootElementAsync(parent, stream, htmlTreeItemLoadOptions, cancellationToken);
    }

    public async Task<IEnumerable<TTreeItem>> LoadRootElementAsync(TTreeItem? parent,
        Stream stream,
        HtmlTreeItemLoadOptions htmlTreeItemLoadOptions,     
     CancellationToken cancellationToken = default)
    {
        var values = await HtmlSearcher.GetValues(stream, htmlTreeItemLoadOptions.HtmlSearchOptions, 
        cancellationToken);
        if (values.Count == 0)
            return [];

        var rootElement = JsonDocument.Parse(values[0]).RootElement;

        var elementHelper = new JsonElementHelper();
        var treeItems = new ConcurrentBag<TTreeItem>();
        await TreeItem.LoadAllChildrenAsync(parent: parent,
        treeItems: treeItems,
        element: rootElement,
                nodePath: htmlTreeItemLoadOptions.FirstNodePath,
                propertyPaths: htmlTreeItemLoadOptions.PropertyPaths,
                elementHelper: elementHelper,
                cancellationToken: cancellationToken);

        return treeItems;
    }
}