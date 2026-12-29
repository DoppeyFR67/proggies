using System.Numerics;

namespace Proggies;

/// <summary>
/// The Omega Protocol, phase 4: Wave Cannon stacks and Blue Screen. LPDU: tanks, ranged, healers, melees from north to south,
/// one group west and one east. Everybody gets a line that hits again five seconds later, two players get a stack for the south.
/// Nobody has recorded this phase yet: ids and shapes are from the simulator, so every rule stays silent when something is missing.
/// </summary>
public sealed partial class PullAnalyzer
{
    internal static readonly Dictionary<string, string> Phase4Labels = new()
    {
        ["p4-spread"] = "P4 line spread, wrong spot", ["p4-spread-close"] = "P4 line spread, too close", ["p4-repeat"] = "P4 stood in a repeat line", ["p4-line-south"] = "P4 line through the stack spot",
        ["p4-swap"] = "P4 stack swap missed", ["p4-side"] = "P4 stacked on the wrong side", ["p4-missing"] = "P4 missing from stack", ["p4-late"] = "P4 stack not brought to the group", ["p4-both"] = "P4 hit by both stacks",
        ["p4-solo"] = "P4 died soloing a stack", ["p4-ring"] = "P4 hit by a ring",
    };

    private const uint P4CannonCast = 31617, P4Marker = 22393, P4Line = 31614, P4Stack = 31615, P4Repeat = 31616, P4RingFirst = 31567, P4RingLast = 31570;
    private const uint P4BlueCast = 31611, P4Blue = 31612, P4OmegaBase = 15717;
    private static readonly string[] P4Sides = ["west", "east"];
    /// <summary>Degrees clockwise from north, and how to say it.</summary>
    private static readonly Dictionary<string, (double Degrees, string Name)> P4Spots = new()
    {
        ["MT"] = (292.5, "west, one step north"), ["R1"] = (270, "straight west"), ["H1"] = (247.5, "west, one step south"), ["M1"] = (225, "south-west"),
        ["OT"] = (67.5, "east, one step north"), ["R2"] = (90, "straight east"), ["H2"] = (112.5, "east, one step south"), ["M2"] = (135, "south-east"),
    };

    private void Phase4()
    {
        var lines = Rounds(pull.Effects.Where(e => e.Action == P4Line));
        double? cast = pull.Casts.Where(c => c.Action == P4CannonCast).Select(c => (double?)c.T).Min();
        if (lines.Count == 0 && cast == null) return;
        var start = Math.Min(cast ?? double.MaxValue, lines.Count > 0 ? lines[0][0].T - 6 : double.MaxValue);

        explains[P4Line] = ["p4-spread", "hp"];
        explains[P4Repeat] = ["p4-repeat", "p4-line-south"];
        explains[P4Stack] = ["p4-swap", "p4-side", "p4-missing", "p4-late", "p4-both", "p4-solo", "p4-stack", "hp"];
        explains[P4Blue] = ["p4-enrage", "hp"];
        // The same rings are part of the way from phase 2 to phase 3.
        for (var ring = P4RingFirst; ring <= P4RingLast; ring++) explains[ring] = [.. explains.GetValueOrDefault(ring, []), "p4-ring"];
        nobodysFault.Add("p4-spread-close");

        var blueCast = pull.Casts.Where(c => c.Action == P4BlueCast && c.T > start).Select(c => (double?)c.T).Min();
        var blue = pull.Effects.Where(e => e.Action == P4Blue && e.T > start && e.Hits.Length > 0).MinBy(e => e.T);
        var end = (blue?.T ?? blueCast + 9 ?? start + 46) + 5;
        stages.Add((start, end, "P4 CANNON 1/3"));
        for (var i = 1; i < Math.Min(3, lines.Count); i++) stages.Add((lines[i][0].T - 4.5, end, $"P4 CANNON {i + 1}/3"));
        if (blueCast != null || blue != null) stages.Add((blueCast ?? blue!.T - 9, end, "P4 BLUE SCREEN"));

        P4Rings(start, lines);
        foreach (var round in lines.Take(3))
        {
            P4Spread(round);
            P4Repeats(round);
            P4Stacks(round);
        }
        P4LowHp(start);
        if (blue != null) P4BlueScreen(blue);
    }

