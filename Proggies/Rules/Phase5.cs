using System.Numerics;

namespace Proggies;

/// <summary>
/// The Omega Protocol, phase 5: Delta, Sigma and Omega. Strat: LPDU (Blues to Beetle, Waymark Towers).
/// Nobody has recorded this phase yet. Everything here comes from the simulator, so a rule says nothing when something it expects is missing.
/// </summary>
public sealed partial class PullAnalyzer
{
    internal static readonly Dictionary<string, string> Phase5Labels = new()
    {
        ["p5-buster"] = "P5 Solar Ray, too close to a tank", ["p5-buster-swap"] = "P5 Solar Ray, no swap or invuln", ["p5-buster-tanks"] = "P5 Solar Ray, tanks too close", ["p5-buster-aggro"] = "P5 Solar Ray, no tank had aggro",
        ["p5-fist-swap"] = "P5 fists, did not swap", ["p5-fist-colour"] = "P5 fists, same colour together", ["p5-fist-apart"] = "P5 fists, partner too far away",
        ["p5-tether-late"] = "P5 tether not broken in time", ["p5-tether-early"] = "P5 tether broken too early",
        ["p5-shield-near"] = "P5 too close to Beyond Defense", ["p5-shield-bait"] = "P5 baited Beyond Defense with a green tether",
        ["p5-arm-side"] = "P5 arm baited on the wrong side", ["p5-arm-hit"] = "P5 hit by a turning arm", ["p5-arm-bait"] = "P5 arm not baited", ["p5-arm-line"] = "P5 in the line of an arm",
        ["p5-monitor-facing"] = "P5 monitor facing the wrong way", ["p5-monitor-near"] = "P5 too close for the monitors", ["p5-monitor-side"] = "P5 on the screen side with a world debuff",
        ["p5-swivel"] = "P5 hit by Swivel Cannon", ["p5-dodge"] = "P5 hit by a clone or a big cleave", ["p5-laser"] = "P5 hit by Rear Lasers",
        ["p5-world-missed"] = "P5 did not take a world jump", ["p5-world-wrong"] = "P5 world went to a bystander", ["p5-world-near"] = "P5 too close to a world",
        ["p5-glitch"] = "P5 symbol tether at the wrong distance", ["p5-glitch-pair"] = "P5 symbol tether, both off", ["p5-cone"] = "P5 two in one Wave Cannon",
        ["p5-tower"] = "P5 tower missed", ["p5-blaster"] = "P5 too close to a Blaster", ["p5-blaster-spot"] = "P5 Blaster not taken to the wall", ["p5-blaster-pair"] = "P5 Blasters too close together",
    };

    private const uint P5RunDelta = 31624, P5RunSigma = 32788, P5RunOmega = 32789;
    private const uint P5NearFirst = 31625, P5NearJump = 31626, P5DistantFirst = 33040, P5DistantJump = 33041;
    private const uint P5FistFine = 31482, P5FistAlone = 31483, P5BlueFist = 15709, P5YellowFist = 15710, P5TetherBreak = 31587, P5TetherTimeout = 32505;
    private const uint P5ShieldHit = 31528, P5PileStack = 31529, P5ArmFirst = 31600, P5ArmTurn = 31601, P5ArmPulse = 31602, P5SigmaCannon = 31604;
    private const uint P5MonitorHit = 31597, P5OmegaScreenRight = 31638, P5OmegaScreenLeft = 31639, P5BlasterHit = 32373;
    private const uint P5PlayerScreenRight = 3452, P5PlayerScreenLeft = 3453, P5MagicVuln = 2941, P5Dynamis = 3444;
    private static readonly HashSet<uint> P5SolarFirst = [33196, 33197], P5SolarSecond = [31489, 31490], P5Swivel = [31636, 31637], P5RearLaser = [31631, 31632];
    private static readonly HashSet<ushort> P5GreenTether = [200, 224], P5BlueTether = [201, 225];

    /// <summary>Clone attacks and cleaves of the dodges: what they are and how to live.</summary>
    private static readonly Dictionary<uint, (string Name, string Tip)> P5Dodges = new()
    {
        [31525] = ("Omega-M's shield ring", "get within 10y of the Omega-M with the shield"),
        [31526] = ("Omega-M's sword circle", "stay more than 10y away from the Omega-M with the sword"),
        [31531] = ("Omega-F's blades", "stand in the 8y wide lane in front of or behind her"),
        [31532] = ("Omega-F's blades", "stand in the 8y wide lane in front of or behind her"),
        [31533] = ("Omega-F's ice cross", "stay more than 5y off the lines in front of and beside her"),
        [31609] = ("Diffuse Wave Cannon", "stand where Final Omega's orbs are not, then a quarter turn on"),
    };

    // LPDU Waymark Towers, in 1/16 turns counterclockwise from the north of the tower pattern, for the waymarks A 4 D 3 C 2 B 1.
    private static readonly int[] P5StarTowers = [4, 10, 12, 6, 10, 0, 6, 0], P5SmileyTowers = [5, 11, 11, 5, 9, 15, 7, 1];
    private static readonly string[] P5Waymarks = ["A", "4", "D", "3", "C", "2", "B", "1"];
    private static readonly string[] P5Compass = ["north", "north-northwest", "northwest", "west-northwest", "west", "west-southwest", "southwest", "south-southwest",
        "south", "south-southeast", "southeast", "east-southeast", "east", "east-northeast", "northeast", "north-northeast"];

