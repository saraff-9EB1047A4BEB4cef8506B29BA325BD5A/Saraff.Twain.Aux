using System.Text.Json;
using System.Text.Json.Serialization;

namespace Saraff.Twain.Aux.Contracts;

public static class JsonDefaults
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true
        };

        options.Converters.Add(new AuxFeaturesJsonConverter());
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