    private static double P4Bearing(Vector2 at) => (Math.Atan2(at.X - Center.X, Center.Y - at.Y) * 180 / Math.PI + 360) % 360;
    private static double P4Apart(double a, double b) => Math.Abs(((a - b) % 360 + 540) % 360 - 180);
    private static double P4OffSouth(Vector2 at) => P4Apart(P4Bearing(at), 180);
    private static double? P4Aim(PullEffect line) => line.Angle is { } a ? (Math.Atan2(Math.Sin(a), -Math.Cos(a)) * 180 / Math.PI + 360) % 360 : null;
    private static int P4Side(Vector2 at) => at.X < Center.X ? 0 : 1;
    private uint[] P4Hit(PullEffect e) => [.. e.Hits.Select(h => h.Id).Where(players.ContainsKey).Distinct()];

    /// <summary>Whose line it is. The game does not always name the target, then it is whoever stands in the middle of the line, if that is clear.</summary>
    private uint? P4Owner(PullEffect line, IEnumerable<uint> among)
    {
        var who = among.ToList();
        if (who.Contains(line.MainTarget)) return line.MainTarget;
        if (P4Aim(line) is not { } aim) return null;
        var near = who.Where(line.Positions.ContainsKey).Select(p => (Id: p, Off: P4Apart(P4Bearing(line.Positions[p]), aim))).OrderBy(x => x.Off).ToList();
        return near.Count == 0 || near[0].Off > 6 || near.Count > 1 && near[1].Off - near[0].Off < 4 ? null : near[0].Id;
    }

    /// <summary>Eight lines at once, one at each player. Being in two of them kills.</summary>
    private void P4Spread(List<PullEffect> round)
    {
        const double wrongBy = 11, tooFarIn = 9;
        var (t, at) = (round[0].T, round[0].Positions);
        var seen = new HashSet<uint>();
        var there = players.Keys.Where(p => Alive(p, t) && at.ContainsKey(p) && P4Spots.ContainsKey(spots[p])).ToList();
        // Some groups play the other way round, or the healers south of the melees. That is fine as long as all of them do.
        var mirrored = there.Count(p => P4Side(at[p]) == (P4Spots[spots[p]].Degrees > 180 ? 0 : 1)) * 2 < there.Count;
        uint? Player(string spot) => there.Where(p => spots[p] == spot).Select(p => (uint?)p).FirstOrDefault();
        var healersSouth = new[] { (H: "H1", M: "M1"), (H: "H2", M: "M2") }.All(x => Player(x.H) is { } h && Player(x.M) is { } m && P4OffSouth(at[h]) < P4OffSouth(at[m]) - 12);
        (double Degrees, string Name) Belongs(uint p)
        {
            var spot = spots[p];
            if (healersSouth) spot = spot switch { "H1" => "M1", "M1" => "H1", "H2" => "M2", "M2" => "H2", _ => spot };
            return mirrored ? P4Spots.Values.First(s => P4Apart(s.Degrees, 360 - P4Spots[spot].Degrees) < 1) : P4Spots[spot];
        }

        var pairs = round.Select(P4Hit).SelectMany(h => h.SelectMany((a, i) => h.Skip(i + 1).Select(b => (A: Math.Min(a, b), B: Math.Max(a, b))))).Distinct().ToList();
        foreach (var (a, b) in pairs)
        {
            uint[] both = [a, b];
            if (!both.All(at.ContainsKey)) continue;
            uint Other(uint p) => p == a ? b : a;
            float Out(uint p) => Vector2.Distance(at[p], Center);
            var inside = both.Where(p => Out(p) < tooFarIn).ToList();
            var astray = both.All(there.Contains) ? both.Where(p => P4Apart(P4Bearing(at[p]), Belongs(p).Degrees) > wrongBy).ToList() : [];
            if (inside.Count == 1)
            {
                var p = inside[0];
                if (seen.Add(p)) Add(t, Sureness.Likely, [p], "p4-spread", $"{Who(p)} {Was(p)} only {Out(p):0}y from the middle, where the lines overlap, and shared one with {Who(Other(p))}", $"{Nick(p)} too far in for the line spread ({Out(p):0}y)", $"stand {13 - Out(p):0}y further out");
            }
            else if (inside.Count == 0 && astray.Count == 1)
            {
                var p = astray[0];
                if (seen.Add(p)) Add(t, both.Any(guessed.Contains) ? Sureness.Unsure : Sureness.Likely, [p], "p4-spread", $"{Who(p)} {Was(p)} away from the right spread spot ({Belongs(p).Name}) and shared a line with {Who(Other(p))}", $"{Nick(p)} off the spread spot, shared a line with {Nick(Other(p))}", $"spread {Belongs(p).Name}, 13y out");
            }
            else if (!both.Any(seen.Contains)) Add(t, Sureness.Likely, both, "p4-spread-close", $"{Names(both)} stood too close together for the line spread", $"{Nicks(both)} too close for the line spread", "keep 5y to your neighbours, about 13y out");
        }
    }

