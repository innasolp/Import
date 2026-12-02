namespace Import.TreeItem;

public interface ITreeItemLoaderFactory<TTreeItem>
    where TTreeItem : ITreeItem
{
    ITreeItemLoader<TTreeItem> CreateTreeItemLoader();
}