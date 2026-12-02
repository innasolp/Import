using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Import.Catalog.Category.Service.Factory;

public class LoadStageSettings
{
    [JsonPropertyName("ItemOptions")]
    public required JsonObject ItemOptionsJson { get; set; }

    [JsonPropertyName("ItemOptionType")]
    public required string ItemOptionTypeName { get; set; }

    [JsonPropertyName("ItemLoaderType")]
    public required string ItemLoaderTypeName { get; set; }

    [JsonPropertyName("LoaderOptions")]
    public required JsonObject LoaderOptionsJson { get; set; }

    [JsonPropertyName("LoadData")]
    public required JsonObject LoadDataJson { get; set; }
}