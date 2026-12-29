using System.Numerics;

namespace Proggies;

/// <summary>The Omega Protocol, phase 2: Omega-M and Omega-F.</summary>
public sealed partial class PullAnalyzer
{
    internal static readonly Dictionary<string, string> Phase2Labels = new()
    {
        ["glitch"] = "P2 symbol tether at the wrong distance", ["glitch-pair"] = "P2 symbol tether, both off", ["spread-close"] = "too close for a spread", ["spread-off"] = "P2 out of the row at the spread",
        ["p2-side"] = "P2 on the wrong side at Firewall", ["p2-solar-aggro"] = "P2 Solar Ray not on a tank", ["p2-solar-near"] = "P2 too close to Solar Ray",
        ["p2-clones"] = "P2 hit by the first clones", ["p2-laser"] = "P2 stood in the eye laser", ["p2-swap"] = "P2 stack swap missed", ["p2-stack-side"] = "P2 wrong stack", ["p2-slash"] = "P2 hit by the five slashes",
        ["p2-tether"] = "P2 tank tether not taken", ["p2-tether-dead"] = "P2 tank tether, tank dead", ["p2-cone-tank"] = "P2 tank cone pointed at the group", ["p2-cone-stood"] = "P2 stood in a tank cone", ["p2-arrow"] = "P2 hit by the arrow",
        ["p2-bash"] = "P2 Beyond Defense not on a tank", ["p2-bash-dead"] = "P2 Beyond Defense, tanks dead", ["p2-bash-near"] = "P2 Beyond Defense hit more than one", ["p2-ruin"] = "P2 took Beyond Defense and the stack", ["p2-pile"] = "P2 missing from the last stack",
    };

    private const uint FirewallM = 31552, FirewallF = 31553, SolarRayM = 32362, SolarRayF = 32363, SynergyCast = 31550, LimitlessCast = 31544;
    private const uint Flames = 31535, Spotlight = 31536, EyeLaser = 31521, Staff = 31533, ShieldRing = 31525, SwordRound = 31526;
    private const uint Bladedance = 32629, Arrow = 31539, BeyondDefense = 31528, PilePitch = 31529;
    private static readonly HashSet<uint> Blades = [31530, 31531, 31532];
    private const ushort SymbolTether = 222, TankTether = 84;

    private void Phase2()
    {
        var synergy = pull.Casts.Where(c => c.Action == SynergyCast).Select(c => (double?)c.T).Min();
        var limitless = pull.Casts.Where(c => c.Action == LimitlessCast).Select(c => (double?)c.T).Min();
        var opening = pull.Casts.Where(c => c.Action is FirewallM or FirewallF).Select(c => (double?)c.T).Min() ?? synergy ?? limitless
            ?? pull.Effects.Where(e => e.Action == Flames).Select(e => (double?)e.T - 20).Min();
        if (opening is not { } from) return;
        phase2 = (from - 1, from + 140); // the clones of phase 5 use some of the same attacks

        foreach (var a in Blades.Concat([Staff, ShieldRing])) explains[a] = ["p2-clones"];
        explains[SwordRound] = ["p2-clones", "p2-slash"];
        explains[SolarRayM] = explains[SolarRayF] = ["p2-solar"];
        explains[Flames] = ["glitch", "spread"];
        explains[EyeLaser] = ["p2-laser"];
        explains[Spotlight] = ["p2-swap", "p2-stack", "glitch"];
        explains[Bladedance] = ["p2-tether", "p2-cone"];
        explains[Arrow] = ["p2-arrow"];
        explains[BeyondDefense] = ["p2-bash"];
        explains[PilePitch] = ["p2-ruin", "p2-pile"];
        nobodysFault.UnionWith(["glitch-pair", "spread-close", "p2-solar-aggro"]);

        stages.Add((from, from + 170, "P2"));
        if (limitless is { } lb) stages.Add((lb, lb + 44, "P2 LIMITLESS"));
        Firewall();
        SolarRays();
        FirstClones();
        Symbols(synergy);
        Slashes();
        TankCones();
        ArrowHits();
        ShieldBash();
    }

