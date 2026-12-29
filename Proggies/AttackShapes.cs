using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Proggies;

public enum ShapeKind { Circle, Cone, Line, Donut, Cross }

/// <summary>
/// How an attack looks from above. Fan is the full angle of a cone, Inner the safe middle of a ring. Warn is how long it is visible before it hits.
/// Ground attacks have a place of their own. Reach means that the size of the caster is added. A charge goes from the caster to the target.
/// </summary>
public sealed record AttackShape(ShapeKind Kind, float Range, float Width = 0, float Fan = 90, float Warn = 0, bool Ground = false, float Inner = 0, bool Reach = false, bool Charge = false, bool Exact = true);

/// <summary>An attack on the map. Landed is false while it is only a warning; Strength fades from 1 to 0.</summary>
public sealed record MapShape(ShapeKind Kind, Vector2 At, float Range, float Width, float Fan, float Angle, bool Landed, float Strength, float Inner = 0, bool Exact = true)
{
    private const int Steps = 96;

    private Vector2 Toward(float angle, float range) => At + new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * range;
    private Vector2[] Arc(float from, float to, float range) => Enumerable.Range(0, Steps + 1).Select(i => Toward(from + (to - from) * i / Steps, range)).ToArray();
    private Vector2[] Bar(float angle, float back)
    {
        var beside = new Vector2(MathF.Cos(angle), -MathF.Sin(angle)) * Width / 2;
        var (near, far) = (Toward(angle, -back), Toward(angle, Range));
        return [near + beside, far + beside, far - beside, near - beside];
    }

    public bool Inside(Vector2 p)
    {
        var v = p - At;
        var (ahead, aside) = (v.X * MathF.Sin(Angle) + v.Y * MathF.Cos(Angle), Math.Abs(v.X * MathF.Cos(Angle) - v.Y * MathF.Sin(Angle)));
        return Kind switch
        {
            ShapeKind.Circle => v.Length() <= Range,
            ShapeKind.Donut => v.Length() <= Range && v.Length() >= Inner,
            ShapeKind.Cone => v.Length() <= Range && ShapeBook.Off(v, Angle) <= Fan / 2,
            ShapeKind.Line => ahead >= 0 && ahead <= Range && aside <= Width / 2,
            _ => Math.Abs(ahead) <= Range && aside <= Width / 2 || aside <= Range && Math.Abs(ahead) <= Width / 2,
        };
    }

    /// <summary>Convex pieces to fill, and the lines around it.</summary>
    public (List<Vector2[]> Fill, List<Vector2[]> Edge) Outline()
    {
        switch (Kind)
        {
            case ShapeKind.Circle:
                var round = Arc(0, MathF.Tau, Range)[..^1];
                return ([round], [round]);
            case ShapeKind.Donut:
                var (outer, inner) = (Arc(0, MathF.Tau, Range), Arc(0, MathF.Tau, Inner));
                return (Enumerable.Range(0, Steps).Select(i => new[] { outer[i], outer[i + 1], inner[i + 1], inner[i] }).ToList(), [outer[..^1], inner[..^1]]);
            case ShapeKind.Cone:
                var half = Math.Min(Fan, 360) / 360 * MathF.PI;
                Vector2[] left = [At, .. Arc(Angle - half, Angle, Range)], right = [At, .. Arc(Angle, Angle + half, Range)];
                Vector2[] whole = [.. left, .. right[2..]];
                return (Fan > 180 ? [left, right] : [whole], [whole]);
            case ShapeKind.Line:
                var bar = Bar(Angle, 0);
                return ([bar], [bar]);
            default:
                var (one, two) = (Bar(Angle, Range), Bar(Angle + MathF.PI / 2, Range));
                return ([one, two], [one, two]);
        }
    }
}

/// <summary>
/// The angle of a cone and the hole of a ring are not in the game's tables. In this order: the name of the ground marker, what BossMod knows,
/// a marker that was seen, an attack with the same name, and at last the angle that fits everybody who was hit and everybody who was not.
/// </summary>
public static partial class ShapeBook
{
    private sealed record Known(Dictionary<uint, float> Cones, Dictionary<uint, float> Rings);

