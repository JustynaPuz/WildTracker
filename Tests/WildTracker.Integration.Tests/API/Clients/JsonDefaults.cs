using System.Text.Json;
using System.Text.Json.Serialization;

namespace WildTracker.Integration.Tests.API.Clients;

/// <summary>Same wire format as the API: camelCase + enums as strings.</summary>
public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
