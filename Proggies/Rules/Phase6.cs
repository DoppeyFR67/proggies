using System.Numerics;

namespace Proggies;

/// <summary>The Omega Protocol, phase 6: Alpha Omega.</summary>
public sealed partial class PullAnalyzer
{
    internal static readonly Dictionary<string, string> Phase6Labels = new()
    {
        ["p6-arrow"] = "P6 Cosmo Arrow", ["p6-exa"] = "P6 exaflare", ["p6-puddle"] = "P6 puddle", ["p6-puddle-drop"] = "P6 puddle away from the group",
        ["p6-dive-near"] = "P6 baited a tankbuster", ["p6-dive-far"] = "P6 tank too far out for Cosmo Dive", ["p6-dive-clip"] = "P6 in a tankbuster", ["p6-dive-stack"] = "P6 missing from the Cosmo Dive stack", ["p6-dive-tanks"] = "P6 tanks too close together",
        ["p6-auto-far"] = "P6 baited an auto-attack", ["p6-auto-tank"] = "P6 OT not the furthest",
        ["p6-cannon-spot"] = "P6 Wave Cannon spot", ["p6-cannon-close"] = "P6 too close for Wave Cannon", ["p6-line-missing"] = "P6 missing from the Wave Cannon stack", ["p6-line-front"] = "P6 in front of the tanks", ["p6-line-tank"] = "P6 tank not in front",
        ["p6-meteor-spot"] = "P6 meteor spread spot", ["p6-meteor-close"] = "P6 too close for the meteor spread", ["p6-meteor-stack"] = "P6 missing from the meteor stack", ["p6-flare"] = "P6 flare too close",
        ["p6-comets"] = "P6 no LB3 on the meteors", ["p6-tank-lb"] = "P6 no tank LB3", ["p6-tank-lb-late"] = "P6 tank LB3 too late", ["p6-healer-lb"] = "P6 no healer LB3", ["p6-healer-lb-early"] = "P6 healer LB3 too early",
    };

    private const uint CosmoMemory = 31649, ArrowCast = 31650, ArrowFirst = 31651, ArrowRest = 31652, DiveCast = 31654, DiveBuster = 31655, DiveStack = 31656, CannonCast = 31657, CannonLine = 31658, CannonSpread = 31659,
        ExaCast = 31660, ExaFirst = 31661, ExaRest = 31662, ExaPuddle = 31663, MeteorCast = 31664, MeteorPuddle = 31666, MeteorStack = 31667, MeteorFlare = 31668, MeteorCrash = 31669, MagicNumber = 31670, FinalEnrage = 31648, MeteorSpread = 32699, FlashGale = 32223;
    private const uint MagicNumberDebuff = 3532;
    private static readonly uint[] TankLb = [199, 4240, 4241, 17105], HealerLb = [208, 4247, 4248, 24859], CasterLb = [205, 4246, 7862, 34867], RangedLb = [4244, 4245, 17106], MeleeLb = [202, 4242, 4243, 7861, 24858, 34866];
    private static readonly string[] WindsP6 = ["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"];

    // LPDU spots, in degrees clockwise from north.
    private static readonly Dictionary<string, float> CannonSpots = new() { ["MT"] = 0, ["R2"] = 45, ["OT"] = 90, ["M2"] = 135, ["H2"] = 180, ["M1"] = 225, ["H1"] = 270, ["R1"] = 315 };
    /// <summary>During the second arrows two players share a cardinal, one on each side of the line.</summary>
    private static readonly Dictionary<string, (float Angle, string Where)> ArrowCannonSpots = new()
    {
        ["MT"] = (340, "north, on the west side of the line"), ["OT"] = (20, "north, on the east side of the line"), ["R2"] = (70, "east, on the north side of the line"), ["M2"] = (110, "east, on the south side of the line"),
        ["H2"] = (160, "south, on the east side of the line"), ["H1"] = (200, "south, on the west side of the line"), ["M1"] = (250, "west, on the south side of the line"), ["R1"] = (290, "west, on the north side of the line"),
    };
    private static readonly Dictionary<string, float> MeteorSpots = new() { ["R1"] = 0, ["R2"] = 45, ["H2"] = 90, ["M2"] = 135, ["OT"] = 180, ["M1"] = 225, ["H1"] = 270, ["MT"] = 315 };

