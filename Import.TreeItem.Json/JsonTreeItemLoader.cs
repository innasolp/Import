using System.Collections.Concurrent;
using System.Text.Json;

namespace Import.TreeItem.Json;

public sealed class JsonTreeItemLoader<TTreeItem> () : ITreeItemLoader<TTreeItem>
    where TTreeItem : TreeItem, new()
{
    public static async Task<IEnumerable<TTreeItem>> LoadElementAsync(TTreeItem? parent, Stream stream, JsonTreeItemLoadOptions treeItemLoadOptions,
     CancellationToken cancellationToken = default)
    {
        var jsonDocument = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        var elementHelper = new JsonElementHelper();
        var categories = new ConcurrentBag<TTreeItem>();
        await TreeItem.LoadAllChildrenAsync(parent, categories, jsonDocument.RootElement,
                treeItemLoadOptions.FirstNodePath,
                treeItemLoadOptions.PropertyPaths,
                elementHelper,
                cancellationToken);

        return categories;
    }

    Task<IEnumerable<TTreeItem>> ITreeItemLoader<TTreeItem>.LoadAsync(TTreeItem? parent, 
    Stream stream, 
    ITreeItemLoadOptions treeItemLoadOptions, 
    CancellationToken cancellationToken)
    {
        if(treeItemLoadOptions is not JsonTreeItemLoadOptions jsonTreeItemLoadOptions)
           throw new ArgumentException($"tree item load options must be of type {typeof(JsonTreeItemLoadOptions).Name}.");

        return LoadElementAsync(parent, stream, jsonTreeItemLoadOptions, cancellationToken);
    }
}