    private void Phase5()
    {
        void Explain(uint[] actions, params string[] kinds) { foreach (var a in actions) explains[a] = [.. explains.GetValueOrDefault(a, []), .. kinds]; }
        Explain([.. P5SolarFirst, .. P5SolarSecond], "p5-buster");
        Explain([P5FistAlone, P5FistFine], "p5-fist");
        Explain([P5TetherBreak, P5TetherTimeout], "p5-tether");
        Explain([P5ShieldHit, P5PileStack], "p5-shield");
        Explain([P5ArmFirst, P5ArmTurn], "p5-arm");
        Explain([P5ArmPulse], "p5-arm", "p5-glitch", "p5-world");
        Explain([P5MonitorHit], "p5-monitor");
        Explain([.. P5Swivel], "p5-swivel");
        Explain([.. P5RearLaser], "p5-laser");
        Explain([.. P5Dodges.Keys], "p5-dodge");
        Explain([P5NearFirst, P5NearJump, P5DistantFirst, P5DistantJump], "p5-world", "p5-arm-bait");
        Explain([P5SigmaCannon], "p5-glitch", "p5-cone", "p5-arm");
        Explain([P5BlasterHit], "p5-blaster");
        nobodysFault.UnionWith(["p5-buster-swap", "p5-buster-tanks", "p5-buster-aggro", "p5-blaster-pair", "p5-fist-colour", "p5-fist-apart", "p5-tether-late", "p5-tether-early", "p5-monitor-near", "p5-world-wrong", "p5-world-near", "p5-glitch-pair", "p5-cone"]);

        var (delta, sigma, omega) = (P5Began(P5RunDelta), P5Began(P5RunSigma), P5Began(P5RunOmega));
        var solar = pull.Effects.Where(e => P5SolarFirst.Contains(e.Action)).Select(e => (double?)e.T - 6).Min();
        if (new[] { solar, delta, sigma, omega }.Min() is { } start) stages.Add((start, start + 330, "P5"));
        P5SolarRays();
        if (delta is { } d) { stages.Add((d, d + 63, "P5 DELTA")); P5Delta(d); }
        if (sigma is { } s) { stages.Add((s, s + 68, "P5 SIGMA")); P5Sigma(s); }
        if (omega is { } o) { stages.Add((o, o + 61, "P5 OMEGA")); P5OmegaVersion(o); }
    }

    /// <summary>When a cast began, also when only its hit was recorded.</summary>
    private double? P5Began(uint action) => pull.Casts.Where(c => c.Action == action).Select(c => (double?)c.T).Min() ?? pull.Effects.Where(e => e.Action == action).Select(e => (double?)e.T - 5).Min();

    private List<PullEffect> P5Hits(double from, double to, params uint[] actions) => pull.Effects.Where(e => e.T >= from && e.T < to && actions.Contains(e.Action)).OrderBy(e => e.T).ToList();

    /// <summary>The player an attack was aimed at, 0 when unknown.</summary>
    private uint P5Aimed(PullEffect e) => players.ContainsKey(e.MainTarget) ? e.MainTarget : e.Hits.Length == 1 && players.ContainsKey(e.Hits[0].Id) ? e.Hits[0].Id : 0;

    private List<uint> P5Struck(PullEffect e) => e.Hits.Select(h => h.Id).Where(players.ContainsKey).Distinct().ToList();

    private bool P5Everybody(double t) => players.Count == 8 && players.Keys.All(p => Alive(p, t));

    /// <summary>Whether somebody had a debuff at a time. The time it had left when noted counts too, because the end can be noted late.</summary>
    private bool P5Has(uint who, uint status, double t, double margin = 0) => pull.Statuses.LastOrDefault(s => s.Who == who && s.Id == status && s.T <= t) is { Gone: false } s
        && (s.Seconds <= 0 || t + margin < s.T + s.Seconds);

    /// <summary>Tethers between two players with these ids, and when each pair was last seen.</summary>
    private Dictionary<(uint A, uint B), double> P5PlayerTethers(double from, double to, HashSet<ushort> ids)
    {
        var last = new Dictionary<(uint, uint), double>();
        foreach (var track in pull.Track.Where(t => t.T >= from && t.T <= to))
            foreach (var x in track.Tethers ?? [])
                if (ids.Contains(x.Id) && players.ContainsKey(x.From) && players.ContainsKey(x.To)) last[(Math.Min(x.From, x.To), Math.Max(x.From, x.To))] = track.T;
        return last;
    }

    private static float P5FromMiddle(Vector2 at) => Vector2.Distance(at, Center);

    /// <summary>A place seen from the middle, in 1/16 turns counterclockwise from north.</summary>
    private static float P5Sixteenth(Vector2 at) => (MathF.Atan2(Center.X - at.X, Center.Y - at.Y) / MathF.Tau * 16 + 16) % 16;

    /// <summary>Two hits on whoever has aggro. The second kills a tank with the vuln of the first, unless invulnerable.</summary>
    private void P5SolarRays()
    {
        foreach (var e in pull.Effects.Where(e => P5SolarFirst.Contains(e.Action) || P5SolarSecond.Contains(e.Action)))
        {
            var target = P5Aimed(e);
            if (target == 0) continue;
            if (Role(target) != 'T')
            {
                if (players.Keys.Any(p => Role(p) == 'T' && Alive(p, e.T)))
                    Add(e.T, Sureness.Sure, [], "p5-buster-aggro", $"Solar Ray went to {Who(target)}, no tank had aggro", $"Solar Ray on {Nick(target)}, no tank had aggro", "");
                continue;
            }
            var near = P5Struck(e).Where(p => p != target && Role(p) != 'T').ToList();
            // With half the party in it, it can just as well be the tank who stood in the wrong place.
            if (near.Count > 0) Add(e.T, near.Count > 2 ? Sureness.Unsure : Sureness.Likely, [.. near], "p5-buster", $"{Names(near)} stood within 5y of {Who(target)} at Solar Ray", $"{Nicks(near)} too close to {Own(target)} Solar Ray", "stay behind the boss, 5y away from both tanks");
            if (!P5SolarSecond.Contains(e.Action) || !pull.Deaths.Any(x => x.Id == target && x.T >= e.T - 0.1 && x.T < e.T + 2)) continue;
            var before = pull.Effects.LastOrDefault(f => P5SolarFirst.Contains(f.Action) && f.T < e.T && f.T > e.T - 5);
            if (before == null || !before.Hits.Any(h => h.Id == target)) continue;
            if (P5Aimed(before) is not 0 and var one && one != target)
            {
                Add(e.T, Sureness.Sure, [one, target], "p5-buster-tanks", $"{Who(target)} stood within 5y of {Who(one)} at the first Solar Ray and got the vuln too", $"{Nicks([one, target])} less than 5y apart at Solar Ray", "tanks: keep more than 5y between you, both hits have a radius of 5y");
                continue;
            }
            var tanks = players.Keys.Where(p => Role(p) == 'T' && Alive(p, before.T)).OrderBy(p => p == target ? 0 : 1).ToArray();
            Add(e.T, Sureness.Sure, tanks, "p5-buster-swap", $"{Who(target)} took both Solar Rays without invuln up", $"{Nick(target)} took both Solar Rays, no swap and no invuln", "Provoke during the first cast, or press invuln before it ends");
        }
    }