    private void Phase6()
    {
        explains[ArrowFirst] = explains[ArrowRest] = ["p6-arrow"];
        explains[ExaFirst] = explains[ExaRest] = ["p6-exa"];
        explains[ExaPuddle] = explains[MeteorPuddle] = ["p6-puddle"];
        explains[DiveBuster] = explains[DiveStack] = ["p6-dive"];
        explains[FlashGale] = ["p6-auto"];
        explains[CannonSpread] = ["p6-cannon"];
        explains[CannonLine] = ["p6-line"];
        explains[MeteorSpread] = ["p6-meteor-spot", "p6-meteor-close"];
        explains[MeteorStack] = explains[MeteorFlare] = ["p6-meteor-stack", "p6-flare"];
        explains[MeteorCrash] = ["p6-comets"];
        explains[CosmoMemory] = explains[MagicNumber] = ["p6-tank-lb"];
        explains[FinalEnrage] = ["p6-enrage"];
        nobodysFault.UnionWith(["p6-cannon-close", "p6-meteor-close", "p6-dive-tanks", "p6-tank-lb", "p6-healer-lb"]);

        Phase6Stages();
        foreach (var set in BurstsP6(8, ArrowFirst, ArrowRest)) Arrows(set);
        foreach (var hits in BurstsP6(0.5, ExaFirst, ExaRest))
            if (StruckP6(hits) is { Length: > 0 } hit)
                Add(hits[0].T, Sureness.Sure, hit, "p6-exa", $"{Names(hit)} got hit by an exaflare", $"exaflare hit {Nicks(hit)}", "start one marker behind the first exaflare, then walk the way the others came up");
        foreach (var set in BurstsP6(0.8, ExaPuddle)) Puddles(set, 3, 6, "walk 8y after every puddle, together with the group");
        foreach (var set in BurstsP6(0.8, MeteorPuddle)) Puddles(set, 4, 10, "run out to your spot right away, 14y from the middle");
        foreach (var set in BurstsP6(1.2, DiveBuster, DiveStack)) Dive(set);
        foreach (var set in BurstsP6(0.6, FlashGale)) Autos(set);
        foreach (var set in BurstsP6(0.6, CannonSpread)) CannonSpreads(set);
        foreach (var e in pull.Effects.Where(e => e.Action == CannonLine).ToList()) CannonStack(e);
        foreach (var set in BurstsP6(0.6, MeteorSpread)) MeteorSpreads(set);
        foreach (var set in BurstsP6(1.2, MeteorStack, MeteorFlare)) Flares(set);
        foreach (var set in BurstsP6(2, MeteorCrash)) Crash(set[0]);
        var big = BurstsP6(2, CosmoMemory);
        if (big.Count > 0) TankLimitBreak(big[0][0], "Cosmo Memory", 0);
        var numbers = BurstsP6(2, MagicNumber);
        for (var i = 0; i < numbers.Count; i++)
        {
            TankLimitBreak(numbers[i][0], $"Magic Number {i + 1}", i);
            HealerLimitBreak(numbers[i][0].T, i);
        }
        foreach (var e in pull.Effects.Where(e => e.Action == FinalEnrage && e.Hits.Length > 0).Take(1))
            Add(e.T, Sureness.Sure, [], "p6-enrage", "the boss was still alive when the last cast finished", "enrage, the boss lived too long", "");
    }

    /// <summary>Effects of these attacks in order, split where nothing happened for longer than the gap.</summary>
    private List<List<PullEffect>> BurstsP6(double gap, params uint[] actions)
    {
        var sets = new List<List<PullEffect>>();
        foreach (var e in pull.Effects.Where(e => actions.Contains(e.Action)).OrderBy(e => e.T))
            if (sets.Count == 0 || e.T - sets[^1][^1].T > gap) sets.Add([e]);
            else sets[^1].Add(e);
        return sets;
    }

    private void Phase6Stages()
    {
        // Added first, so every real mechanic goes over it.
        foreach (var set in BurstsP6(6, FlashGale)) stages.Add((set[0].T - 1.5, set[^1].T + 1.5, "P6 AUTOS"));
        var names = new Dictionary<uint, (string Name, double Length)>
        {
            [CosmoMemory] = ("COSMO MEMORY", 8), [ArrowCast] = ("ARROWS", 23.5), [DiveCast] = ("COSMO DIVE", 10), [ExaCast] = ("EXAFLARES", 25), [CannonCast] = ("WAVE CANNON", 13),
            [MeteorCast] = ("METEOR", 32), [MagicNumber] = ("MAGIC NUMBER", 14.5), [FinalEnrage] = ("ENRAGE", 20),
        };
        var seen = new Dictionary<uint, double>();
        var count = new Dictionary<uint, int>();
        foreach (var c in pull.Casts.Where(c => names.ContainsKey(c.Action)).OrderBy(c => c.T))
        {
            if (seen.TryGetValue(c.Action, out var last) && c.T - last < 10) continue; // the same one seen twice
            seen[c.Action] = c.T;
            count[c.Action] = count.GetValueOrDefault(c.Action) + 1;
            var (name, length) = names[c.Action];
            stages.Add((c.T, c.T + length, $"P6 {name}{(count[c.Action] > 1 ? $" {count[c.Action]}" : "")}"));
        }
    }

