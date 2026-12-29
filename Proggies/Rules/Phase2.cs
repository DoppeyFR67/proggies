using System.Numerics;

namespace Proggies;

/// <summary>The Omega Protocol, phase 2: Omega-M and Omega-F.</summary>
public sealed partial class PullAnalyzer
{
    internal static readonly Dictionary<string, string> Phase2Labels = new()
    {
        ["glitch"] = "P2 symbol tether at the wrong distance", ["glitch-pair"] = "P2 symbol tether, both off", ["spread-close"] = "too close for a spread",
    };

    private const uint SynergyCast = 31550, Flames = 31535, Spotlight = 31536, EyeLaser = 31521;
    private const ushort SymbolTether = 222;

    /// <summary>
    /// Party Synergy ties everybody to the player with the same symbol. Mid wants 20 to 26 yalms between the two, far more than 35.
    /// It counts twice: when the fire spread lands and when the stacks land. A pair at the wrong distance takes about ten times the damage.
    /// </summary>
    private void Phase2()
    {
        explains[Flames] = ["glitch", "spread"];
        explains[Spotlight] = ["glitch"];
        nobodysFault.UnionWith(["glitch-pair", "spread-close"]);
        var fires = pull.Effects.Where(e => e.Action == Flames).OrderBy(e => e.T).ToList();
        if (fires.Count == 0) return;
        var pairs = SymbolPairs(fires[0].T);
        if (pairs.Count == 0) return;
        var from = pull.Casts.Where(c => c.Action == SynergyCast).Select(c => (double?)c.T).Min() ?? fires[0].T - 20;
        stages.Add((from, from + 36, "P2 SYMBOLS"));
        var apart = pairs.Where(p => fires[0].Positions.ContainsKey(p.A) && fires[0].Positions.ContainsKey(p.B)).Select(p => Vector2.Distance(fires[0].Positions[p.A], fires[0].Positions[p.B])).Order().ToList();
        var far = pull.FarGlitch ?? (apart.Count > 0 && apart[apart.Count / 2] > 31);
        SymbolTethers(fires, pairs, far, false);
        foreach (var e in fires.Where(e => e.Hits.Length > 1))
            Add(e.T, Sureness.Likely, [.. e.Hits.Select(h => h.Id)], "spread-close", $"{Names(e.Hits.Select(h => h.Id))} stood too close together for the fire spread", $"{Nicks(e.Hits.Select(h => h.Id))} too close for the fire spread", "keep 7y to everybody, one row per symbol");
        var stacks = pull.Effects.Where(e => e.Action == Spotlight && e.T > fires[0].T && e.T < fires[0].T + 16).OrderBy(e => e.T).ToList();
        if (stacks.Count > 0) SymbolTethers(stacks, pairs, far, true);
    }

    private List<(uint A, uint B)> SymbolPairs(double at)
    {
        var track = pull.Track.LastOrDefault(t => t.T <= at + 0.3 && t.T > at - 2 && t.Tethers?.Any(x => x.Id == SymbolTether) == true);
        return track?.Tethers!.Where(x => x.Id == SymbolTether && players.ContainsKey(x.From) && players.ContainsKey(x.To))
            .Select(x => (Math.Min(x.From, x.To), Math.Max(x.From, x.To))).Distinct().ToList() ?? [];
    }

    private void SymbolTethers(List<PullEffect> hits, List<(uint A, uint B)> pairs, bool far, bool stack)
    {
        const float min = 20, max = 26, farMin = 35;
        var (t, at) = (hits[0].T, hits[0].Positions);
        var when = stack ? "stacks" : "fire spread";
        // Spots of the strat, as distance from the middle; for mid at the spread from the line between the middle and the eye.
        var goal = far ? 18.5f : stack ? 16.5f : 11.5f;
        var eye = pull.Casts.Where(c => c.Action == EyeLaser && c.At != null && Math.Abs(c.T - t) < 5).Select(c => c.At).FirstOrDefault()
            ?? pull.Effects.Where(e => e.Action == EyeLaser && Math.Abs(e.T - t) < 5).Select(e => (Vector2?)e.Source).FirstOrDefault();
        foreach (var (a, b) in pairs)
        {
            if (!Alive(a, t) || !Alive(b, t) || !at.TryGetValue(a, out var pa) || !at.TryGetValue(b, out var pb)) continue;
            var distance = Vector2.Distance(pa, pb);
            var off = far ? farMin - distance : distance < min ? min - distance : distance - max;
            var burned = hits.SelectMany(e => e.Hits).Any(h => (h.Id == a || h.Id == b) && h.Damage > 150_000);
            // Right on the edge the damage decides, because the place was read a moment after the hit.
            if (off <= (burned ? -0.5f : 0)) continue;
            var sure = burned || off > 1.5f ? Sureness.Sure : Sureness.Unsure;
            var needs = far ? "more than 35y" : "20 to 26y";
            var verdict = $"{(distance < 10 ? $"{distance:0.0}" : $"{distance:0}")}y apart at the {when}, {(far ? "far" : "mid")} needs {needs}";
            uint[] both = [a, b];
            void Both(string tip) => Add(t, sure, both, "glitch-pair", $"{Names(both)} were {verdict}: {tip}", $"{Nicks(both)} {distance:0}y apart, needs {needs}", tip);

            Func<Vector2, float> reach = p => Vector2.Distance(p, Center);
            if (stack)
            {
                if (distance < 10) { Both("you two stood in the same stack, one of you had to swap"); continue; }
            }
            else if (!far && eye is { } e)
            {
                var ahead = Vector2.Normalize(e - Center);
                var right = new Vector2(-ahead.Y, ahead.X);
                float Side(Vector2 p) => Vector2.Dot(p - Center, right);
                if (Side(pa) * Side(pb) > 0 && Math.Min(Math.Abs(Side(pa)), Math.Abs(Side(pb))) > 3) { Both("you two were on the same side of the eye line, one of you had to swap"); continue; }
                if (Math.Abs(Vector2.Dot(pa - pb, ahead)) > 5) { Both("stand level with each other, one row per symbol seen from the eye"); continue; }
                reach = p => Math.Abs(Side(p));
            }

            // Too close: whoever is further in than their spot. Too far: whoever is further out.
            var close = far || distance < min;
            var wrong = both.Select(id => (Id: id, By: close ? goal - reach(at[id]) : reach(at[id]) - goal)).Where(x => x.By > 1.5f).OrderByDescending(x => x.By).ToList();
            if (wrong.Count == 2 && wrong[0].By - wrong[1].By > 3) wrong.RemoveAt(1);
            if (wrong.Count == 0) { Both(stack && !far ? "the two stacks have to be a quarter turn apart" : "stand right across from each other"); continue; }
            var from = !stack && !far ? eye == null ? "the middle" : "the line between middle and eye" : "the middle";
            foreach (var (id, by) in wrong)
                Add(t, sure, [id], "glitch", $"{Who(id)} {Was(id)} {reach(at[id]):0}y from {from} and should have been about {goal:0}y, so the tether with {Who(id == a ? b : a)} was {verdict}",
                    $"{Own(id)} tether with {Nick(id == a ? b : a)} was {distance:0}y, needs {needs}", $"stand {by:0}y further {(close ? "out from" : "in towards")} {from}");
        }
    }
}