    private void P5Delta(double start)
    {
        var end = start + 66;
        var green = P5PlayerTethers(start, end, P5GreenTether);
        var blue = P5PlayerTethers(start, end, P5BlueTether);
        var greens = green.Keys.SelectMany(p => new[] { p.A, p.B }).ToHashSet();
        P5Fists(start, end, blue);
        P5Patches(start, end, green, blue);
        P5Shield(start, end, greens);
        P5SpinningArms(start, end);
        P5PlayerMonitor(start, end);
        foreach (var e in P5Hits(start, end, [.. P5Swivel]))
            if (P5Struck(e) is { Count: > 0 } hit)
                Add(e.T, Sureness.Sure, [.. hit], "p5-swivel", $"{Names(hit)} stood in the half that Swivel Cannon hit", $"Swivel Cannon hit {Nicks(hit)}", "look at the lights beside the beetle, that side gets hit");
        P5Worlds(start, end, (_, holders) => greens.Count == 4 ? players.Keys.Where(p => !greens.Contains(p) && !holders.Contains(p)).ToHashSet() : []);
    }

    /// <summary>Every fist lands where its player stood three seconds earlier and needs one of the other colour within 2 yalms.</summary>
    private void P5Fists(double start, double end, Dictionary<(uint A, uint B), double> blue)
    {
        const double cast = 3;
        const float reach = 2;
        var fists = P5Hits(start, end, P5FistFine, P5FistAlone);
        if (!fists.Any(e => e.Action == P5FistAlone) || Where(fists[0].T - cast) is not { } then) return;
        var landed = new List<(uint Who, Vector2 At, uint Colour, bool Alone, double T)>();
        foreach (var e in fists.Where(e => e.Place != null).DistinctBy(e => e.Caster))
        {
            var near = then.Where(p => players.ContainsKey(p.Key)).OrderBy(p => Vector2.Distance(p.Value, e.Place!.Value)).FirstOrDefault();
            if (near.Key != 0 && Vector2.Distance(near.Value, e.Place!.Value) < 1.5f)
                landed.Add((near.Key, e.Place.Value, pull.Looks.LastOrDefault(l => l.Id == e.Caster)?.Base ?? 0, e.Action == P5FistAlone, e.T));
        }
        // Two fists for one player means that the places do not tell whose is whose.
        if (landed.Count != 8 || landed.Select(f => f.Who).Distinct().Count() != 8 || landed.Any(f => f.Colour is not (P5BlueFist or P5YellowFist))) return;
        var said = new HashSet<uint>();
        foreach (var fist in landed.Where(f => f.Alone))
        {
            if (said.Contains(fist.Who)) continue;
            var others = landed.Where(f => f.Who != fist.Who).OrderBy(f => Vector2.Distance(f.At, fist.At)).ToList();
            var next = others[0];
            if (next.Colour == fist.Colour && Vector2.Distance(next.At, fist.At) < 3)
            {
                uint[] both = [fist.Who, next.Who];
                said.UnionWith(both);
                var name = fist.Colour == P5BlueFist ? "blue" : "yellow";
                // Of the blue tethers only the short pair is still connected when the fists lock on, and that one swaps.
                var tied = blue.Where(p => p.Value > fist.T - cast - 0.4).SelectMany(p => new[] { p.Key.A, p.Key.B }).Where(both.Contains).ToList();
                if (blue.Count == 2 && both.All(w => blue.Keys.Any(p => p.A == w || p.B == w)) && tied.Count == 1)
                    Add(fist.T, Sureness.Likely, [tied[0]], "p5-fist-swap", $"{Names(both)} both had a {name} fist; {Who(tied[0])} was in the short pair and should have swapped", $"{Nicks(both)} both {name} fists, {Nick(tied[0])} had to swap", "short blue pair: when the fist next to yours has your colour, you two swap sides");
                else
                    Add(fist.T, Sureness.Sure, both, "p5-fist-colour", $"{Names(both)} stood together with two {name} fists", $"{Nicks(both)} both {name} fists, a swap was missed", "same colour next to you: the short blue or inner green pair swaps sides");
                continue;
            }
            var match = others.First(f => f.Colour != fist.Colour);
            var apart = Vector2.Distance(match.At, fist.At);
            if (apart < reach) continue; // the places say it was fine, so something else happened
            said.UnionWith([fist.Who, match.Who]);
            Add(fist.T, Sureness.Sure, [fist.Who, match.Who], "p5-fist-apart", $"{Whose(fist.Who)} fist was {apart:0.0}y from the next one of the other colour, it needs less than {reach:0}y", $"{Nicks([fist.Who, match.Who])} {apart:0.0}y apart, fists need less than {reach:0}y", "stand on top of your fist partner until the fists lock on");
        }
    }