    /// <summary>The same lines hit again when the stacks are about to land.</summary>
    private void P4Repeats(List<PullEffect> round)
    {
        const double stackSpot = 27, tooFarSouth = 38; // degrees from south: the stacks are at 22, the lines of the melees at 45
        var t0 = round[0].T;
        var seen = new HashSet<uint>();
        foreach (var e in pull.Effects.Where(e => e.Action == P4Repeat && e.T > t0 && e.T < t0 + 7 && e.Hits.Length > 0))
        {
            var aim = P4Aim(e);
            // The direction is locked half a second before the first hit, so it can be a little off.
            var first = aim == null ? [] : round.Where(l => P4Aim(l) != null).Select(l => (Line: l, Off: P4Apart(P4Aim(l)!.Value, aim.Value))).OrderBy(x => x.Off).ToList();
            var owner = first.Count == 0 || first[0].Off > 8 || first.Count > 1 && first[1].Off - first[0].Off < 5 ? null : P4Owner(first[0].Line, players.Keys.Where(p => Alive(p, t0)));
            var hit = P4Hit(e);
            bool AtStack(uint p) => e.Positions.TryGetValue(p, out var at) && P4OffSouth(at) <= stackSpot && Vector2.Distance(at, Center) >= 8;
            // Somebody aimed their line at the place where everybody has to stack.
            var caught = aim == null || P4Apart(aim.Value, 180) >= tooFarSouth ? [] : hit.Where(p => p != owner && AtStack(p)).ToArray();
            if (caught.Length > 0)
            {
                if (owner is not { } o) Add(e.T, Sureness.Sure, [], "p4-line-south", $"a line went through the stack spot in the south and hit {Names(caught)}", $"a line through the stack spot hit {Nicks(caught)}", "");
                else if (seen.Add(o)) Add(e.T, Sureness.Likely, [o], "p4-line-south", $"{Who(o)} spread too far south, so the line went through the stack spot and hit {Names(caught)} when it repeated", $"{Own(o)} line went through the stack spot", "spread further away from south, at least 45 degrees");
            }
            foreach (var p in hit.Except(caught))
            {
                if (!seen.Add(p)) continue;
                var own = p == pull.Me ? "YOUR own" : "their own";
                var south = e.Positions.TryGetValue(p, out var at) && P4OffSouth(at) < 45;
                Add(e.T, Sureness.Sure, [p], "p4-repeat", $"{Who(p)} stood in {(owner == null ? "a" : owner == p ? own.ToLowerInvariant() : Whose(owner.Value))} line when it hit the second time",
                    $"{Nick(p)} stood in {(owner == null ? "a" : owner == p ? own : Own(owner.Value))} line when it repeated", south ? "lines hit twice: stack a bit closer to south" : "lines hit twice: run south right after the first hit");
            }
        }
    }

