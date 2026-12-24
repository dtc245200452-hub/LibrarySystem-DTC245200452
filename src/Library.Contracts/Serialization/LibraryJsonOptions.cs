using System.Text.Json;
using System.Text.Json.Serialization;

namespace Library.Contracts.Serialization;

public static class LibraryJsonOptions
{
    public static readonly JsonSerializerOptions Default = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };
}
