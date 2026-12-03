namespace Import.Catalog.Category.Service;

public class CategoryStageOption<TLoadOptions>
{
    public string UrlFormat { get; set; }

    public bool IsTreeItem { get; set; } = false;

    public TLoadOptions? LoadOptions { get; set; }
}