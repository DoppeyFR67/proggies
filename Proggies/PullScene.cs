using System.IO.Compression;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Proggies;

/// <summary>An arena model or an effect, and from when to when it was there. On is the actor it is attached to.</summary>
public sealed record PullProp(string Path, Vector3 At, Quaternion Turn, Vector3 Size, double From, double To, uint On = 0, int Caster = 0, int Target = 0);
/// <summary>A model or effect that went somewhere else. Prop is its place in the list.</summary>
public sealed record PullMove(double T, int Prop, Vector3 At, Quaternion Turn);
/// <summary>An effect between two characters, or on one when both are the same. At is where the target stood. The rest are the game's own numbers.</summary>
public sealed record PullAttached(double From, double To, string Path, uint Caster, uint Target, Vector3 At, float Size, byte A, ushort B, byte C);
/// <summary>Effects have switches that the fight turns on, for example to fade out.</summary>
public sealed record PullTrigger(double T, int Prop, uint Bits);
/// <summary>An animation that started in one of the slots of an actor; 0 when the slot became empty.</summary>
public sealed record PullAnim(double T, uint Who, byte Slot, ushort Id);
public sealed record PullLight(Vector3 At, Quaternion Turn, Vector3 Size, int Shape, int Flags, Vector3 Color, float Intensity, int Falloff, Vector2 Skew,
    float FalloffFactor, float Spot, float Angular, float Range, float ShadowRange, float Near, float Far, double From, double To)
{
    /// <summary>Sun and moon belong to the sky, and broken numbers must never reach the graphics card.</summary>
    [JsonIgnore] public bool Usable => Shape > 1 && Range > 0 && float.IsFinite(Range + Intensity + Color.X + Color.Y + Color.Z + At.X + At.Y + At.Z + Size.X + Size.Y + Size.Z + FalloffFactor + Spot + Angular + ShadowRange + Near + Far + Skew.X + Skew.Y + Turn.LengthSquared());
}
/// <summary>Sky, fog and ambient light as the game keeps them in memory, so only good for the same game version.</summary>
public sealed record PullEnv(double T, byte[] State, byte Weather, float Time);

/// <summary>What only the full replay needs. Kept in a file of its own, because it is big and rarely read.</summary>
public sealed class PullScene
{
    private static readonly JsonSerializerOptions Options = new() { IncludeFields = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    public string Game { get; init; } = "";
    public List<PullTrack> Track { get; init; } = [];
    public List<PullProp> Models { get; init; } = [];
    public List<PullProp> Effects { get; init; } = [];
    public List<PullAttached> Attached { get; init; } = [];
    public List<PullMove> ModelMoves { get; init; } = [];
    public List<PullMove> EffectMoves { get; init; } = [];
    public List<PullTrigger> Triggers { get; init; } = [];
    public List<PullAnim> Anims { get; init; } = [];
    public List<PullLight> Lights { get; init; } = [];
    public List<PullEnv> Env { get; init; } = [];

    public void Write(string path)
    {
        using var zip = new GZipStream(File.Create(path), CompressionLevel.Fastest);
        JsonSerializer.Serialize(zip, this, Options);
    }

    public static PullScene Read(string path)
    {
        using var zip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        return JsonSerializer.Deserialize<PullScene>(zip, Options) ?? throw new JsonException("not a scene");
    }
}