    private void P5Patches(double start, double end, Dictionary<(uint A, uint B), double> green, Dictionary<(uint A, uint B), double> blue)
    {
        var done = new HashSet<(uint, uint)>();
        foreach (var e in P5Hits(start, end, P5TetherBreak, P5TetherTimeout))
        {
            // The pair that was still connected right before, and not afterwards.
            var gone = green.Concat(blue).Where(p => p.Value > e.T - 0.6 && p.Value < e.T + 0.3).ToList();
            if (gone.Count != 1 || done.Contains(gone[0].Key)) continue;
            var (a, b) = gone[0].Key;
            var isGreen = green.ContainsKey(gone[0].Key);
            var colour = isGreen ? "green" : "blue";
            uint[] both = [a, b];
            if (!Alive(a, e.T) || !Alive(b, e.T)) continue;
            if (e.Action == P5TetherTimeout)
            {
                done.Add((a, b));
                Add(e.T, Sureness.Sure, both, "p5-tether-late", $"{Names(both)} did not break their {colour} tether in time", $"{Nicks(both)} never broke their {colour} tether", isGreen ? "walk together, closer than 9y, before it runs out" : "get more than 9y apart");
                continue;
            }
            // A break hits everybody. Whoever still has a vuln from the monitors or a world dies to it.
            var dead = pull.Deaths.Where(x => x.T >= e.T - 0.1 && x.T < e.T + 1.5).Select(x => x.Id).Where(p => P5Has(p, P5MagicVuln, e.T, 0.3) && e.Hits.Any(h => h.Id == p && h.Damage > 0)).ToList();
            if (dead.Count == 0) continue;
            done.Add((a, b));
            Add(e.T, Sureness.Likely, both, "p5-tether-early", $"{Names(both)} broke their tether while {Names(dead)} still had a magic vuln", $"{Nicks(both)} broke the tether too early, {Nicks(dead)} still had a vuln", "wait until the vulns are gone before you break the tether");
        }
    }

    private void P5Shield(double start, double end, HashSet<uint> greens)
    {
        if (P5Hits(start, end, P5ShieldHit).FirstOrDefault() is not { } e || P5Aimed(e) is not (not 0 and var target)) return;
        if (greens.Count == 4 && greens.Contains(target))
        {
            // With a short blue dead, somebody else had to be the second closest.
            if (P5Everybody(e.T)) Add(e.T, Sureness.Likely, [target], "p5-shield-bait", $"{Who(target)} had a green tether but was one of the two closest to the middle, so Beyond Defense went there", $"Beyond Defense on {Nick(target)}, who had a green tether", "bait your arm at the wall, the short blues bait the shield");
            return;
        }
        var near = P5Struck(e).Where(p => p != target).ToList();
        if (near.Count > 0) Add(e.T, Sureness.Likely, [.. near], "p5-shield-near", $"{Names(near)} stood within 5y of {Who(target)} at Beyond Defense", $"{Nicks(near)} too close to Beyond Defense on {Nick(target)}", "stay more than 5y away from the shield target");
    }

    /// <summary>
    /// Each arm aims at the closest player and then turns in the direction of its marker. Baited on the right side, it turns out of the arena.
    /// Otherwise it sweeps the middle, and that is on whoever baited it.
    /// </summary>
    private void P5SpinningArms(double start, double end)
    {
        static float Side(float a, float b) => MathF.IEEERemainder(b - a, MathF.Tau);
        static float Toward(Vector2 a, Vector2 b) => MathF.Atan2(b.X - a.X, b.Y - a.Y);
        foreach (var arm in P5Hits(start, end, P5ArmFirst, P5ArmTurn).Where(e => e.Angle != null && e.Caster != 0).GroupBy(e => e.Caster))
        {
            var shots = arm.ToList();
            var hit = shots.SelectMany(e => P5Struck(e).Where(p => Alive(p, e.T)).Select(p => (Who: p, e.T))).ToList();
            if (hit.Count == 0) continue;
            var victims = hit.Select(h => h.Who).Distinct().ToList();
            var (first, at) = (shots[0], shots[0].Source);
            var turn = shots.Count > 1 ? Side(first.Angle!.Value, shots[1].Angle!.Value) : 0;
            var aim = Side(Toward(at, Center), first.Angle!.Value); // how far off the middle the first laser went
            var aimedAt = pull.Casts.Where(c => c.Who == arm.Key && c.Action == P5ArmFirst).Select(c => (double?)c.T).FirstOrDefault() ?? first.T - 2.5;
            if (first.Action == P5ArmFirst && P5FromMiddle(at) > 15 && Math.Abs(turn) is > 0.2f and < 0.5f && Math.Abs(aim) is > 0.1f and < 2.4f && turn * aim < 0 && Where(aimedAt) is { } then)
            {
                var closest = then.Where(p => players.ContainsKey(p.Key) && Alive(p.Key, aimedAt)).OrderBy(p => Vector2.Distance(p.Value, at)).Take(2).ToList();
                // Only when that is clear, and the arm really went towards them. Far away it was not a bait, the one who belonged there is missing.
                if (closest.Count == 2 && Vector2.Distance(closest[0].Value, at) < 8 && Vector2.Distance(closest[1].Value, at) - Vector2.Distance(closest[0].Value, at) > 1 && Math.Abs(Side(Toward(at, closest[0].Value), first.Angle.Value)) < 0.35f)
                {
                    var bait = closest[0].Key;
                    Add(hit[0].T, Sureness.Likely, [bait], "p5-arm-side", $"{Who(bait)} baited an arm on the wrong side, so it turned through the arena and hit {Names(victims)}", $"{Nick(bait)} baited an arm on the wrong side, it hit {Nicks(victims)}", "look which way the arm turns and hug it on the other side");
                    continue;
                }
            }
            Add(hit[0].T, Sureness.Sure, [.. victims], "p5-arm-hit", $"{Names(victims)} got hit by a turning arm", $"a turning arm hit {Nicks(victims)}", "after baiting go straight in to your monitor spot, not along the wall");
        }
    }