    /// <summary>
    /// Two stacks, four people each. The groups stay on their side, unless both stacks are on one side: then the southmost marked player
    /// goes over and the melee of the other side fills in. Sides and who is southmost come from where people stood for the lines.
    /// </summary>
    private void P4Stacks(List<PullEffect> round)
    {
        var (t0, from) = (round[0].T, round[0].Positions);
        var stacks = pull.Effects.Where(e => e.Action == P4Stack && e.T > t0 && e.T < t0 + 7.5).OrderBy(e => e.T).ToList();
        if (stacks.Count != 2 || players.Count != 8) return;
        var (t, at) = (stacks[0].T, stacks[0].Positions);
        var alive = players.Keys.Where(p => Alive(p, t) && at.ContainsKey(p)).ToList();
        var dead = players.Keys.Where(p => !Alive(p, t)).ToList();

        var marked = pull.Effects.Where(e => e.Action == P4Marker && e.T > t0 - 5 && e.T < t0 + 1 && players.ContainsKey(e.MainTarget)).Select(e => e.MainTarget).Distinct().ToList();
        if (marked.Count != 2) marked = stacks.Select(e => P4Owner(e, P4Hit(e))).OfType<uint>().Distinct().ToList();
        var known = marked.Count == 2 && marked.All(alive.Contains);
        var of = new Dictionary<PullEffect, uint>(ReferenceEqualityComparer.Instance); // whose stack is whose
        if (known)
        {
            double Off(PullEffect e, uint p) => e.MainTarget == p ? 0 : P4Aim(e) is { } aim ? P4Apart(P4Bearing(at[p]), aim) : P4Hit(e).Contains(p) ? 1 : 90;
            var straight = Off(stacks[0], marked[0]) + Off(stacks[1], marked[1]) <= Off(stacks[0], marked[1]) + Off(stacks[1], marked[0]);
            (of[stacks[0]], of[stacks[1]]) = straight ? (marked[0], marked[1]) : (marked[1], marked[0]);
        }

        // A marked tank may take the stack alone, in the north. Alone in the south with everybody else in the other stack looks the same
        // whether it was agreed or not, so that is only a guess. One who dies alone while the group is scattered did not solo.
        bool Died(PullEffect e) => pull.Deaths.Any(d => d.Id == of[e] && Math.Abs(d.T - e.T) < 2 && ReferenceEquals(KillingHit(d), e));
        bool Solo(PullEffect e) => known && Role(of[e]) == 'T' && (P4OffSouth(at[of[e]]) > 110 || P4Hit(e) is [var only] && only == of[e] && (P4OffSouth(at[of[e]]) > 40 || !Died(e) || alive.All(p => p == only || stacks.Any(s => s != e && P4Hit(s).Contains(p)))));
        foreach (var e in stacks.Where(Solo))
            if (P4Hit(e).Length == 1 && Died(e))
                Add(e.T, P4OffSouth(at[of[e]]) > 40 ? Sureness.Likely : Sureness.Unsure, [of[e]], "p4-solo", $"{Who(of[e])} took a stack alone and died to it", $"{Nick(of[e])} died soloing a stack", "solo a stack only with invuln or big cooldowns, else go south");
        var few = stacks.Where(e => P4Hit(e).Length < 4 && !Solo(e)).ToList();
        var twice = P4Hit(stacks[0]).Intersect(P4Hit(stacks[1])).ToList();
        if (few.Count == 0 && twice.Count == 0) return;

        void Unclear()
        {
            if (few.Count == 0) { Add(t, Sureness.Sure, [], "p4-stack", $"both stacks hit {Names(twice)}", $"both stacks hit {Nicks(twice)}", ""); return; }
            var least = few.MinBy(e => P4Hit(e).Length)!;
            var name = known ? $"{Own(of[least])} stack" : "a stack";
            var gone = dead.Count > 0;
            Add(t, Sureness.Sure, [], "p4-stack", $"{name} only had {P4Hit(least).Length}, it needs 4{(gone ? $"; {Names(dead)} already dead" : "")}", $"only {P4Hit(least).Length} in {name}{(gone ? $", {Nicks(dead)} dead" : "")}", "");
        }

        var home = P4Home(from, t0);
        if (!known || home == null || !marked.All(home.ContainsKey)) { Unclear(); return; }
        alive.RemoveAll(p => !home.ContainsKey(p));
        var belongs = new Dictionary<uint, int>(home);
        var now = alive.ToDictionary(p => p, p => P4Side(at[p]));
        var south = alive.Where(p => P4OffSouth(at[p]) < 60).ToHashSet();
        var swap = home[marked[0]] == home[marked[1]];
        var done = new HashSet<uint>();
        if (swap)
        {
            var two = marked.OrderBy(p => P4OffSouth(from[p])).ToList();
            // With a tank soloing nobody has to swap, but not everybody may have known.
            if (stacks.Any(Solo) || P4OffSouth(from[two[1]]) - P4OffSouth(from[two[0]]) < 8) { Unclear(); return; }
            var (lower, upper) = (two[0], two[1]);
            var (side, over) = (home[lower], 1 - home[lower]);
            var (here, across) = (P4Sides[side], P4Sides[over]);
            bool Went(uint p) => now[p] == over && south.Contains(p);
            if (!Went(lower) && !Went(upper))
            {
                Add(t, Sureness.Likely, [lower], "p4-swap", $"both stacks were {here}; {Who(lower)} had the southmost one and had to go {across}", $"both stacks {here}, {Nick(lower)} had to go {across}", $"two stacks on your side and yours is southmost: go {across}");
                return;
            }
            if (Went(lower) && Went(upper))
            {
                Add(t, Sureness.Likely, [upper], "p4-side", $"both stacks were {here} and both went {across}; only the southmost one ({Who(lower)}) goes over, {Who(upper)} had to stay", $"{Nick(upper)} went {across} too, only the southmost stack swaps", $"yours was further north: stay {here}");
                return;
            }
            var mover = Went(lower) ? lower : upper; // the wrong one of the two going over does no harm
            belongs[mover] = over;
            var melees = players.Keys.Where(p => spots[p] is "M1" or "M2" && home.GetValueOrDefault(p, side == 0 ? 1 : 0) == over).ToList();
            var fill = melees.Where(alive.Contains).ToList();
            if (fill.Count > 1 || melees.Count == 0) { Unclear(); return; } // no idea who fills
            if (fill.Count == 1)
            {
                belongs[fill[0]] = side;
                if (now[fill[0]] != side && few.Any(e => now[of[e]] == side))
                {
                    done.Add(fill[0]);
                    // In groups with somebody else furthest south that one may be the filler, and with odd jobs the spot is only a guess.
                    var clear = home.All(x => x.Value != over || P4OffSouth(from[x.Key]) > P4OffSouth(from[fill[0]]) - 8)
                        && (!guessed.Contains(fill[0]) || players.Keys.Count(p => Role(p) == 'M') == 2);
                    Add(t, clear ? Sureness.Likely : Sureness.Unsure, [fill[0]], "p4-swap", $"both stacks were {here} and {Who(mover)} came {across}, so {Who(fill[0])} had to fill in {here}", $"{Nick(fill[0])} had to fill in {here} for {Nick(mover)}", $"a stack comes over to you: the melee goes {here}");
                    if (few.All(e => P4Hit(e).Length == 3)) return;
                }
            }
        }

        // Both stacks in one place, but they belong on two sides: that is on the marked player who left, not on everybody standing there.
        var astray = marked.Where(p => south.Contains(p) && now[p] != belongs[p] && Math.Abs(at[p].X - Center.X) > 1.5f).ToArray();
        if (astray.Length == 1 && marked.All(south.Contains) && now[marked[0]] == now[marked[1]])
        {
            var (went, right) = (P4Sides[now[astray[0]]], P4Sides[belongs[astray[0]]]);
            Add(t, dead.Count > 0 ? Sureness.Unsure : Sureness.Likely, astray, "p4-side", $"{Who(astray[0])} had a stack and took it {went}, where the other one was, but belonged {right}", $"{Nick(astray[0])} took the stack {went}, belonged {right}", $"one stack on each side: nobody swaps, stay {right}");
            return;
        }

        // A stack that was not brought south leaves everybody else without one.
        var late = few.Where(e => !south.Contains(of[e]) && alive.Count(p => p != of[e] && belongs[p] == belongs[of[e]] && south.Contains(p)) >= 2).Select(e => of[e]).ToList();
        foreach (var p in late)
            Add(t, Sureness.Likely, [p], "p4-late", $"{Who(p)} had a stack but {Was(p)} not in the south with it", $"{Nick(p)} did not bring the stack south in time", "with a stack, run south right after the lines");
        // The same when it is in the south, but away from the spot where the group is waiting.
        bool OnSpot(uint p) => now[p] == belongs[p] && Math.Abs(P4OffSouth(at[p]) - 22.5) < 10;
        foreach (var e in few.Where(e => !late.Contains(of[e]) && !OnSpot(of[e])))
        {
            var (p, left) = (of[e], alive.Where(q => q != of[e] && belongs[q] == belongs[of[e]] && OnSpot(q) && !P4Hit(e).Contains(q)).ToList());
            if (left.Count < 2) continue;
            late.Add(p);
            Add(t, Sureness.Likely, [p], "p4-late", $"{Who(p)} had a stack but {Was(p)} not with the group in the south-{P4Sides[belongs[p]]}, so it missed {Names(left)}", $"{Nick(p)} did not bring the stack to the group", $"take your stack south-{P4Sides[belongs[p]]}, right into your group");
        }
        if (late.Count > 0) return;

        foreach (var p in alive.Where(p => south.Contains(p) && !done.Contains(p) && now[p] != belongs[p] && Math.Abs(at[p].X - Center.X) > 1.5f && few.Any(e => belongs[of[e]] == belongs[p])).ToList())
        {
            done.Add(p);
            var (went, right) = (P4Sides[now[p]], P4Sides[belongs[p]]);
            // With somebody dead, people may have moved over to even it out.
            Add(t, dead.Count > 0 ? Sureness.Unsure : Sureness.Likely, [p], "p4-side", $"{Who(p)} stacked {went} but belonged {right}", $"{Nick(p)} stacked {went}, belonged {right}",
                swap ? $"stay {right}, only the southmost stack and the melee swap" : $"one stack on each side: nobody swaps, stay {right}");
        }

        foreach (var e in few)
        {
            var side = belongs[of[e]];
            var missing = alive.Where(p => belongs[p] == side && !done.Contains(p) && !stacks.Any(s => P4Hit(s).Contains(p))).ToArray();
            if (missing.Length == 0) continue;
            done.UnionWith(missing);
            Add(t, Sureness.Likely, missing, "p4-missing", $"{Whose(of[e])} stack only had {P4Hit(e).Length}: {Names(missing)} should have been in it", $"{Nicks(missing)} missing from {Own(of[e])} stack", $"stand south-{P4Sides[side]}, in one line with the marked player");
        }

        if (twice.Count > 0)
        {
            // A marked player close to due south pulls the two stacks over each other.
            var middle = marked.Where(p => P4OffSouth(at[p]) < 10).ToArray();
            if (middle.Length == 1) Add(t, Sureness.Likely, middle, "p4-both", $"{Who(middle[0])} had a stack almost straight south, so both stacks hit {Names(twice)}", $"{Own(middle[0])} stack was too close to the other one", $"take your stack further {P4Sides[belongs[middle[0]]]}");
            else if (middle.Length == 0) Add(t, Sureness.Likely, [.. twice], "p4-both", $"{Names(twice)} stood where both stacks overlap", $"{Nicks(twice)} got hit by both stacks", "stand 11y out or more, right with your marked player");
            else Unclear();
        }
        else if (done.Count == 0) Unclear();
    }

