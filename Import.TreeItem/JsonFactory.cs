using System.Text.Json;
using System.Text.Json.Nodes;

namespace Import.TreeItem;

public class JsonFactory<T> : IJsonFactory<T>
{
    public T Create(JsonObject jsonObject)
    {
        return JsonSerializer.Deserialize<T>(jsonObject.ToString());
    }
}