    private (double From, double To) phase2;
    private IEnumerable<PullEffect> Attacks2 => pull.Effects.Where(e => e.T >= phase2.From && e.T < phase2.To);
    private List<PullEffect> Landed(uint action) => Attacks2.Where(e => e.Action == action).OrderBy(e => e.T).ToList();
    private uint[] Struck(PullEffect e) => [.. e.Hits.Select(h => h.Id).Where(players.ContainsKey).Distinct()];
    private static float Degrees(float radians) => MathF.IEEERemainder(radians, MathF.Tau) * 180 / MathF.PI;
    private static float Facing(Vector2 from, Vector2 to) => MathF.Atan2(to.X - from.X, to.Y - from.Y);
    private static float FromLine(Vector2 p, Vector2 at, float angle) => Math.Abs((p.X - at.X) * MathF.Cos(angle) - (p.Y - at.Y) * MathF.Sin(angle));

    /// <summary>Each Omega puts its Packet Filter on the four who are farthest away, so one player on the wrong side swaps two debuffs.</summary>
    private void Firewall()
    {
        var (male, female) = (Landed(FirewallM).FirstOrDefault(), Landed(FirewallF).FirstOrDefault());
        if (male == null || female == null || players.Count != 8 || guessed.Count > 0) return;
        var (east, west) = (Struck(male), Struck(female)); // farthest from Omega-M is the side of Omega-F
        if (east.Length != 4 || west.Length != 4) return;
        bool West(uint id) => spots[id] is "H1" or "M1" or "R1";
        bool Astray(uint id) => !(West(id) ? west : east).Contains(id) && male.Positions.TryGetValue(id, out var at)
            && Vector2.Distance(at, male.Source) < Vector2.Distance(at, female.Source) != West(id);
        foreach (var id in players.Keys)
        {
            // Two who traded sides, or tanks who start the other way round, agreed on that.
            if (Role(id) == 'T' || !Astray(id) || players.Keys.Any(p => p != id && spots[p][0] == spots[id][0] && Astray(p))) continue;
            var (own, other) = West(id) ? ("Omega-M, west", "Omega-F") : ("Omega-F, east", "Omega-M");
            Add(male.T, Sureness.Likely, [id], "p2-side", $"{Who(id)} stood closer to {other} at Firewall and got the wrong Packet Filter", $"{Nick(id)} on the wrong side at Firewall", $"stay at {own}, until you have the debuff");
        }
    }

    private void SolarRays()
    {
        const float radius = 5;
        foreach (var e in Attacks2.Where(e => e.Action is SolarRayM or SolarRayF))
        {
            if (!players.ContainsKey(e.MainTarget)) continue;
            var boss = e.Action == SolarRayM ? "Omega-M" : "Omega-F";
            if (Role(e.MainTarget) != 'T')
            {
                var busy = pull.Effects.Where(o => o != e && o.Action is SolarRayM or SolarRayF && Math.Abs(o.T - e.T) < 1).Select(o => o.MainTarget).ToList();
                var free = players.Keys.Where(p => Role(p) == 'T' && !busy.Contains(p) && Alive(p, e.T)).ToList();
                uint[] both = [.. free, e.MainTarget];
                if (free.Count > 0) Add(e.T, Sureness.Sure, both, "p2-solar-aggro", $"Solar Ray went to {Who(e.MainTarget)}, because {Names(free)} did not have {boss}'s aggro", $"{Nick(e.MainTarget)} had {boss}'s aggro at Solar Ray, not {Nicks(free)}", "tank: stance on and Provoke before the cast. Everybody else: start slower");
            }
            var near = Struck(e).Where(p => p != e.MainTarget).ToArray();
            if (near.Length > 0) Add(e.T, Sureness.Likely, near, "p2-solar-near", $"{Names(near)} stood too close to {Whose(e.MainTarget)} Solar Ray", $"{Nicks(near)} too close to {Own(e.MainTarget)} Solar Ray", $"stay {radius + 1:0}y away from the tanks, they stand north");
        }
    }