    private static readonly float[] Fans = [10, 15, 20, 30, 45, 60, 90, 120, 150, 180, 210, 240, 270, 330];
    private const float Unknown = 90, Slack = 0.5f; // yalms a position may be off
    private static readonly Lazy<Known> Book = new(() =>
    {
        using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("shapes.json");
        return file == null ? new([], []) : JsonSerializer.Deserialize<Known>(file) ?? new([], []);
    });

    [GeneratedRegex(@"fan_?o?(\d{2,3})")] private static partial Regex FanName();
    [GeneratedRegex(@"(?:s[ir]+cle|sicle|don|dnt|donut)[a-z_]*?(\d{2})(\d{2})")] private static partial Regex RingName();

    /// <summary>The name of a ground marker holds its angle, for example gl_fan060_1bf.</summary>
    public static float? FanOf(string? marker) =>
        FanName().Match(marker ?? "") is { Success: true } m && float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) is >= 5 and <= 360 and var fan ? fan : null;

    /// <summary>gl_sircle_2010 is 20 wide with a hole of 10.</summary>
    public static float? HoleOf(string? marker, float range) =>
        RingName().Match(marker ?? "") is { Success: true } m && float.Parse(m.Groups[1].Value) == range && float.Parse(m.Groups[2].Value) is var hole && hole < range ? hole : null;

    public static (float Fan, bool Sure) Fan(uint action, string? marker, string? seen, IEnumerable<string?> twins, Func<(float, bool)?> learn)
    {
        if (FanOf(marker) is { } named) return (named, true);
        if (Book.Value.Cones.TryGetValue(action, out var known)) return (known, true);
        if (FanOf(seen) is { } drawn) return (drawn, true);
        var same = twins.Select(FanOf).OfType<float>().Distinct().ToList();
        var fits = learn();
        if (same.Count == 1 && fits is not (_, true)) return (same[0], true);
        return fits ?? (Unknown, false);
    }

    public static (float Hole, bool Sure) Hole(uint action, string? marker, string? seen, float range) =>
        (HoleOf(marker, range) ?? (Book.Value.Rings.TryGetValue(action, out var known) ? known : HoleOf(seen, range))) is { } hole ? (hole, true) : (range / 2, false);

    /// <summary>How many degrees a direction is away from where the attack points.</summary>
    internal static float Off(Vector2 v, float angle) => Math.Abs(MathF.IEEERemainder(MathF.Atan2(v.X, v.Y) - angle, MathF.Tau)) * 180 / MathF.PI;

    /// <summary>The usual angle that contradicts the fewest hits and misses. Sure only when no other angle fits as well.</summary>
    public static (float Fan, bool Sure)? Learn(uint action, IEnumerable<Pull> pulls)
    {
        var (hits, misses) = (new List<(float Off, float Far)>(), new List<(float Off, float Far)>());
        foreach (var pull in pulls)
            foreach (var e in pull.Effects.Where(e => e.Action == action && e.Angle != null))
                foreach (var (who, at) in e.Positions)
                {
                    var v = at - e.Source;
                    if (v.Length() < 2 || Replay.Dead(pull, who, e.T)) continue; // too close to tell
                    (e.Hits.Any(h => h.Id == who) ? hits : misses).Add((Off(v, e.Angle!.Value), v.Length()));
                }
        if (hits.Count == 0) return null;
        // How far somebody would have to step to be on the other side, so that small errors in a position do not count.
        static float Step(float off, float half, float far) => far * MathF.Sin(Math.Min(Math.Abs(off - half), 90) * MathF.PI / 180);
        int Wrong(float fan) => hits.Count(h => h.Off > fan / 2 && Step(h.Off, fan / 2, h.Far) > Slack) + misses.Count(m => m.Off < fan / 2 && Step(m.Off, fan / 2, m.Far) > Slack);
        var least = Fans.Min(Wrong);
        var best = Fans.Where(f => Wrong(f) == least).ToList();
        return (best[best.Count / 2], best.Count == 1 && least * 10 <= hits.Count + misses.Count);
    }
}