    private uint[] StruckP6(IEnumerable<PullEffect> hits) => [.. hits.SelectMany(e => e.Hits).Select(h => h.Id).Where(players.ContainsKey).Distinct()];
    private List<uint> LivingP6(PullEffect e) => [.. players.Keys.Where(p => e.Positions.ContainsKey(p) && Alive(p, e.T))];
    private static float OutP6(Vector2 at) => Vector2.Distance(at, Center);
    /// <summary>Degrees clockwise from north.</summary>
    private static float BearingP6(Vector2 at) => (float)((Math.Atan2(at.X - Center.X, Center.Y - at.Y) * 180 / Math.PI + 360) % 360);
    private static float ApartP6(float a, float b) => Math.Abs((a - b + 540) % 360 - 180);
    private static string WayP6(float bearing) => WindsP6[(int)MathF.Round(bearing / 45) % 8];

    /// <summary>Where most of them stand; a few strays do not move it.</summary>
    private static Vector2 CrowdP6(PullEffect e, List<uint> who)
    {
        static float Middle(IEnumerable<float> values) { var v = values.Order().ToList(); return v[v.Count / 2]; }
        return new(Middle(who.Select(p => e.Positions[p].X)), Middle(who.Select(p => e.Positions[p].Y)));
    }

    /// <summary>
    /// The lines come every two seconds. Which tiles are safe follows from whether the first ones went through the middle or along the outside.
    /// </summary>
    private void Arrows(List<PullEffect> set)
    {
        var first = set.FirstOrDefault(e => e.Action == ArrowFirst);
        var opening = first == null ? [] : set.Where(e => e.Action == ArrowFirst && e.T < first.T + 1).ToList();
        // A line through the middle starts at a wall, exactly on a cardinal.
        var middle = opening.Any(e => Math.Min(Math.Abs(e.Source.X - 100), Math.Abs(e.Source.Y - 100)) < 2 && OutP6(e.Source) > 15);
        var outside = opening.Any(e => Math.Abs(e.Source.X - 100) is > 10 and < 30 && Math.Abs(e.Source.Y - 100) is > 10 and < 30);
        string[]? steps = middle == outside ? null : middle
            ? ["start off the cross, on a diagonal", "go IN right after the first hit", "stay IN for a second hit", "go OUT", "stay OUT", "SIDESTEP next to the line, still out", "go IN", "stay IN"]
            : ["start inside, on a diagonal", "go OUT right after the first hit", "stay OUT for a second hit", "go IN", "SIDESTEP next to the line and out", "go IN", "stay IN"];
        var all = middle ? "in, wait, out, wait, sidestep, in" : "out, wait, in, sidestep, in";
        foreach (var hits in set.Where(e => e.Hits.Length > 0).GroupBy(e => first == null ? (int)Math.Round(e.T) : (int)Math.Round((e.T - first.T) / 2.005)))
        {
            if (StruckP6(hits) is not { Length: > 0 } hit) continue;
            var step = first != null && steps != null && hits.Key >= 0 && hits.Key < steps.Length ? steps[hits.Key] : null;
            Add(hits.First().T, Sureness.Sure, hit, "p6-arrow", $"{Names(hit)} got hit by a Cosmo Arrow{(step == null ? "" : $", line {hits.Key + 1}")}", $"arrow{(step == null ? "" : $" {hits.Key + 1}")} hit {Nicks(hit)}",
                step == null ? "wait for each line to pass, then step onto the tiles it just hit" : $"{step} ({all})");
        }
    }

