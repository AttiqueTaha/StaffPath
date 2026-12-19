using System.Text.Json;
using System.Text.Json.Serialization;

namespace TalentMatch.Application;

// One JSON format for the API, the AI's answers and stored data: camelCase, with enums as text.
public static class AppJson
{
    public static readonly JsonSerializerOptions Options = Configure(new(JsonSerializerDefaults.Web));

    public static JsonSerializerOptions Configure(JsonSerializerOptions options)
    {
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
