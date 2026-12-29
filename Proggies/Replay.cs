using System.Numerics;

namespace Proggies;

public sealed record MapPlayer(RaidPlayer Player, Vector2 At, bool Dead, float HitAgo, float? Hp, List<Vector2> Trail);
public sealed record MapTether(Vector2 From, Vector2 To);
public sealed record MapBoss(uint Id, Vector2 At, float Angle, byte Hp, bool Extra, float Y);
/// <summary>Something to animate. Who is 0 when nobody visible did it; then At and Angle say where it came from.</summary>
public sealed record Cue(double T, uint Who, uint Action, bool Cast, Vector2? At, float Angle);
/// <summary>Where somebody stood when an attack counted.</summary>
public sealed record Ghost(uint Who, Vector2 At, bool Hit, float Strength);
public sealed record Moment(double T, string Label, bool Death);

/// <summary>A pull as something to look at: where everybody was at any time, and what landed. Knows nothing about the running game.</summary>
public sealed class Replay(Pull pull)
{
    private const float Fade = 0.8f, TrailSeconds = 2f, Together = 0.1f;

    public Pull Pull { get; } = pull;
    /// <summary>Older recordings know positions only from the moments something hit, which is rougher.</summary>
    private readonly List<PullTrack> track = pull.Scene?.Track.Count > 1 ? pull.Scene.Track : pull.Track.Count > 1 ? pull.Track : pull.Effects.Where(e => e.Positions.Count > 0).OrderBy(e => e.T).Select(e => new PullTrack(e.T, e.Positions)).ToList();

    /// <summary>Everything only the full replay needs; null for older pulls.</summary>
    public PullScene? Scene { get; } = pull.Scene;
    /// <summary>The game's own tethers were recorded, so nobody has to draw lines.</summary>
    public bool RealTethers { get; } = pull.Scene?.Attached.Any(e => e.Path.StartsWith("vfx/channeling/")) == true;
    private readonly ILookup<(uint, uint), PullCast> casts = pull.Casts.ToLookup(c => (c.Who, c.Action));
    /// <summary>What was in the first slot of everybody, which holds standing, running and lying dead.</summary>
    private readonly Dictionary<uint, List<PullAnim>> poses = (pull.Scene?.Anims ?? []).Where(a => a.Slot == 0 && a.Id != 0).GroupBy(a => a.Who).ToDictionary(g => g.Key, g => g.ToList());

    public static bool Playable(Pull pull) => pull.Track.Count > 1 || pull.Effects.Count(e => e.Positions.Count > 0) > 1;
    public double End => Math.Max(Pull.Length, track.Count > 0 ? track[^1].T : 0);
    public double Begin => track.Count > 0 ? track[0].T : 0;

    /// <summary>A circle around everywhere anybody stood, for places whose arena is not known.</summary>
    public (Vector2 Center, float Radius) Area()
    {
        var all = track.SelectMany(t => t.At.Values).ToList();
        if (all.Count == 0) return (new(100, 100), 22);
        var (low, high) = (all.Aggregate(Vector2.Min), all.Aggregate(Vector2.Max));
        return ((low + high) / 2, Math.Max(high.X - low.X, high.Y - low.Y) / 2 + 4);
    }

    /// <summary>The two snapshots around a time, and how far between them it is.</summary>
    private (PullTrack From, PullTrack To, float Share) Around(double t)
    {
        var low = Math.Min(First(track, x => x.T, t), track.Count - 1);
        var (to, from) = (track[low], track[Math.Max(0, low - 1)]);
        return (from, to, to.T > from.T ? (float)Math.Clamp((t - from.T) / (to.T - from.T), 0, 1) : 1);
    }

    /// <summary>The first one at or after a time, in a list that is sorted by it.</summary>
    internal static int First<T>(List<T> list, Func<T, double> time, double t)
    {
        var (low, high) = (0, list.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (time(list[middle]) < t) low = middle + 1; else high = middle;
        }
        return low;
    }

    /// <summary>The recorded pose; null when it was not recorded.</summary>
    public ushort? Pose(uint id, double t) => poses.TryGetValue(id, out var list) && First(list, a => a.T, t + 1e-6) is var next and > 0 ? list[next - 1].Id : null;

    /// <summary>Animations that started after one time and up to another.</summary>
    public IEnumerable<PullAnim> Anims(double after, double until)
    {
        if (Scene is not { Anims: var all }) yield break;
        for (var i = First(all, a => a.T, after + 1e-6); i < all.Count && all[i].T <= until; i++) yield return all[i];
    }

    /// <summary>How high somebody was above the ground of the arena.</summary>
    public float Up(uint id, double t) => track.Count > 0 && Around(t).From.Up is { } up && up.TryGetValue(id, out var y) ? y - Pull.Height : 0;

    /// <summary>What somebody looked like at a time; bosses change.</summary>
    public PullLook? LookOf(uint id, double t) => Pull.Looks.LastOrDefault(l => l.Id == id && l.T <= t) ?? Pull.Looks.FirstOrDefault(l => l.Id == id);