    /// <summary>One Omega-M and one Omega-F opposite of each other: shield in, sword out, staff a cross, blades both sides.</summary>
    private void FirstClones()
    {
        var hits = Attacks2.Where(e => e.Action is Staff or ShieldRing || Blades.Contains(e.Action)).ToList();
        if (hits.Count == 0) return;
        var at = hits.Min(e => e.T);
        hits = pull.Effects.Where(e => Math.Abs(e.T - at) < 1 && (e.Action is Staff or ShieldRing or SwordRound || Blades.Contains(e.Action))).ToList();
        var (shield, blades) = (hits.Any(e => e.Action == ShieldRing), hits.Any(e => Blades.Contains(e.Action)));
        if (!shield && !hits.Any(e => e.Action == SwordRound) || !blades && !hits.Any(e => e.Action == Staff)) return;
        var tip = (shield, blades) switch
        {
            (true, true) => "shield + blades: stand on the line between the two, close to Omega-M",
            (false, true) => "sword + blades: stand on the line between the two, close to Omega-F",
            (true, false) => "shield + staff: stand close to Omega-M, left or right of the cross",
            _ => "sword + staff: go out to your side, between the arms of the cross",
        };
        foreach (var group in hits.GroupBy(e => e.Action switch { Staff => "staff cross", ShieldRing => "shield ring", SwordRound => "sword circle", _ => "blades" }))
            if (group.SelectMany(Struck).Distinct().ToArray() is { Length: > 0 } who)
                Add(at, Sureness.Sure, who, "p2-clones", $"{Names(who)} stood in the {group.Key} of the first clones", $"{Nicks(who)} stood in the {group.Key}", tip);
    }

    /// <summary>
    /// Party Synergy ties everybody to the player with the same symbol. Mid wants 20 to 26 yalms between the two, far more than 35.
    /// It counts twice: when the fire spread lands and when the stacks land. A pair at the wrong distance takes about ten times the damage.
    /// </summary>
    private void Symbols(double? synergy)
    {
        var fires = Landed(Flames);
        if ((synergy ?? (fires.Count > 0 ? fires[0].T - 20 : (double?)null)) is { } start) stages.Add((start, start + 36, "P2 SYMBOLS"));
        EyeLine();
        if (fires.Count == 0) return;
        var pairs = SymbolPairs(fires[0].T);
        var apart = pairs.Where(p => fires[0].Positions.ContainsKey(p.A) && fires[0].Positions.ContainsKey(p.B)).Select(p => Vector2.Distance(fires[0].Positions[p.A], fires[0].Positions[p.B])).Order().ToList();
        var far = pull.FarGlitch ?? (apart.Count > 0 && apart[apart.Count / 2] > 31);
        SymbolTethers(fires, pairs, far, false);
        foreach (var e in fires.Where(e => Struck(e).Length > 1).DistinctBy(e => string.Join(' ', Struck(e).Order()))) TooClose(e, far);
        var stacks = Landed(Spotlight).Where(e => e.T > fires[0].T && e.T < fires[0].T + 16).ToList();
        if (stacks.Count == 0) return;
        SymbolTethers(stacks, pairs, far, true, WrongStack(fires[0], stacks, pairs, far));
    }

    /// <summary>Where the eye was, for the laser at about this time.</summary>
    private Vector2? Eye(double t) => pull.Casts.Where(c => c.Action == EyeLaser && c.At != null && Math.Abs(c.T - t) < 5).Select(c => c.At).FirstOrDefault()
        ?? pull.Effects.Where(e => e.Action == EyeLaser && Math.Abs(e.T - t) < 5).Select(e => (Vector2?)e.Source).FirstOrDefault();

    /// <summary>How far somebody is towards the eye, and to the right of the line from the middle to it.</summary>
    private static (float Ahead, float Right) FromEye(Vector2 p, Vector2 eye)
    {
        var ahead = Vector2.Normalize(eye - Center);
        return (Vector2.Dot(p - Center, ahead), Vector2.Dot(p - Center, new Vector2(-ahead.Y, ahead.X)));
    }

    private void EyeLine()
    {
        const float half = 8;
        foreach (var e in Landed(EyeLaser))
        {
            var who = Struck(e).Where(e.Positions.ContainsKey).ToArray();
            if (who.Length == 0 || Vector2.Distance(e.Source, Center) < 20) continue;
            var off = who.Select(id => Math.Abs(FromEye(e.Positions[id], e.Source).Right)).ToList();
            Add(e.T, Sureness.Sure, who, "p2-laser", $"{Names(who)} stood {string.Join(" and ", off.Select(o => $"{o:0}y"))} from the middle line of the eye laser, it reaches {half:0}y to each side",
                $"{Nicks(who)} stood in the eye laser", $"stand at least {half + 1:0}y left or right of the line from the eye through the middle");
        }
    }

