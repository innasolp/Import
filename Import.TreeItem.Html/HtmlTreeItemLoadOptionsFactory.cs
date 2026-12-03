using System.Text.Json.Nodes;

namespace Import.TreeItem.Html;

public class HtmlTreeItemLoadOptionsFactory : JsonFactory<HtmlTreeItemLoadOptions>, IJsonFactory<ITreeItemLoadOptions>
{
    ITreeItemLoadOptions IJsonFactory<ITreeItemLoadOptions>.Create(JsonObject jsonObject)
    {
        return Create(jsonObject);
    }
}