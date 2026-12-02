using System.Text.Json.Nodes;

namespace Import.TreeItem;

public interface IJsonFactory<T>
{
    T Create(JsonObject jsonObject);
}