    /// <summary>Final Omega's screen covers one half, the player's screen has to cover the other. A player hit by two of them is dead.</summary>
    private void P5PlayerMonitor(double start, double end)
    {
        var hits = P5Hits(start, end, P5MonitorHit);
        if (hits.Count == 0) return;
        var t = hits[0].T;
        var boss = P5BossScreen(t);
        var holder = pull.Statuses.LastOrDefault(s => s.Id is P5PlayerScreenRight or P5PlayerScreenLeft && !s.Gone && s.T < t && s.T > t - 13 && players.ContainsKey(s.Who));
        if (boss == null || holder == null || !Alive(holder.Who, t)) return;
        var turn = pull.Track.LastOrDefault(x => x.T <= t + 0.1 && x.T > t - 0.6)?.Turn;
        if (turn == null || !turn.TryGetValue(holder.Who, out var angle) || !hits[0].Positions.TryGetValue(holder.Who, out var from)) return;
        var (theirs, own) = (P5Covers(boss.Angle, boss.Action == P5OmegaScreenRight), P5Covers(angle, holder.Id == P5PlayerScreenRight));
        P5TooCloseMonitors(hits, t, at => Vector2.Dot(at - Center, theirs) > 0 || Vector2.Dot(at - from, own) > 0);
        if (Vector2.Dot(theirs, own) > 0.5f)
            Add(t, Sureness.Likely, [holder.Who], "p5-monitor-facing", $"{Whose(holder.Who)} monitor covered the same half as Final Omega's screen", $"{Own(holder.Who)} monitor faced the wrong way", "turn so your screen covers the half that Final Omega's does not");
    }

    private PullCast? P5BossScreen(double t) => pull.Casts.LastOrDefault(c => c.Action is P5OmegaScreenRight or P5OmegaScreenLeft && c.T < t && c.T > t - 12);

    /// <summary>The direction a screen covers, for somebody who looks this way.</summary>
    private static Vector2 P5Covers(float facing, bool right) => new Vector2(-MathF.Cos(facing), MathF.Sin(facing)) * (right ? 1 : -1);

    /// <summary>
    /// Every monitor hit has a radius of 7 yalms and is meant for one player. A screen with fewer than two players on its side
    /// hits somebody else at random, and those are not to blame for standing together.
    /// </summary>
    private void P5TooCloseMonitors(List<PullEffect> hits, double t, Func<Vector2, bool> covered)
    {
        var said = new HashSet<(uint, uint)>();
        foreach (var e in hits.Where(e => e.T < t + 1))
        {
            var target = P5Aimed(e);
            if (target == 0 || !e.Positions.TryGetValue(target, out var at) || !covered(at)) continue;
            foreach (var other in P5Struck(e).Where(p => p != target && Alive(p, e.T)))
                if (said.Add((Math.Min(target, other), Math.Max(target, other))))
                    Add(e.T, Sureness.Sure, [target, other], "p5-monitor-near", $"{Who(other)} stood within 7y of {Who(target)} at the monitors", $"{Nicks([target, other])} less than 7y apart at the monitors", "keep 7y to everybody, go to your own marker");
        }
    }

    private void P5Sigma(double start)
    {
        var end = start + 70;
        var cones = P5Hits(start, end, P5SigmaCannon);
        if (cones.Count > 0)
        {
            var t = cones[0].T;
            var pairs = SymbolPairs(t);
            // Phase 2 has the same debuffs, so only one from this mechanic counts.
            var glitch = pull.Statuses.LastOrDefault(s => s.Id is 3427 or 3428 && !s.Gone && s.T >= start && s.T <= t);
            if (glitch != null) P5SigmaTethers(cones, pairs, glitch.Id == 3428, false);
            foreach (var e in cones)
            {
                var target = P5Aimed(e);
                var others = P5Struck(e).Where(p => p != target && Alive(p, e.T)).ToList();
                if (target != 0 && others.Count > 0) Add(e.T, Sureness.Sure, [target, .. others], "p5-cone", $"{Names(others)} stood in the Wave Cannon of {Who(target)}", $"{Nicks([target, .. others])} in the same Wave Cannon", "one player per marker, all eight spread evenly");
            }
            if (glitch != null) P5SpreadArms(t, cones, glitch.Id == 3428 ? 19 : 11.5f);
            if (glitch != null) P5SigmaTowers(start, end, cones[0].Positions, pairs, glitch.Id == 3428);
        }
        var burned = new HashSet<uint>(); // it keeps turning, so once per player
        foreach (var e in P5Hits(start, end, [.. P5RearLaser]))
            if (P5Struck(e).Where(burned.Add).ToList() is { Count: > 0 } hit)
                Add(e.T, Sureness.Sure, [.. hit], "p5-laser", $"{Names(hit)} got hit by the Rear Lasers", $"Rear Lasers hit {Nicks(hit)}", "stay behind the laser, it turns the way its arrows show");
        P5CloneHits(start + 50, end);
        P5Worlds(start + 45, end, (t, _) => P5Hits(t - 1.5, t + 1.5, P5ArmPulse) is var arms && arms.All(Across) ? arms.Select(P5Aimed).ToHashSet() : []);

        // The two arm baiters stand straight across from an arm. If it went elsewhere, it hit somebody who had a different job.
        bool Across(PullEffect e)
        {
            if (P5Aimed(e) is not (not 0 and var p) || !e.Positions.TryGetValue(p, out var at) || P5FromMiddle(e.Source) < 10) return false;
            var line = Vector2.Normalize(at - e.Source);
            return Math.Abs(line.X * (Center.Y - e.Source.Y) - line.Y * (Center.X - e.Source.X)) < 4;
        }
    }

