namespace Import.TreeItem.Json;

public class JsonTreeItemLoaderFactory<TTreeItem> : ITreeItemLoaderFactory<TTreeItem>
    where TTreeItem : TreeItem, new()
{
    ITreeItemLoader<TTreeItem> ITreeItemLoaderFactory<TTreeItem>.CreateTreeItemLoader()
    {
        return CreateJsonTreeItemLoader();
    }

    public static JsonTreeItemLoader<TTreeItem> CreateJsonTreeItemLoader()
    {
        return new JsonTreeItemLoader<TTreeItem>();
    }
}