    public Vector2? Where(uint id, double t)
    {
        if (track.Count == 0) return null;
        var (from, to, share) = Around(t);
        if (!to.At.TryGetValue(id, out var b)) return from.At.TryGetValue(id, out var only) ? only : null;
        // A teleport or a raise is a jump, not a walk.
        return from.At.TryGetValue(id, out var a) ? Between(a, b, share) : b;
    }

    private static Vector2 Between(Vector2 a, Vector2 b, float share) => Vector2.Distance(a, b) < 12 ? Vector2.Lerp(a, b, share) : b;

    /// <summary>Turns the short way round.</summary>
    private static float Turned(float a, float b, float share) => a + MathF.IEEERemainder(b - a, MathF.Tau) * share;

    public float? Facing(uint id, double t)
    {
        if (track.Count == 0) return null;
        var (from, to, share) = Around(t);
        return from.Turn is { } a && to.Turn is { } b && a.TryGetValue(id, out var x) && b.TryGetValue(id, out var y) ? Turned(x, y, share) : null;
    }

    public bool Dead(uint id, double t) => Dead(Pull, id, t);

    internal static bool Dead(Pull pull, uint id, double t)
    {
        var died = pull.Deaths.Where(d => d.Id == id && d.T <= t).Select(d => d.T).DefaultIfEmpty(-1).Max();
        return died >= 0 && !pull.Raises.Any(r => r.Id == id && r.T > died && r.T <= t);
    }

    public List<MapPlayer> Players(double t)
    {
        var list = new List<MapPlayer>();
        foreach (var p in Pull.Players)
        {
            if (Where(p.Id, t) is not { } at) continue;
            var hit = Pull.Effects.Where(e => e.T <= t && e.T > t - Fade && e.Hits.Any(h => h.Id == p.Id && h.Damage > 0)).Select(e => (float)(t - e.T)).DefaultIfEmpty(float.MaxValue).Min();
            var hp = Around(t).From.Hp is { } all && all.TryGetValue(p.Id, out var share) ? share / 100f : (float?)null;
            var trail = track.Skip(First(track, x => x.T, t - TrailSeconds)).TakeWhile(x => x.T <= t).Where(x => x.At.ContainsKey(p.Id)).Select(x => x.At[p.Id]).Append(at).ToList();
            list.Add(new(p, at, Dead(p.Id, t), hit, hp, trail));
        }
        return list;
    }

    public List<MapBoss> Foes(double t)
    {
        if (track.Count == 0) return [];
        var (from, to, share) = Around(t);
        return (from.Foes ?? []).Select(f => to.Foes?.GetValueOrDefault(f.Key) is { } next
            ? new MapBoss(f.Key, Between(new(f.Value.X, f.Value.Z), new(next.X, next.Z), share), Turned(f.Value.Turn, next.Turn, share), f.Value.Hp, f.Value.Extra, f.Value.Y + (next.Y - f.Value.Y) * share)
            : new MapBoss(f.Key, new(f.Value.X, f.Value.Z), f.Value.Turn, f.Value.Hp, f.Value.Extra, f.Value.Y)).ToList();
    }

    public List<MapTether> Tethers(double t)
    {
        if (track.Count == 0) return [];
        var now = Around(t).From;
        Vector2? End(uint id) => Where(id, t) ?? (now.Foes?.GetValueOrDefault(id) is { } f ? new(f.X, f.Z) : null);
        return (now.Tethers ?? []).Select(x => (From: End(x.From), To: End(x.To))).Where(x => x.From != null && x.To != null).Select(x => new MapTether(x.From!.Value, x.To!.Value)).ToList();
    }

    /// <summary>Everybody's place at the moment the last attack counted, and whether it got them.</summary>
    public List<Ghost> Ghosts(double t, Func<uint, AttackShape?> look, double hold = Fade)
    {
        var recent = Pull.Effects.Where(e => e.T <= t && e.T > t - hold && look(e.Action) != null).ToList();
        if (recent.Count == 0) return [];
        var last = recent.Max(e => e.T);
        var now = recent.Where(e => e.T > last - Together).ToList(); // several at once belong together
        var hit = now.SelectMany(e => e.Hits).Where(h => h.Damage > 0).Select(h => h.Id).ToHashSet();
        return now[^1].Positions.Where(p => !Dead(p.Key, now[0].T - 0.05)).Select(p => new Ghost(p.Key, p.Value, hit.Contains(p.Key), 1 - (float)((t - last) / hold))).ToList();
    }