    /// <summary>West (0) or east (1) for everybody, from the spread or else from the spots. Null when it does not add up to two groups of four.</summary>
    private Dictionary<uint, int>? P4Home(Dictionary<uint, Vector2> at, double t)
    {
        var there = players.Keys.Where(p => Alive(p, t) && at.ContainsKey(p)).ToList();
        var home = there.ToDictionary(p => p, p => P4Side(at[p]));
        if (there.All(p => Math.Abs(at[p].X - Center.X) > 4) && home.Values.Count(s => s == 0) <= 4 && home.Values.Count(s => s == 1) <= 4) return home;
        if (guessed.Count > 0 || !there.All(p => P4Spots.ContainsKey(spots[p]))) return null;
        home = there.ToDictionary(p => p, p => P4Spots[spots[p]].Degrees > 180 ? 0 : 1);
        return there.Count(p => P4Side(at[p]) == home[p]) * 2 > there.Count ? home : null;
    }

    /// <summary>The middle and three rings around it, each 6 yalms wide and two seconds after the last.</summary>
    private void P4Rings(double start, List<List<PullEffect>> lines)
    {
        foreach (var e in pull.Effects.Where(e => e.Action is >= P4RingFirst and <= P4RingLast && e.T > start))
        {
            var hit = P4Hit(e);
            if (hit.Length == 0) continue;
            var ring = (int)(e.Action - P4RingFirst);
            var place = ring == 0 ? "the middle circle" : $"the ring from {6 * ring} to {6 * ring + 6}y";
            // The first wave comes with the second lines, the second one with the third stack.
            var last = lines.Count > 2 && e.T > lines[2][0].T;
            Add(e.T, Sureness.Sure, hit, "p4-ring", $"{Names(hit)} got hit by {place}", $"{Nicks(hit)} got hit by {place}", ring switch
            {
                0 => "stay 12y out until the first ring has hit",
                1 => last ? "after the last stack wait outside for this ring, then step in" : "stay 12y out until this ring has hit, then step in",
                _ => "step inside 12y right after the ring from 6 to 12y, and stay in",
            });
        }
    }