    /// <summary>Four players per side, one row per symbol. Whoever is clearly further from their row than the other one stood wrong.</summary>
    private void TooClose(PullEffect fire, bool far)
    {
        var who = Struck(fire);
        if (who.Length == 2 && Eye(fire.T) is { } eye)
        {
            float Off(uint id)
            {
                var me = FromEye(fire.Positions[id], eye);
                var side = fire.Positions.Where(p => players.ContainsKey(p.Key) && Alive(p.Key, fire.T) && Math.Sign(FromEye(p.Value, eye).Right) == Math.Sign(me.Right)).OrderByDescending(p => FromEye(p.Value, eye).Ahead).Select(p => p.Key).ToList();
                if (side.Count != 4) return 0;
                var row = 1.5f - side.IndexOf(id);
                var angle = row * 37 * MathF.PI / 180;
                var goal = far ? 18.9f * new Vector2(MathF.Sin(angle), MathF.Cos(angle)) : new Vector2(row * 9.3f, 11.5f);
                return Vector2.Distance(goal, new(me.Ahead, Math.Abs(me.Right)));
            }
            var off = who.Where(fire.Positions.ContainsKey).Select(id => (Id: id, By: Off(id))).OrderByDescending(x => x.By).ToList();
            if (off.Count == 2 && off[0].By > 2 && off[0].By - off[1].By > 1.5f)
            {
                Add(fire.T, Sureness.Likely, [off[0].Id], "spread-off", $"{Who(off[0].Id)} stood about {off[0].By:0}y off their row and shared the fire spread with {Who(off[1].Id)}", $"{Nick(off[0].Id)} too close to {Nick(off[1].Id)} for the fire spread", "keep one row per symbol, about 9y to the next player");
                return;
            }
        }
        Add(fire.T, Sureness.Likely, who, "spread-close", $"{Names(who)} stood too close together for the fire spread", $"{Nicks(who)} too close for the fire spread", "keep 7y to everybody, one row per symbol");
    }

    /// <summary>
    /// Omega-M in the middle of three clones is north. Left goes left, right goes right for far and opposite of it for mid.
    /// With both stacks on one side, the one further from the eye and their partner swap. Returns whose stack is explained.
    /// </summary>
    private HashSet<uint> WrongStack(PullEffect fire, List<PullEffect> stacks, List<(uint A, uint B)> pairs, bool far)
    {
        var explained = new HashSet<uint>();
        var at = stacks[0].Positions;
        var marked = stacks.Select(e => e.MainTarget).Distinct().ToArray();
        if (players.Count != 8 || pairs.Count != 4 || marked.Length != 2 || Eye(fire.T) is not { } eye || Gaps(stacks[0].T) is not { } gaps) return explained;
        bool There(uint id) => Alive(id, fire.T) && Alive(id, stacks[0].T) && at.ContainsKey(id) && fire.Positions.ContainsKey(id);
        // With somebody dead, only pairs that are still complete and have a broken tether say anything.
        var full = players.Keys.All(There);
        if (!full) pairs = pairs.Where(p => There(p.A) && There(p.B) && (Vector2.Distance(at[p.A], at[p.B]) is var d && (far ? d < 34 : d is < 19 or > 27))).ToList();
        if (pairs.Count == 0 || marked.Any(p => !players.ContainsKey(p) || !Alive(p, fire.T) || !fire.Positions.ContainsKey(p))) return explained;
        var seen = players.Keys.Where(fire.Positions.ContainsKey).ToDictionary(p => p, p => FromEye(fire.Positions[p], eye));
        var all = pairs; // the tethers of a dead player are not in here
        uint Partner(uint id) => all.Select(p => p.A == id ? p.B : p.B == id ? p.A : 0).FirstOrDefault(p => p != 0);
        // Somebody already stood on the wrong side or in the wrong row, so nobody could know who had to swap.
        if (pairs.Any(p => seen[p.A].Right * seen[p.B].Right > 0 || Math.Abs(far ? seen[p.A].Ahead + seen[p.B].Ahead : seen[p.A].Ahead - seen[p.B].Ahead) > 7)) return explained;

        uint[] swap = [];
        if (seen[marked[0]].Right * seen[marked[1]].Right > 0)
        {
            if (Math.Abs(seen[marked[0]].Ahead - seen[marked[1]].Ahead) < 3) return explained;
            var south = marked.MinBy(p => seen[p].Ahead);
            swap = [south, Partner(south)];
        }
        bool Left(uint id) => seen[id].Right < 0 != swap.Contains(id);
        int Went(uint id) => Enumerable.Range(0, 3).MinBy(i => Vector2.Distance(at[id], gaps[i]));
        int Goal(uint id) => Left(id) ? 0 : far ? 2 : 1;
        // Another way to split the pairs works just as well.
        if (full && Went(marked[0]) != Went(marked[1]) && pairs.All(p => Went(p.A) != Went(p.B)) && stacks.All(e => e.Hits.Length == 4)) return explained;
        var wrong = pairs.SelectMany(p => new[] { p.A, p.B }).Where(p => Vector2.Distance(at[p], Center) > 10 && Went(p) != Goal(p)).ToArray();
        if (wrong.Length is 0 or > 3) return explained;

        string Where(uint id) => Left(id) ? "LEFT" : far ? "RIGHT" : "OPPOSITE of it";
        var missed = wrong.Where(swap.Contains).ToArray();
        if (missed.Length > 0)
            Add(stacks[0].T, Sureness.Likely, missed, "p2-swap", $"both stacks were on the same side, so {Names(swap)} had to swap, but {Names(missed)} didn't", $"{Nicks(missed)} did not swap stacks", "both stacks on your side: the one further from the eye swaps with their partner");
        foreach (var id in wrong.Except(missed))
            Add(stacks[0].T, Sureness.Likely, [id], "p2-stack-side", $"{Who(id)} went to the wrong stack. Looking at the Omega-M between two others, it was {Where(id)}", $"{Nick(id)} went to the wrong stack", $"looking at the middle one of the three Omega-M, yours was {Where(id)}");
        explained.UnionWith(wrong);
        explained.UnionWith(wrong.Select(Partner));
        return explained;
    }

