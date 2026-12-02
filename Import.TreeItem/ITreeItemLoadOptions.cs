namespace Import.TreeItem;

public interface ITreeItemLoadOptions
{
    public Dictionary<string, PropertyPath> PropertyPaths { get; set; }

    public string[] FirstNodePath { get; set; }
}