    /// <summary>The two players without a Wave Cannon marker have to be the farthest from the arms.</summary>
    /// <param name="goal">Where LPDU stands, counted from the middle.</param>
    private void P5SpreadArms(double t, List<PullEffect> cones, float goal)
    {
        var arms = P5Hits(t - 1.5, t + 1.5, P5ArmPulse);
        var marked = cones.Select(P5Aimed).ToHashSet();
        if (!P5Everybody(t) || arms.Count != 2 || arms.Any(e => P5Aimed(e) == 0) || marked.Contains(0) || marked.Count != 6) return;
        var free = players.Keys.Where(p => !marked.Contains(p) && !arms.Any(e => P5Aimed(e) == p)).ToList();
        foreach (var e in arms)
        {
            var target = P5Aimed(e);
            if (marked.Contains(target))
            {
                if (free.Count != 1 || !e.Positions.TryGetValue(free[0], out var own) || !e.Positions.TryGetValue(target, out var taken)) continue;
                // Whoever is off their distance did it. When neither is, somebody stood at the wrong marker, and that is not clear from here.
                if (P5FromMiddle(taken) > goal + 1.5f && P5FromMiddle(own) > goal - 1.5f)
                    Add(e.T, Sureness.Likely, [target], "p5-arm-bait", $"{Who(target)} had a Wave Cannon marker, stood {P5FromMiddle(taken):0}y from the middle and got the arm that {Who(free[0])} should have baited", $"{Nick(target)} stood too far out and got the arm", $"stand about {goal:0}y from the middle, {P5FromMiddle(taken) - goal:0}y further in");
                else if (P5FromMiddle(own) < goal - 1.5f)
                    Add(e.T, Sureness.Likely, [free[0]], "p5-arm-bait", $"{Who(free[0])} had no Wave Cannon marker and should have been the farthest from the arm, but {Who(target)} was, who had one", $"{Nick(free[0])} did not bait the arm, {Nick(target)} got it", $"without a marker you bait an arm from the marker beside Omega-M, you were {P5FromMiddle(own):0}y from the middle");
                continue;
            }
            var others = P5Struck(e).Where(p => p != target).ToList();
            if (others.Count > 0) Add(e.T, Sureness.Likely, [.. others], "p5-arm-line", $"{Names(others)} stood in the line between an arm and {Who(target)}", $"{Nicks(others)} stood in the arm's line to {Nick(target)}", "go out to your own marker");
        }
    }

    /// <summary>Mid wants 20 to 26 yalms between the two with the same symbol, far more than 35, at the cones and again at the towers.</summary>
    private void P5SigmaTethers(List<PullEffect> hits, List<(uint A, uint B)> pairs, bool far, bool towers)
    {
        const float min = 20, max = 26, farMin = 35;
        var (t, at) = (hits[0].T, hits[0].Positions);
        // Where LPDU stands, counted from the middle.
        var goal = far ? 19f : towers ? 17f : 11.5f;
        var when = towers ? "towers" : "Wave Cannon";
        foreach (var (a, b) in pairs)
        {
            if (!Alive(a, t) || !Alive(b, t) || !at.TryGetValue(a, out var pa) || !at.TryGetValue(b, out var pb)) continue;
            var distance = Vector2.Distance(pa, pb);
            var off = far ? farMin - distance : distance < min ? min - distance : distance - max;
            var burned = hits.SelectMany(e => e.Hits).Any(h => (h.Id == a || h.Id == b) && h.Damage > 150_000);
            if (off <= (burned ? -0.5f : 0)) continue; // on the edge the damage decides, as in phase 2
            var sure = burned || off > 1.5f ? Sureness.Sure : Sureness.Unsure;
            var needs = far ? "more than 35y" : "20 to 26y";
            var close = far || distance < min;
            uint[] both = [a, b];
            var wrong = both.Select(id => (Id: id, By: close ? goal - P5FromMiddle(at[id]) : P5FromMiddle(at[id]) - goal)).Where(x => x.By > 1.5f).OrderByDescending(x => x.By).ToList();
            if (wrong.Count == 2 && wrong[0].By - wrong[1].By > 3) wrong.RemoveAt(1);
            if (wrong.Count == 0)
            {
                var tip = !towers ? "stand at opposite markers" : far ? "stand on the wall side of your own tower" : "stand in the middle of your own tower";
                Add(t, sure, both, "p5-glitch-pair", $"{Names(both)} were {distance:0}y apart at the {when}, {(far ? "far" : "mid")} needs {needs}", $"{Nicks(both)} {distance:0}y apart, needs {needs}", tip);
                continue;
            }
            foreach (var (id, by) in wrong)
                Add(t, sure, [id], "p5-glitch", $"{Who(id)} {Was(id)} {P5FromMiddle(at[id]):0}y from the middle at the {when} and should have been about {goal:0}y, so the tether with {Who(id == a ? b : a)} was {distance:0}y, {(far ? "far" : "mid")} needs {needs}",
                    $"{Own(id)} tether with {Nick(id == a ? b : a)} was {distance:0}y, needs {needs}", far ? $"go all the way to the wall, {by:0}y further out" : $"stand {by:0}y further {(close ? "out from" : "in towards")} the middle{(towers ? ", in the middle of your tower" : ", just in front of your marker")}");
        }
    }

