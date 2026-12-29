using System.Text.Json;

namespace Proggies;

/// <summary>Pulls as JSON, so they survive a reload and can be replayed in the tests.</summary>
public static class PullFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true, // Vector2 only has fields
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals, // one broken number must not cost the whole pull
    };

    public static string Write(Pull pull) => JsonSerializer.Serialize(pull, Options);
    public static Pull Read(string json) => JsonSerializer.Deserialize<Pull>(json, Options) ?? throw new JsonException("not a pull");
}