    /// <summary>The three gaps between the five slashes: left of the Omega-M between two others, opposite of it, and right.</summary>
    private Vector2[]? Gaps(double t)
    {
        var five = pull.Casts.Where(c => c.Action == SwordRound && c.At != null && Math.Abs(c.T - t) < 4).Select(c => c.At!.Value).ToList();
        if (five.Count != 5) five = pull.Effects.Where(e => e.Action == SwordRound && Math.Abs(e.T - t) < 2).Select(e => e.Source).ToList();
        if (five.Count != 5) return null;
        var dirs = five.Select(p => ((int)MathF.Round((180 - Degrees(Facing(Center, p))) / 45) + 8) % 8).ToHashSet(); // clockwise from north
        var north = dirs.Where(d => dirs.Contains((d + 1) % 8) && dirs.Contains((d + 7) % 8)).ToList();
        if (dirs.Count != 5 || north.Count != 1) return null;
        return [.. new[] { 6, 4, 2 }.Select(turn => { var a = (north[0] + turn) * MathF.PI / 4; return Center + 17.5f * new Vector2(MathF.Sin(a), -MathF.Cos(a)); })];
    }

    private void Slashes()
    {
        var five = Landed(SwordRound).GroupBy(e => Math.Round(e.T / 4)).Where(g => g.Count() >= 3).SelectMany(g => g).ToList();
        var who = five.SelectMany(Struck).Distinct().Where(five.SelectMany(e => e.Positions.Keys).Contains).ToArray();
        foreach (var id in who)
        {
            var e = five.First(e => Struck(e).Contains(id));
            var gap = Gaps(e.T)?.MinBy(g => Vector2.Distance(g, e.Positions[id]));
            var off = gap is { } g ? $"{Vector2.Distance(g, e.Positions[id]):0}y beside the gap" : "not in a gap";
            Add(e.T, Sureness.Sure, [id], "p2-slash", $"{Who(id)} {Was(id)} {off} and got hit by one of the five sword circles", $"{Nick(id)} hit by a sword circle, {off}", "get knocked straight into the gap between two Omega-M, then stay in the middle of it");
        }
    }