    /// <summary>Deaths to a line or stack that was taken the right way: nobody did the mechanic wrong, HP was too low.</summary>
    private void P4LowHp(double start)
    {
        var low = new List<(PullDeath Death, PullEffect Hit)>();
        foreach (var d in pull.Deaths.Where(d => d.T > start))
        {
            if (KillingHit(d) is not { Action: P4Line or P4Stack } e) continue;
            var same = pull.Effects.Count(x => x.Action == e.Action && Math.Abs(x.T - e.T) < 1 && x.Hits.Any(h => h.Id == d.Id));
            var right = same == 1 && (e.Action == P4Line ? e.Hits.Length == 1 : e.Hits.Length >= 4);
            // Hit by a ring or a repeat line just before: that is the reason then.
            if (right && !mistakes.Any(m => m.Who.Contains(d.Id) && m.T <= e.T + 0.1 && m.T > e.T - 2)) low.Add((d, e));
        }
        foreach (var group in low.GroupBy(x => (x.Hit.Action, (int)(x.Hit.T / 4))).Select(g => g.ToList()))
            P4Hp(group[0].Hit.T, group, group[0].Hit.Action == P4Line ? "a single line" : "a full stack", "Mechanic was fine, needs more healing or mit");
    }

    private void P4Hp(double t, List<(PullDeath Death, PullEffect Hit)> low, string what, string tip, bool certain = true)
    {
        string Hp((PullDeath Death, PullEffect Hit) x) => x.Hit.Hits.First(h => h.Id == x.Death.Id) is { MaxHp: > 0 } h ? $" ({100 * h.Hp / h.MaxHp}%)" : "";
        Add(t, certain && low.All(x => Hp(x) != "") ? Sureness.Sure : Sureness.Likely, [], "hp", $"{Names(low.Select(x => x.Death.Id))} died to {what}, so HP or mitigation was too low", $"HP too low for {what}: {string.Join(" + ", low.Select(x => Nick(x.Death.Id) + Hp(x)))}", tip);
    }

