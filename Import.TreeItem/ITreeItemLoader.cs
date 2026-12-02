namespace Import.TreeItem;

public interface ITreeItemLoader<TTreeItem>
    where TTreeItem : ITreeItem
{
    Task<IEnumerable<TTreeItem>> LoadAsync(TTreeItem? parent, Stream stream, ITreeItemLoadOptions treeItemLoadOptions,
         CancellationToken cancellationToken = default);
}