    /// <summary>
    /// The cones follow the tether. Both tanks pull theirs clockwise along the wall, which turns each cone 60 degrees away from the middle.
    /// Closer than 45 it covers the middle.
    /// </summary>
    private void TankCones()
    {
        var cones = Landed(Bladedance).Where(e => e.Angle != null && Vector2.Distance(e.Source, Center) > 15).ToList();
        if (cones.Count == 0) return;
        cones = cones.Where(e => e.T - cones[0].T < 1).ToList();
        var held = new Dictionary<PullEffect, uint>();
        foreach (var e in cones)
        {
            // The cone points at where the holder stood 0.12 seconds before the hit, so with that place it fits them to the degree.
            List<(uint Id, float Off)> Aimed(Dictionary<uint, Vector2> at, float max) => [.. at.Where(p => players.ContainsKey(p.Key) && Alive(p.Key, e.T)).Select(p => (p.Key, Math.Abs(Degrees(Facing(e.Source, p.Value) - e.Angle!.Value)))).Where(x => x.Item2 < max).OrderBy(x => x.Item2)];
            var locked = PlacesAt(e.T - 0.12);
            var aimed = Aimed(locked ?? e.Positions, locked == null ? 6 : 3);
            // With two on one line it is unclear who had it.
            uint? fits = aimed.Count == 1 || aimed.Count > 1 && aimed[1].Off - aimed[0].Off > (locked == null ? 2 : 1) ? aimed[0].Id : null;
            // The tethers are only recorded a few times per second, somebody can take one after that.
            if (Tethered(e) is { } known) held[e] = fits is { } taken && aimed.All(x => x.Id != known) ? taken : known;
            else if (fits is { } one) held[e] = one;
        }
        var idle = players.Keys.Where(p => Role(p) == 'T' && !held.ContainsValue(p)).ToList();
        var pointed = new List<uint>();
        var tips = new HashSet<string>();
        if (cones.Count == 2 && held.Count == 2 && held.Values.Distinct().Count() == 1 && held.Values.First() is var greedy && Role(greedy) == 'T' && idle.Where(p => Alive(p, cones[0].T)).ToArray() is { Length: > 0 } without)
            Add(cones[0].T, Sureness.Likely, without, "p2-tether", $"{Who(greedy)} had both orange tethers at the tank cones, {Names(without)} did not take one", $"{Nicks(without)} didn't take an orange tether, {Nick(greedy)} had both", "take one of the two tethers right after the arrow is baited");
        foreach (var (e, holder) in held)
        {
            var hurt = Struck(e).Where(p => p != holder).ToList();
            if (Role(holder) != 'T' && held.Count == cones.Count && cones.Count == 2)
            {
                var late = idle.Where(p => Alive(p, e.T)).ToArray();
                if (late.Length > 0) Add(cones[0].T, Sureness.Likely, late, "p2-tether", $"{Who(holder)} still had an orange tether at the tank cones, {Names(late)} did not take it", $"{Nicks(late)} didn't take {Own(holder)} orange tether", "take the tether right after the arrow is baited");
                else if (idle.Count > 0) Add(e.T, Sureness.Sure, [], "p2-tether-dead", $"{Who(holder)} had an orange tether, because {Names(idle)} {Was(idle[0])} dead", $"no tank for {Own(holder)} orange tether, {Nicks(idle)} {Was(idle[0])} dead", "");
            }
            else if (Role(holder) == 'T' && hurt.Count > 0 && Degrees(e.Angle!.Value - Facing(e.Source, Center)) is < 45 and var turned)
            {
                pointed.Add(holder);
                var place = e.Positions.GetValueOrDefault(holder, Center);
                var away = Vector2.Distance(place, e.Source);
                tips.Add(turned < 0 ? "turn the other way: take the tether clockwise along the wall, until the clone is about 11y behind you"
                    : Vector2.Distance(place, Center) > 15 && away > 20 ? $"right way, but too far: you were {away:0}y from the clone, stop on the wall about 11y clockwise of it"
                    : "take the tether clockwise along the wall, until the clone is about 11y behind you");
            }
        }
        if (pointed.Count > 0)
            Add(cones[0].T, Sureness.Likely, [.. pointed.Distinct()], "p2-cone-tank", $"{Names(pointed.Distinct())} did not turn the tank cone away from the group", $"{Nicks(pointed.Distinct())} pointed the tank cone at the group", tips.Count == 1 ? tips.First() : "take the tether clockwise along the wall, until the clone is about 11y behind you");
        if (pointed.Count > 0 || held.Count != cones.Count || held.Values.Any(p => Role(p) != 'T')) return;
        if (held.Values.Distinct().Count() < held.Count) return;
        // Both cones were fine, so whoever is in one stood wrong.
        var stood = cones.SelectMany(e => Struck(e).Where(p => p != held[e] && e.Positions.ContainsKey(p))).Distinct().ToArray();
        if (stood.Length > 0) Add(cones[0].T, Sureness.Likely, stood, "p2-cone-stood", $"{Names(stood)} stood in a tank cone", $"{Nicks(stood)} stood in a tank cone", stood.All(p => Role(p) == 'T') ? "go clockwise along the wall, so you are opposite of the other tank" : "step into Omega-M's hitbox in the middle, only that lane is safe");
    }