    /// <summary>
    /// The marker a player stood on at the Wave Cannon decides the tower. Finds out which way the tower pattern is turned,
    /// and whether the party plays this strat at all, before it names anybody.
    /// </summary>
    private void P5SigmaTowers(double start, double end, Dictionary<uint, Vector2> spread, List<(uint A, uint B)> pairs, bool far)
    {
        var towers = P5Hits(start, end, 31492, 31493, TowerMissed);
        if (towers.Count == 0) return;
        var (t, at) = (towers[0].T, towers[0].Positions);
        if (!towers.Any(e => e.Action == TowerMissed)) { P5SigmaTethers(towers, pairs, far, true); return; }
        if (!P5Everybody(t) || players.Keys.Any(p => !at.ContainsKey(p) || !spread.ContainsKey(p))) return;

        var waymark = new Dictionary<uint, int>();
        foreach (var p in players.Keys)
        {
            var eighth = P5Sixteenth(spread[p]) / 2;
            if (P5FromMiddle(spread[p]) < 7 || Math.Abs(eighth - MathF.Round(eighth)) > 0.35f) return;
            waymark[p] = (int)MathF.Round(eighth) % 8;
        }
        if (waymark.Values.Distinct().Count() != 8) return;

        // Soaked towers, by the place of the hit, or of the soaker when the hit came from the middle.
        var soaked = towers.Where(e => e.Action != TowerMissed && P5Struck(e).Count > 0).Select(e => P5Sixteenth(P5FromMiddle(e.Source) > 5 ? e.Source : at[P5Struck(e)[0]])).ToList();
        var plan = far ? P5StarTowers : P5SmileyTowers;
        int Expected(uint p, int north) => (plan[waymark[p]] + north) % 16;
        bool There(uint p, int north) => Vector2.Distance(at[p], Center + 17 * Out(Expected(p, north))) < 4;
        // The pattern turns in eighths.
        var fits = Enumerable.Range(0, 8).Select(n => 2 * n).Where(north => soaked.All(s => plan.Any(d => Math.Abs(MathF.IEEERemainder(s - d - north, 16)) < 0.7f)))
            .Select(north => (North: north, Right: players.Keys.Count(p => There(p, north)))).OrderByDescending(x => x.Right).ToList();
        if (fits.Count == 0 || fits[0].Right < 6 || fits.Count > 1 && fits[1].Right > fits[0].Right - 3) return;
        foreach (var p in players.Keys.Where(p => !There(p, fits[0].North)))
        {
            var place = P5Compass[Expected(p, fits[0].North)];
            Add(t, Sureness.Likely, [p], "p5-tower", $"{Who(p)} spread to marker {P5Waymarks[waymark[p]]}, so the {place} tower was missing somebody", $"{Nick(p)} missed the {place} tower", P5TowerRule(P5Waymarks[waymark[p]], far));
        }

        static Vector2 Out(float sixteenth) => new(-MathF.Sin(sixteenth / 16 * MathF.Tau), -MathF.Cos(sixteenth / 16 * MathF.Tau));
    }

    /// <summary>In words, with the towers of 1 and 2 in the north.</summary>
    private static string P5TowerRule(string waymark, bool far) => $"after marker {waymark} " + (waymark, far) switch
    {
        ("1" or "2", true) => "take the single north tower of the star, with 1 and 2",
        ("1", false) => "take the left one of the two north towers",
        ("2", false) => "take the right one of the two north towers",
        ("B" or "3", true) => "take the southwest tower, with B and 3",
        ("C" or "4", true) => "take the southeast tower, with C and 4",
        ("A", true) => "take the west tower alone",
        ("D", true) => "take the east tower alone",
        ("A" or "3", false) => "take the west tower, with A and 3",
        ("D" or "4", false) => "take the east tower, with D and 4",
        ("B", false) => "take the left one of the two south towers",
        _ => "take the right one of the two south towers",
    };

    private void P5OmegaVersion(double start)
    {
        var end = start + 64;
        P5CloneHits(start + 15, start + 32);
        var screen = P5Hits(start + 32, start + 46, P5MonitorHit);
        if (screen.Count > 0)
        {
            var t = screen[0].T;
            var covers = Screened(t);
            if (covers != null) P5TooCloseMonitors(screen, t, covers);
            // First in line may not take a monitor, the world goes off at the same moment. Not said when the screen hit them at random.
            var holders = P5Hits(t - 3, t + 3, P5NearFirst, P5DistantFirst).Select(P5Aimed).ToHashSet();
            foreach (var p in screen.Where(e => covers != null && e.Positions.TryGetValue(P5Aimed(e), out var at) && covers(at)).Select(P5Aimed).Where(holders.Contains).Distinct())
                Add(t, Sureness.Sure, [p], "p5-monitor-side", $"{Who(p)} had a first in line world and stood on the side of Final Omega's screen", $"{Nick(p)} had a world and stood on the screen side", "first in line: go to the side the screen does not cover");
        }
        var blasts = P5Hits(start + 40, end, P5BlasterHit);
        var taken = blasts.Select(P5Aimed).Where(p => p != 0).ToHashSet();
        var pair = false;
        foreach (var e in blasts)
        {
            var target = P5Aimed(e);
            if (target == 0 || !e.Positions.TryGetValue(target, out var spot)) continue;
            var others = P5Struck(e).Where(p => p != target && Alive(p, e.T)).ToList();
            if (others.Count == 0) continue;
            if (P5FromMiddle(spot) < 15)
                Add(e.T, Sureness.Likely, [target], "p5-blaster-spot", $"{Who(target)} had a Blaster tether {P5FromMiddle(spot):0}y from the middle and hit {Names(others)}", $"{Own(target)} Blaster hit {Nicks(others)}", "take the tether to the wall behind the marker beside the beetle");
            else if (others.Any(taken.Contains))
            {
                if (!pair) Add(e.T, Sureness.Sure, [.. taken], "p5-blaster-pair", $"{Names(taken)} stood within 15y of each other with the Blaster tethers", $"{Nicks(taken)} too close with their Blasters", "one tether goes to each side of the beetle, all the way to the wall");
                pair = true;
            }
            else
                Add(e.T, Sureness.Likely, [.. others], "p5-blaster", $"{Names(others)} stood within 15y of {Whose(target)} Blaster", $"{Nicks(others)} too close to {Own(target)} Blaster", "stay 15y away from the two with tethers, they stand on the beetle's side");
        }
        P5Worlds(start + 32, end, (t, _) => t < start + 48 ? Screens(t) : Tethers(t));

        Func<Vector2, bool>? Screened(double t) => P5BossScreen(t) is { } boss ? at => Vector2.Dot(at - Center, P5Covers(boss.Angle, boss.Action == P5OmegaScreenRight)) > 0 : null;

        // Hit by a screen or a tether does not mean that it was their job. Two on the screen side with two stacks, later two with three stacks.
        HashSet<uint> Screens(double t)
        {
            var hits = P5Hits(t - 1.5, t + 1.5, P5MonitorHit);
            var covers = Screened(t);
            return covers != null && hits.All(e => P5Aimed(e) is not 0 and var p && e.Positions.TryGetValue(p, out var at) && covers(at) && P5Stacks(p, t) is null or 2) ? hits.Select(P5Aimed).ToHashSet() : [];
        }
        HashSet<uint> Tethers(double t)
        {
            var hits = P5Hits(t - 4, t, P5BlasterHit);
            return hits.All(e => P5Aimed(e) is not 0 and var p && P5Stacks(p, t) is null or 3) ? hits.Select(P5Aimed).ToHashSet() : [];
        }
    }