    /// <summary>A puddle lands where somebody stood when its cast began. Dropped away from the group it can catch people who moved correctly.</summary>
    private void Puddles(List<PullEffect> set, double cast, float radius, string tip)
    {
        var hit = StruckP6(set);
        if (hit.Length == 0) return;
        var t = set[0].T;
        var then = Where(t - cast);
        var strays = new List<uint>();
        var excused = new HashSet<uint>();
        if (then != null)
        {
            var alive = then.Keys.Where(p => players.ContainsKey(p) && Alive(p, t - cast)).ToList();
            foreach (var victim in hit)
            {
                var by = set.Where(e => e.Hits.Any(h => h.Id == victim)).ToList();
                var owners = by.Select(e => alive.OrderBy(p => Vector2.Distance(then[p], e.Place ?? e.Source)).FirstOrDefault()).Distinct().ToList();
                // Only when none of the puddles that hit came from the group.
                if (alive.Count < 5 || owners.Contains(victim) || !by.All(e => alive.Count(p => Vector2.Distance(then[p], e.Place ?? e.Source) < radius) == 1)) continue;
                excused.Add(victim);
                strays.AddRange(owners.Where(o => o != 0 && !strays.Contains(o)));
            }
        }
        var slow = hit.Where(p => !excused.Contains(p)).ToArray();
        if (slow.Length > 0) Add(t, Sureness.Sure, slow, "p6-puddle", $"{Names(slow)} did not leave the puddles in time", $"puddle hit {Nicks(slow)}", tip);
        if (strays.Count > 0) Add(t, Sureness.Likely, [.. strays], "p6-puddle-drop", $"{Names(strays)} dropped a puddle away from the group and it hit {Names(excused)}", $"{Nicks(strays)} dropped a puddle on {Nicks(excused)}", "stay in the group until the puddle locks on");
    }

    /// <summary>The two closest players get a tankbuster each (8y), the furthest gets a stack (6y) for everybody but the tanks.</summary>
    private void Dive(List<PullEffect> set)
    {
        // Tanks stand about 8y out. The group is 12y out for the first dive but only 10y for the second, so in between nobody is clearly wrong.
        const float ring = 10.5f, close = 9;
        var busters = set.Where(e => e.Action == DiveBuster && players.ContainsKey(e.MainTarget)).ToList();
        var stack = set.FirstOrDefault(e => e.Action == DiveStack);
        var tanks = players.Keys.Where(p => Role(p) == 'T' && Alive(p, set[0].T) && set[0].Positions.ContainsKey(p)).ToList();
        if (tanks.Count == 2)
        {
            foreach (var e in busters.Where(e => Role(e.MainTarget) != 'T' && e.Positions.ContainsKey(e.MainTarget)))
            {
                var bait = e.MainTarget;
                var near = OutP6(e.Positions[bait]);
                if (near < close) Add(e.T, Sureness.Likely, [bait], "p6-dive-near", $"{Who(bait)} {Was(bait)} only {near:0}y from the middle and got a Cosmo Dive tankbuster", $"{Nick(bait)} baited a tankbuster, only {near:0}y out", "stand on the edge of the boss, 12y from the middle");
                foreach (var tank in tanks.Where(p => busters.All(b => b.MainTarget != p) && OutP6(e.Positions[p]) > ring))
                    Add(e.T, Sureness.Likely, [tank], "p6-dive-far", $"{Who(tank)} {Was(tank)} {OutP6(e.Positions[tank]):0}y from the middle, so the Cosmo Dive tankbuster went to {Who(bait)}", $"{Nick(tank)} too far out, tankbuster went to {Nick(bait)}", "stand inside the boss, 8y from the middle");
            }
            if (stack != null && tanks.Contains(stack.MainTarget) && stack.Positions.TryGetValue(stack.MainTarget, out var far) && OutP6(far) > ring)
                Add(stack.T, Sureness.Likely, [stack.MainTarget], "p6-dive-far", $"{Who(stack.MainTarget)} {Was(stack.MainTarget)} the furthest ({OutP6(far):0}y out) and got the Cosmo Dive stack", $"{Nick(stack.MainTarget)} was the furthest and got the stack", "stand inside the boss, 8y from the middle");
        }
        // Each tankbuster has to hit one player only.
        foreach (var e in busters.Where(e => Role(e.MainTarget) == 'T'))
        {
            var others = e.Hits.Select(h => h.Id).Where(p => p != e.MainTarget && players.ContainsKey(p) && e.Positions.ContainsKey(p)).ToList();
            if (others.Any(p => Role(p) == 'T') && !mistakes.Any(m => m.Kind == "p6-dive-tanks" && Math.Abs(m.T - e.T) < 1))
                Add(e.T, Sureness.Sure, [.. tanks], "p6-dive-tanks", $"{Names(tanks)} stood too close together for the Cosmo Dive tankbusters", $"{Nicks(tanks)} too close for the tankbusters", "MT left, OT right, at least 9y apart");
            var clipped = others.Where(p => Role(p) != 'T' && busters.All(b => b.MainTarget != p)).ToList();
            if (clipped.Count == 0 || stack == null || !e.Positions.TryGetValue(e.MainTarget, out var tank)) continue;
            var crowd = CrowdP6(stack, LivingP6(stack).Where(p => Role(p) != 'T').DefaultIfEmpty(clipped[0]).ToList());
            var loose = clipped.Where(p => Vector2.Distance(e.Positions[p], crowd) > 6).ToList();
            if (loose.Count == clipped.Count) Add(e.T, Sureness.Likely, [.. loose], "p6-dive-clip", $"{Names(loose)} stood in {Whose(e.MainTarget)} Cosmo Dive tankbuster", $"{Nicks(loose)} stood in a tankbuster", "stay with the stack");
            else if (Vector2.Distance(tank, crowd) < 10) Add(e.T, Sureness.Likely, [e.MainTarget], "p6-dive-clip", $"{Whose(e.MainTarget)} Cosmo Dive tankbuster hit {Names(clipped)}", $"{Own(e.MainTarget)} tankbuster hit the group", "go to the other side of the boss, away from the group");
        }
        if (stack != null) MissingP6(stack, [.. LivingP6(stack).Where(p => Role(p) != 'T' && busters.All(b => b.MainTarget != p))], "p6-dive-stack", "the Cosmo Dive stack", "stack on the edge of the boss, across from the tanks");
    }