    /// <summary>Who had the tether of the clone that this cone came from, when the recording has it.</summary>
    private uint? Tethered(PullEffect cone)
    {
        foreach (var t in pull.Track.Where(t => t.T <= cone.T - 0.1 && t.T > cone.T - 1.5).Reverse())
            foreach (var x in t.Tethers?.Where(x => x.Id == TankTether) ?? [])
                foreach (var (clone, holder) in new[] { (x.From, x.To), (x.To, x.From) })
                    if (players.ContainsKey(holder) && t.Foes?.GetValueOrDefault(clone) is { } foe && Vector2.Distance(new(foe.X, foe.Z), cone.Source) < 2) return holder;
        return null;
    }

    /// <summary>Where everybody was at a time between two recorded moments, or null when there are none close enough.</summary>
    private Dictionary<uint, Vector2>? PlacesAt(double time)
    {
        var (before, after) = (pull.Track.LastOrDefault(t => t.T <= time), pull.Track.FirstOrDefault(t => t.T > time));
        if (before == null || after == null || after.T - before.T > 1) return null;
        var share = (float)((time - before.T) / (after.T - before.T));
        return before.At.Where(p => after.At.ContainsKey(p.Key)).ToDictionary(p => p.Key, p => Vector2.Lerp(p.Value, after.At[p.Key], share));
    }

    private void ArrowHits()
    {
        const float half = 5;
        foreach (var e in Landed(Arrow))
        {
            var who = Struck(e);
            if (who.Length == 0) continue;
            var most = e.Angle is { } angle ? who.Where(e.Positions.ContainsKey).Select(p => half - FromLine(e.Positions[p], e.Source, angle)).DefaultIfEmpty(0).Max() : 0;
            Add(e.T, Sureness.Sure, who, "p2-arrow", $"{Names(who)} stood in the arrow line", $"{Nicks(who)} stood in the arrow line", $"after the tethers go out, step {(most > 1 ? $"at least {most:0}y further " : "")}into Omega-M's hitbox. If the line runs through the middle, sideways along it");
        }
    }

    /// <summary>Beyond Defense goes to one of the two closest to the shield clone, which should be the tanks. Whoever got it stays out of the stack 3 seconds later.</summary>
    private void ShieldBash()
    {
        if (Landed(BeyondDefense).FirstOrDefault() is not { } bash || !players.ContainsKey(bash.MainTarget)) return;
        var target = bash.MainTarget;
        var others = Struck(bash).Where(p => p != target).ToArray();
        var tanks = players.Keys.Where(p => Role(p) == 'T' && Alive(p, bash.T) && bash.Positions.ContainsKey(p)).ToList();
        if (Role(target) != 'T' && bash.Positions.TryGetValue(target, out var spot))
        {
            float Gap(uint id) => Vector2.Distance(bash.Positions[id], bash.Source);
            var late = tanks.Where(p => Gap(p) > Gap(target)).ToArray();
            // It takes one of the two closest, so a single tank can't keep it off the others.
            if (tanks.Count < 2) Add(bash.T, Sureness.Sure, [], "p2-bash-dead", $"{(tanks.Count == 0 ? "no tank was" : "only one tank was")} alive to bait Beyond Defense, so it hit {Who(target)}", $"Beyond Defense hit {Nick(target)}, {(tanks.Count == 0 ? "no tank" : "only one tank")} alive", "");
            else if (Vector2.Distance(spot, Center) > 4) Add(bash.T, Sureness.Likely, [target], "p2-bash", $"{Who(target)} stood {Vector2.Distance(spot, Center):0}y out of the middle and was one of the two closest to the shield clone, so Beyond Defense hit {(target == pull.Me ? "you" : "them")}", $"{Nick(target)} pulled Beyond Defense", "stack in the exact middle, only the tanks go towards the shield clone");
            else if (late.Length > 0) Add(bash.T, Sureness.Likely, late, "p2-bash", $"{Names(late)} stood farther from the shield clone than {Who(target)}, so Beyond Defense hit {Who(target)}", $"{Nicks(late)} didn't bait Beyond Defense", "stand about 7y from the middle, towards the shield clone");
        }
        else if (Role(target) == 'T' && others.Length > 0 && bash.Positions.TryGetValue(target, out var tank))
        {
            // The group belongs in the middle, the tanks about 7 yalms out and not next to each other.
            var strays = others.Where(p => Role(p) != 'T' && bash.Positions.TryGetValue(p, out var at) && Vector2.Distance(at, Center) > 3).ToArray();
            var both = others.Where(p => Role(p) == 'T').Append(target).ToArray();
            if (Vector2.Distance(tank, Center) < 6 && others.Any(p => Role(p) != 'T')) Add(bash.T, Sureness.Likely, [target], "p2-bash-near", $"{Who(target)} baited Beyond Defense only {Vector2.Distance(tank, Center):0}y from the middle and it hit {Names(others)}", $"{Nick(target)} baited Beyond Defense too close to the group", "stand about 7y from the middle, towards the shield clone");
            else if (strays.Length > 0) Add(bash.T, Sureness.Likely, strays, "p2-bash-near", $"{Names(strays)} stood too close to {Who(target)} at Beyond Defense", $"{Nicks(strays)} too close to {Own(target)} Beyond Defense", "stack in the exact middle");
            else if (both.Length == 2) Add(bash.T, Sureness.Unsure, both, "p2-bash-near", $"{Names(both)} baited Beyond Defense too close together", $"{Nicks(both)} too close together at Beyond Defense", "one tank front left, one front right of the shield clone, more than 5y apart");
        }

        if (Landed(PilePitch).FirstOrDefault(e => e.T > bash.T && e.T < bash.T + 5) is not { } pile) return;
        var stack = Struck(pile);
        if (others.Length == 0 && stack.Contains(target))
            Add(pile.T, Sureness.Sure, [target], "p2-ruin", $"{Who(target)} {Was(target)} hit by Beyond Defense and then also by the stack, the second one kills", $"{Nick(target)} took Beyond Defense and the stack", "after Beyond Defense on you, walk around the group and stay 10y away from it");
        var missing = players.Keys.Where(p => p != target && !others.Contains(p) && !stack.Contains(p) && Alive(p, pile.T + 0.3) && pile.Positions.ContainsKey(p)).ToArray();
        if (missing.Length is > 0 and < 5) Add(pile.T, Sureness.Likely, missing, "p2-pile", $"{Names(missing)} {(missing.Length == 1 ? Was(missing[0]) : "were")} not in the stack after Beyond Defense", $"{Nicks(missing)} missing from the last stack", "stack in the exact middle, flares too");
    }