    public List<MapShape> Shapes(double t, Func<uint, AttackShape?> look, double hold = Fade)
    {
        var shapes = new List<MapShape>();
        foreach (var e in Pull.Effects)
        {
            if (e.T < t - hold || look(e.Action) is not { } s) continue;
            var cast = casts[(e.Caster, e.Action)].LastOrDefault(c => c.T <= e.T && c.T + c.Length > e.T - 2);
            if ((cast?.T ?? e.T - s.Warn) > t) continue;
            if (s.Ground && e.Place == null) continue; // older recordings do not say where
            var landed = e.T <= t;
            var onPlayer = s.Kind == ShapeKind.Circle && e.MainTarget != 0 && e.Positions.ContainsKey(e.MainTarget);
            // Without a warning phase the place is known only once it lands.
            var at = e.Place ?? (onPlayer ? (landed ? e.Positions[e.MainTarget] : Where(e.MainTarget, t) ?? e.Positions[e.MainTarget]) : cast?.At ?? e.Source);
            if ((e.Angle == null && cast != null ? cast.Angle : Angle(e, s.Kind)) is not { } angle) continue;
            var range = s.Range + (s.Reach ? e.Radius : 0);
            if (s.Charge)
            {
                if ((e.Place ?? (e.Positions.TryGetValue(e.MainTarget, out var goal) ? goal : cast?.Place)) is not { } to) continue;
                at = cast?.At ?? e.Source;
                (range, angle) = (Vector2.Distance(at, to), MathF.Atan2(to.X - at.X, to.Y - at.Y));
            }
            shapes.Add(new(s.Kind, at, range, s.Width, s.Fan, angle, landed, landed ? 1 - (float)((t - e.T) / hold) : 1, s.Inner, s.Exact));
        }
        return shapes;
    }

    /// <summary>Every cast and action in order. Attacks by unseen actors come from the hits, which know the place.</summary>
    public List<Cue> Cues()
    {
        var known = Pull.Players.Select(p => p.Id).Concat(Pull.Looks.Select(l => l.Id)).ToHashSet();
        var acts = Pull.Acts.Where(a => known.Contains(a.Who)).ToList();
        var seen = acts.ToLookup(a => a.Action);
        return Pull.Casts.Where(c => known.Contains(c.Who)).Select(c => new Cue(c.T, c.Who, c.Action, true, null, 0))
            .Concat(acts.Select(a => new Cue(a.T, a.Who, a.Action, false, null, 0)))
            .Concat(Pull.Effects.Where(e => !seen[e.Action].Any(a => Math.Abs(a.T - e.T) < 0.05)).Select(e => new Cue(e.T, 0, e.Action, false, e.Place ?? e.Source, Angle(e, ShapeKind.Line) ?? 0)))
            .OrderBy(c => c.T).ToList();
    }

    /// <summary>Damage that just landed on somebody.</summary>
    public List<(uint Who, int Amount, float Ago)> Damage(double t, double seconds = 1.2) =>
        Pull.Effects.Where(e => e.T <= t && e.T > t - seconds).SelectMany(e => e.Hits.Where(h => h.Damage > 0).Select(h => (h.Id, h.Damage, (float)(t - e.T))))
            .Concat(Pull.Acts.Where(a => a.Amount > 0 && a.T <= t && a.T > t - seconds && Pull.Players.Any(p => p.Id == a.Who)).Select(a => (a.Target, a.Amount, (float)(t - a.T)))).ToList();

    /// <summary>Older recordings have no direction; then it points at whoever was hit.</summary>
    private static float? Angle(PullEffect e, ShapeKind kind)
    {
        if (kind is ShapeKind.Circle or ShapeKind.Donut) return 0;
        if (e.Angle is { } known) return known;
        var hit = e.Hits.Where(h => e.Positions.ContainsKey(h.Id)).Select(h => e.Positions[h.Id]).ToList();
        if (hit.Count == 0) return null;
        var to = new Vector2(hit.Average(p => p.X), hit.Average(p => p.Y)) - e.Source;
        return MathF.Atan2(to.X, to.Y);
    }

    /// <summary>What to jump to: the mistakes, then everybody's death.</summary>
    public List<Moment> Moments(WipeReport report) =>
        report.Mistakes.Where(m => m.Sure != Sureness.Unsure).Select(m => new Moment(m.T, m.Brief, false))
            .Concat(Pull.Deaths.Select(d => new Moment(d.T, Pull.Players.FirstOrDefault(p => p.Id == d.Id) is not { } p ? "?" : d.Id == Pull.Me ? "You" : p.Name.Split(' ')[0], true)))
            .OrderBy(m => m.T).ToList();

    /// <summary>Hits of the last seconds in words, newest first.</summary>
    public List<string> Log(double t, double seconds = 6)
    {
        string Name(uint id) => id == Pull.Me ? "you" : Pull.Players.FirstOrDefault(p => p.Id == id)?.Name.Split(' ')[0] ?? "?";
        return Pull.Effects.Where(e => e.T <= t && e.T > t - seconds).SelectMany(e => e.Hits.Where(h => h.Damage > 0).Select(h => (e.T, Text: $"{e.Name} hit {Name(h.Id)} for {h.Damage:N0}")))
            .Concat(Pull.Deaths.Where(d => d.T <= t && d.T > t - seconds).Select(d => (d.T, Text: $"{(d.Id == Pull.Me ? "YOU" : Name(d.Id))} died")))
            .OrderByDescending(x => x.T).Select(x => x.Text).ToList();
    }
}