    /// <summary>
    /// Everybody in the list belongs in this stack. When most of them are missing, the marked player was in the wrong place instead.
    /// </summary>
    private void MissingP6(PullEffect e, List<uint> group, string kind, string what, string tip)
    {
        var hit = e.Hits.Select(h => h.Id).ToHashSet();
        var absent = group.Where(p => !hit.Contains(p)).ToList();
        if (absent.Count == 0 || group.Count < 3) return;
        var crowd = CrowdP6(e, group);
        float Away(uint p) => Vector2.Distance(e.Positions[p], crowd);
        // Nobody in an odd place means the recording cannot tell, so it stays silent.
        var wrong = absent.Count * 2 > group.Count ? group.Where(p => hit.Contains(p) && Away(p) > 8).ToList() : absent.Where(p => Away(p) > 4).ToList();
        if (wrong.Count == 0 || wrong.Count * 2 > group.Count) return;
        Add(e.T, Sureness.Likely, [.. wrong], kind, $"{Names(wrong)} {(wrong.Count == 1 ? Was(wrong[0]) : "were")} not with the group for {what}, it only hit {hit.Count}", $"{Nicks(wrong)} missing from {what}", tip);
    }

    /// <summary>One hit goes to the highest aggro, one to whoever is furthest out. Each hits 5y around, and a second one within two seconds hurts a lot.</summary>
    private void Autos(List<PullEffect> set)
    {
        var e = set[0];
        var living = LivingP6(e);
        var tanks = living.Where(p => Role(p) == 'T').ToList();
        if (tanks.Count != 2 || living.Count < 3) return;
        var furthest = living.MaxBy(p => OutP6(e.Positions[p]));
        var targets = set.Select(x => x.MainTarget).ToList();
        if (Role(furthest) != 'T' && targets.Contains(furthest))
        {
            var off = tanks.MaxBy(p => OutP6(e.Positions[p]));
            var (his, tank) = (OutP6(e.Positions[furthest]), OutP6(e.Positions[off]));
            if (his > 14) Add(e.T, Sureness.Likely, [furthest], "p6-auto-far", $"{Who(furthest)} {Was(furthest)} the furthest out ({his:0}y) and got the auto-attack for the OT", $"{Nick(furthest)} stood further out than the OT", "stay inside the boss until both autos are gone");
            else if (tank < 13.5f) Add(e.T, Sureness.Likely, [off], "p6-auto-tank", $"no tank was the furthest out, so an auto-attack hit {Who(furthest)}; {Who(off)} {Was(off)} {tank:0}y out", $"{Nick(off)} not far enough out, auto hit {Nick(furthest)}", "one tank stands outside the boss, 15y from the middle");
        }
        else if (targets.Count == 2 && targets[0] == targets[1] && tanks.Contains(targets[0]) && targets[0] == furthest)
        {
            var other = tanks.First(p => p != furthest);
            if (OutP6(e.Positions[other]) < 13.5f) Add(e.T, Sureness.Likely, [other], "p6-auto-tank", $"both auto-attacks hit {Who(furthest)}, because {Who(other)} {Was(other)} not the furthest", $"both autos hit {Nick(furthest)}", "the tank without aggro stands furthest out, 15y from the middle");
        }
    }