    private List<(uint A, uint B)> SymbolPairs(double at)
    {
        var track = pull.Track.LastOrDefault(t => t.T <= at + 0.3 && t.T > at - 2 && t.Tethers?.Any(x => x.Id == SymbolTether) == true);
        return track?.Tethers!.Where(x => x.Id == SymbolTether && players.ContainsKey(x.From) && players.ContainsKey(x.To))
            .Select(x => (Math.Min(x.From, x.To), Math.Max(x.From, x.To))).Distinct().ToList() ?? [];
    }

    private void SymbolTethers(List<PullEffect> hits, List<(uint A, uint B)> pairs, bool far, bool stack, HashSet<uint>? explained = null)
    {
        const float min = 20, max = 26, farMin = 35;
        var (t, at) = (hits[0].T, hits[0].Positions);
        var when = stack ? "stacks" : "fire spread";
        // Spots of the strat, as distance from the middle; for mid at the spread from the line between the middle and the eye.
        var goal = far ? 18.5f : stack ? 16.5f : 11.5f;
        var eye = Eye(t);
        var gaps = stack ? Gaps(t) : null;
        int Gap(Vector2 p) => gaps == null || Vector2.Distance(p, Center) < 10 ? -1 : Enumerable.Range(0, 3).MinBy(i => Vector2.Distance(p, gaps[i]));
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
                if (explained?.Contains(a) == true) continue;
                if (distance < 10) { Both("you two stood in the same stack, one of you had to swap"); continue; }
                // Left and right are too far apart for mid, everything else too close for far.
                if (Gap(pa) is >= 0 and var one && Gap(pb) is >= 0 and var two && (far ? one + two != 2 : one != two && one + two == 2))
                {
                    Both(far ? "far: one of you goes left, the other right of the Omega-M between two others" : "mid: one of you goes left of the Omega-M between two others, the other opposite of it");
                    continue;
                }
            }
            else if (!far && eye is { } e)
            {
                float Side(Vector2 p) => FromEye(p, e).Right;
                if (Side(pa) * Side(pb) > 0 && Math.Min(Math.Abs(Side(pa)), Math.Abs(Side(pb))) > 3) { Both("you two were on the same side of the eye line, one of you had to swap"); continue; }
                if (Math.Abs(FromEye(pa, e).Ahead - FromEye(pb, e).Ahead) > 5) { Both("stand level with each other, one row per symbol seen from the eye"); continue; }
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