    /// <summary>Kills everybody when Omega is above 20%. Below that it is a hit that needs HP and mits.</summary>
    private void P4BlueScreen(PullEffect blue)
    {
        var died = pull.Deaths.Where(d => ReferenceEquals(KillingHit(d), blue)).ToList();
        if (died.Count == 0) return;
        var omega = pull.Looks.Where(l => l.Base == P4OmegaBase).Select(l => l.Id).ToHashSet();
        var left = pull.Track.Where(x => x.T <= blue.T && x.T > blue.T - 3 && x.Foes != null).SelectMany(x => x.Foes!.Where(f => omega.Contains(f.Key) && f.Value.Hp > 0).Select(f => (int?)f.Value.Hp)).LastOrDefault();
        if (left > 20) Add(blue.T, Sureness.Sure, [], "p4-enrage", $"Omega was still at {left}% when Blue Screen hit, it has to be at 20% or less", $"Omega still at {left}%, Blue Screen needs 20%", "");
        else if (left == null && died.Count >= 7) Add(blue.T, Sureness.Unsure, [], "p4-enrage", "Blue Screen killed everybody: Omega was above 20%, or there was no mitigation", "Blue Screen killed everybody, Omega above 20%?", "");
        else P4Hp(blue.T, [.. died.Select(d => (d, blue))], "Blue Screen", $"{(left == null ? "" : "Omega was low enough. ")}Full HP, shields and mits before it lands", left != null);
    }
}