    /// <summary>An 8y wide line at everybody, four at a time. Two of them on one player kill.</summary>
    private void CannonSpreads(List<PullEffect> set)
    {
        var second = pull.Effects.Any(e => e.Action is ArrowFirst or ArrowRest && Math.Abs(e.T - set[0].T) < 8);
        foreach (var e in set.Where(e => e.Hits.Length > 1))
        {
            var hit = e.Hits.Select(h => h.Id).Where(p => players.ContainsKey(p) && e.Positions.ContainsKey(p)).ToList();
            if (hit.Count < 2) continue;
            (float Angle, string Name) Spot(uint p) => second ? ArrowCannonSpots.GetValueOrDefault(spots[p], (-1, "")) : CannonSpots.TryGetValue(spots[p], out var a) ? (a, WayP6(a)) : (-1, "");
            var wrong = hit.Where(p => Spot(p).Angle >= 0 && ApartP6(BearingP6(e.Positions[p]), Spot(p).Angle) > 20).ToList();
            SpreadP6(e, hit, wrong, p => $"your spot is {Spot(p).Name}", "p6-cannon-spot", "p6-cannon-close", "the Wave Cannon lines", second ? "stand right next to your line, two players per side" : "one player per marker");
        }
    }

    /// <summary>Two circles of 5y per player. One healer may stand in the middle.</summary>
    private void MeteorSpreads(List<PullEffect> set)
    {
        foreach (var e in set.Where(e => e.Hits.Length > 1))
        {
            var hit = e.Hits.Select(h => h.Id).Where(p => players.ContainsKey(p) && e.Positions.ContainsKey(p)).ToList();
            if (hit.Count < 2) continue;
            var inside = hit.Where(p => Role(p) == 'H' && OutP6(e.Positions[p]) < 6).ToList();
            var wrong = inside.Count > 1 ? [] : hit.Where(p => !inside.Contains(p) && MeteorSpots.TryGetValue(spots[p], out var a) && (OutP6(e.Positions[p]) < 7 || ApartP6(BearingP6(e.Positions[p]), a) > 20)).ToList();
            SpreadP6(e, hit, wrong, p => $"your spot is {WayP6(MeteorSpots[spots[p]])}, 14y out", "p6-meteor-spot", "p6-meteor-close", "the meteor spread", inside.Count > 1 ? "only one healer goes to the middle" : "keep 6y to everybody, 14y from the middle");
        }
    }

    /// <summary>Names the one who was not on their own spot, or everybody when that does not explain it.</summary>
    private void SpreadP6(PullEffect e, List<uint> hit, List<uint> wrong, Func<uint, string> tip, string spot, string close, string what, string both)
    {
        if (wrong.Count is 1 && !guessed.Contains(wrong[0]))
        {
            var others = hit.Where(p => p != wrong[0]).ToList();
            Add(e.T, Sureness.Likely, [wrong[0]], spot, $"{Who(wrong[0])} {Was(wrong[0])} not on their spot for {what} and overlapped with {Names(others)}", $"{Nick(wrong[0])} on the wrong spot, overlapped {Nicks(others)}", tip(wrong[0]));
        }
        else if (!mistakes.Any(m => m.Kind == close && Math.Abs(m.T - e.T) < 0.6 && hit.All(m.Who.Contains)))
            Add(e.T, wrong.Count > 0 ? Sureness.Unsure : Sureness.Likely, [.. hit.Order()], close, $"{Names(hit.Order())} stood too close together for {what}", $"{Nicks(hit.Order())} too close for {what}", both);
    }

    /// <summary>A line through everybody. The two at the front take several times the damage, so both tanks belong there.</summary>
    private void CannonStack(PullEffect e)
    {
        var living = LivingP6(e);
        MissingP6(e, living, "p6-line-missing", "the Wave Cannon stack", "stack south right after the second lines");
        var tanks = living.Where(p => Role(p) == 'T').ToList();
        var hit = living.Where(p => e.Hits.Any(h => h.Id == p)).ToList();
        if (tanks.Count != 2 || !tanks.All(hit.Contains) || hit.Count < 5) return;
        var middle = CrowdP6(e, hit) - Center;
        var ahead = e.Angle is { } turn ? new Vector2(MathF.Sin(turn), MathF.Cos(turn)) : Vector2.Normalize(middle);
        if (Vector2.Dot(ahead, middle) <= 0) return; // the angle does not fit where they stood
        float Depth(uint p) => Vector2.Dot(e.Positions[p] - Center, ahead);
        var front = hit.OrderBy(Depth).Take(2).ToList();
        foreach (var p in front.Where(p => Role(p) != 'T'))
        {
            var tank = tanks.Where(x => !front.Contains(x)).MaxBy(Depth);
            var by = Depth(tank) - Depth(p);
            if (tank == 0 || by < 0.7f) continue; // too close to call, places are read a moment after the hit
            var rest = hit.Where(x => x != p && Role(x) != 'T').Select(Depth).Order().ToList();
            if (rest[rest.Count / 2] - Depth(p) > 2) Add(e.T, Sureness.Likely, [p], "p6-line-front", $"{Who(p)} stood {by:0.0}y in front of {Who(tank)} in the Wave Cannon stack", $"{Nick(p)} stood in front of the tanks", "stand behind both tanks, 10y from the middle");
            else if (!mistakes.Any(m => m.Kind == "p6-line-tank" && m.T == e.T && m.Who.Contains(tank))) Add(e.T, Sureness.Likely, [tank], "p6-line-tank", $"{Who(tank)} {Was(tank)} not at the front of the Wave Cannon stack, {Who(p)} {Was(p)}", $"{Nick(tank)} not in front for the stack", "stand in front of the group, 6y from the middle");
        }
    }

