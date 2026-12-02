using System.Text.Json.Nodes;

namespace Import.TreeItem.Json;

public class JsonTreeItemLoadOptionsFactory : JsonFactory<JsonTreeItemLoadOptions>, IJsonFactory<ITreeItemLoadOptions>
{
    ITreeItemLoadOptions IJsonFactory<ITreeItemLoadOptions>.Create(JsonObject jsonObject)
    {
        return Create(jsonObject);
    }
}