    /// <summary>Stacks of Quickening Dynamis, null when none were recorded.</summary>
    private int? P5Stacks(uint who, double t) => pull.Statuses.LastOrDefault(s => s.Who == who && s.Id == P5Dynamis && s.T <= t) is { Gone: false, Stacks: > 0 } s ? s.Stacks : null;

    private void P5CloneHits(double from, double to)
    {
        foreach (var e in P5Hits(from, to, [.. P5Dodges.Keys]))
        {
            var hit = P5Struck(e).Where(p => Alive(p, e.T) && !mistakes.Any(m => m.Kind == "p5-dodge" && m.Who.Contains(p) && Math.Abs(m.T - e.T) < 1)).ToList();
            if (hit.Count == 0) continue;
            var (name, tip) = P5Dodges[e.Action];
            Add(e.T, Sureness.Sure, [.. hit], "p5-dodge", $"{Names(hit)} got hit by {name}", hit.Count > 3 ? $"wrong safe spot, {name} hit {hit.Count} people" : $"{name} hit {Nicks(hit)}", tip);
        }
    }

    /// <summary>
    /// Near World jumps to the closest player twice, Distant World to the farthest twice, one second apart. Six different players have to be hit,
    /// a second hit kills. The other two have something else to do and must not be hit either.
    /// </summary>
    /// <param name="bystanders">Those two, from the time and the holders. Anything but two means unknown.</param>
    private void P5Worlds(double from, double to, Func<double, uint[], HashSet<uint>> bystanders)
    {
        var firsts = P5Hits(from, to, P5NearFirst, P5DistantFirst);
        while (firsts.Count > 0)
        {
            var t = firsts[0].T;
            var set = firsts.TakeWhile(e => e.T < t + 1).ToList();
            firsts.RemoveRange(0, set.Count);
            var holders = set.Select(P5Aimed).ToArray();
            if (set.Count != 2 || set[0].Action == set[1].Action || holders.Contains(0u) || holders[0] == holders[1] || !P5Everybody(t)) continue;

            var jumps = set.SelectMany(Chain).OrderBy(j => j.E.T).ToList();
            foreach (var (e, near, _, target) in set.Select(e => (E: e, Near: e.Action == P5NearFirst, From: 0u, To: P5Aimed(e))).Concat(jumps))
                if (P5Struck(e).Where(p => p != target).ToList() is { Count: > 0 } close)
                    Add(e.T, Sureness.Likely, [target, .. close], "p5-world-near", $"{Names(close)} stood too close to {Who(target)} when {(near ? "Near" : "Distant")} World went off", $"{Nicks(close)} too close to {Own(target)} {(near ? "Near" : "Distant")} World", "keep 8y to a world and 4y to everybody it jumps to");

            var idle = bystanders(t, holders);
            if (idle.Count != 2 || idle.Overlaps(holders)) continue;
            var baiters = players.Keys.Where(p => !holders.Contains(p) && !idle.Contains(p)).ToList();
            var missing = baiters.Where(p => !jumps.Any(j => j.To == p)).ToList();
            var hit = holders.ToHashSet();
            foreach (var (e, near, source, target) in jumps)
            {
                if (hit.Add(target) && baiters.Contains(target)) continue;
                // Only the first wrong jump, the rest follows from it.
                var at = e.Positions;
                if (missing.Count == 0 || !at.TryGetValue(source, out var origin) || !at.TryGetValue(target, out var wrong) || missing.Any(p => !at.ContainsKey(p))) break;
                var world = near ? "Near World" : "Distant World";
                float Away(uint p) => Vector2.Distance(at[p], origin);
                var should = near ? missing.MinBy(Away) : missing.MaxBy(Away);
                var (own, other) = (Away(should), Vector2.Distance(wrong, origin));
                if (near ? own <= other : own >= other) break; // the places do not fit what happened
                var sure = missing.Count == 1 ? Sureness.Likely : Sureness.Unsure;
                var tip = near ? $"be closer to {Nick(source)} than anybody else, it was {own:0}y and {Nick(target)} had {other:0}y"
                    : $"go to the wall across from {Nick(source)}, it was {own:0}y and {Nick(target)} had {other:0}y";
                if (idle.Contains(target))
                    Add(e.T, sure, [should, target], "p5-world-wrong", $"{world} jumped from {Who(source)} to {Who(target)}, who was {(near ? "closer" : "farther away")} than {Who(should)}", $"{world} went to {Nick(target)} instead of {Nick(should)}", tip);
                else
                    Add(e.T, sure, [should], "p5-world-missed", $"{world} jumped from {Who(source)} to {Who(target)}, who had been hit already, because {Who(should)} {Was(should)} not {(near ? "close" : "far")} enough", $"{Nick(should)} did not take {world}, it hit {Nick(target)} twice", tip);
                break;
            }
        }

        IEnumerable<(PullEffect E, bool Near, uint From, uint To)> Chain(PullEffect first)
        {
            var near = first.Action == P5NearFirst;
            var last = P5Aimed(first);
            foreach (var e in P5Hits(first.T + 0.5, first.T + 3, near ? P5NearJump : P5DistantJump))
            {
                var next = P5Aimed(e);
                if (next == 0) yield break;
                yield return (e, near, last, next);
                last = next;
            }
        }
    }
}