    /// <summary>Three flares that hurt less the further they are away, and a stack for the other five.</summary>
    private void Flares(List<PullEffect> set)
    {
        const float close = 18;
        var flares = set.Where(e => e.Action == MeteorFlare && players.ContainsKey(e.MainTarget) && e.Positions.ContainsKey(e.MainTarget)).DistinctBy(e => e.MainTarget).ToList();
        var marked = flares.Select(e => e.MainTarget).ToList();
        var astray = new HashSet<uint>();
        if (set.FirstOrDefault(e => e.Action == MeteorStack) is { } stack && marked.Count == 3)
        {
            var group = LivingP6(stack).Where(p => !marked.Contains(p)).ToList();
            if (group.Count > 2) astray = [.. group.Where(p => Vector2.Distance(stack.Positions[p], CrowdP6(stack, group)) > 6)];
            var south = marked.Any(p => spots[p] == "R1");
            MissingP6(stack, group, "p6-meteor-stack", "the meteor stack", $"no flare on you: stack {(south ? "south, because R1 has a flare" : "north with R1")}");
        }
        foreach (var e in flares)
        {
            var at = e.Positions[e.MainTarget];
            // Somebody who is lost between the stack and the flares does not make it the flare's fault.
            var near = LivingP6(e).Where(p => p != e.MainTarget && !astray.Contains(p) && Vector2.Distance(e.Positions[p], at) < close).ToList();
            if (near.Count == 0) continue;
            if (OutP6(at) < 15 && spots[e.MainTarget] != "R1") // R1 cannot move during the limit break
                Add(e.T, Sureness.Likely, [e.MainTarget], "p6-flare", $"{Whose(e.MainTarget)} flare was only {Vector2.Distance(e.Positions[near.MinBy(p => Vector2.Distance(e.Positions[p], at))], at):0}y from {Names(near)}", $"{Own(e.MainTarget)} flare too close to {Nicks(near)}", "take the flare to the wall, on a side without the group");
            else if (near.Where(marked.Contains).ToList() is { Count: > 0 } same && !mistakes.Any(m => m.Kind == "p6-flare" && Math.Abs(m.T - e.T) < 1))
                Add(e.T, Sureness.Unsure, [e.MainTarget, .. same], "p6-flare", $"{Names([e.MainTarget, .. same])} took their flares to the same side", $"flares on the same side: {Nicks([e.MainTarget, .. same])}", "one flare per side: east, west, and south or north");
        }
    }

    /// <summary>Whether actions of this player were recorded before this time and the recording was still going, so a missing one means it was not used.</summary>
    private bool ActingP6(uint id, double t) => pull.Acts.Any(a => a.Who == id && a.T <= t && a.T > t - 25) && pull.Acts.Any(a => Math.Abs(a.T - t) < 3);
    /// <summary>Alive the whole phase. A death takes the free limit break away, and then the death is the reason.</summary>
    private bool UnbrokenP6(uint id, double t)
    {
        var start = pull.Effects.FirstOrDefault(e => e.Action == CosmoMemory)?.T ?? t - 200;
        return Alive(id, t) && !pull.Deaths.Any(d => d.Id == id && d.T > start - 0.3 && d.T < t - 0.3);
    }
    private List<PullAct> UsedP6(uint[] actions, double from, double to) => [.. pull.Acts.Where(a => actions.Contains(a.Action) && a.T >= from && a.T <= to && players.ContainsKey(a.Who)).OrderBy(a => a.T)];
    private bool DeadlyP6(double from, double to) => pull.Sim || pull.Deaths.Any(d => d.T >= from && d.T <= to);

    /// <summary>The small ones fall about 20s after the cast, the two big ones 30s after it. Whatever is still alive then hits everybody.</summary>
    private void Crash(PullEffect e)
    {
        if (pull.Casts.LastOrDefault(c => c.Action == MeteorCast && c.T < e.T && c.T > e.T - 40) is not { } cast) return;
        var small = e.T - cast.T < 25;
        var (role, ids, what) = small ? ('C', CasterLb, "small meteors") : ('R', RangedLb, "two big meteors");
        var late = players.Keys.Where(p => Role(p) == role).ToList();
        // A melee LB3 after the cast started leaves the gauge empty, which is not the fault of whoever is next.
        if (UsedP6(MeleeLb, cast.T, e.T).Count > 0 || !small && UsedP6(CasterLb, cast.T, e.T) is var before && (before.Count == 0 || before[0].T > cast.T + 16)) return;
        if (late.Count != 1 || !UnbrokenP6(late[0], e.T) || !ActingP6(late[0], e.T) || UsedP6(ids, cast.T, e.T).Count > 0) return;
        Add(e.T, Sureness.Likely, [late[0]], "p6-comets", $"the {what} fell, because {Who(late[0])} did not use LB3", $"no LB3 from {Nick(late[0])} on the {what}", small ? "LB3 as soon as you stand on your spot, in the middle of the arena" : "LB3 from north to south right after the second spread");
    }

    /// <summary>Tank LB3 lasts 8 seconds. LPDU: one tank for Cosmo Memory and the first Magic Number, the other for the second.</summary>
    private void TankLimitBreak(PullEffect e, string what, int number)
    {
        var tanks = players.Keys.Where(p => Role(p) == 'T' && UnbrokenP6(p, e.T)).ToList();
        if (tanks.Count != 2 || tanks.Any(p => !ActingP6(p, e.T)) || !DeadlyP6(e.T - 0.5, e.T + 3)) return;
        var used = UsedP6(TankLb, e.T - 12, e.T + 3);
        if (used.Count == 0)
            Add(e.T, Sureness.Sure, [.. tanks], "p6-tank-lb", $"no tank used LB3 for {what}", $"no tank LB3 for {what}", number < 1 ? "the tank with the first LB3 presses it as soon as the cast starts" : "the tank who did not take the first one presses LB3 as soon as the cast starts");
        else if (used.All(u => u.T > e.T))
            Add(e.T, Sureness.Sure, [used[0].Who], "p6-tank-lb-late", $"{Whose(used[0].Who)} LB3 came {used[0].T - e.T:0.0}s after {what} hit", $"{Own(used[0].Who)} tank LB3 was too late for {what}", "press LB3 as soon as the cast starts");
    }

    /// <summary>The debuff kills after 6 seconds, only a healer LB3 removes it, and it has to be there already.</summary>
    private void HealerLimitBreak(double hit, int number)
    {
        var debuffs = pull.Statuses.Where(s => s.Id == MagicNumberDebuff && !s.Gone && s.T > hit - 0.5 && s.T < hit + 4).ToList();
        if (debuffs.Count == 0) return;
        var (on, all) = (debuffs.Min(s => s.T), debuffs.Max(s => s.T));
        var killed = pull.Deaths.Where(d => d.T > on + 4 && d.T < on + 9 && debuffs.Any(s => s.Who == d.Id)).Select(d => (double?)d.T).Min();
        var healers = players.Keys.Where(p => Role(p) == 'H' && UnbrokenP6(p, on + 4)).ToList();
        if (killed is not { } end || healers.Count != 2 || healers.Any(p => !ActingP6(p, end))) return;
        var used = UsedP6(HealerLb, hit - 6, end + 1);
        if (used.Count == 0)
            Add(end, Sureness.Sure, [.. healers], "p6-healer-lb", $"no healer used LB3 on the Magic Number {number + 1} debuff", $"no healer LB3 for Magic Number {number + 1}", number == 0 ? "H1 uses LB3 as soon as the debuff shows up" : "H2 uses LB3 as soon as the debuff shows up");
        else if (used.All(u => u.T < on - 0.3))
            Add(end, Sureness.Likely, [used[^1].Who], "p6-healer-lb-early", $"{Whose(used[^1].Who)} LB3 came {on - used[^1].T:0.0}s before the Magic Number debuff, so it removed nothing", $"{Own(used[^1].Who)} healer LB3 was too early", "wait until you see the debuff, then LB3");
    }
}
