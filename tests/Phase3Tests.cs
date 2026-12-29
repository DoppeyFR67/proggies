using System.Numerics;
using Proggies;

/// <summary>Made-up pulls of phase 3. Everybody stands where the LPDU bots of the simulator stand, and the attacks hit whoever is in range.</summary>
static class Phase3Tests
{
    public static void Run(Action<string, bool, WipeReport> check)
    {
        bool Only(WipeReport r, Sureness sure, string kind, params uint[] who) => r.Mistakes.Count > 0 && r.Mistakes.All(m => m.Kind == kind) && r.Mistakes.Any(m => m.Sure == sure && m.Who.Order().SequenceEqual(who.Order()));

        for (var seed = 0; seed < 400; seed++)
        {
            var r = new P3Pull(seed).Report();
            if (r.Mistakes.Count > 0 || seed == 399) { check($"P3: clean pulls have no mistakes ({seed + 1} of 400)", r.Mistakes.Count == 0, r); break; }
        }
        for (var seed = 0; seed < 100; seed++)
        {
            var r = new P3Pull(seed).Report(false);
            if (r.Mistakes.Count > 0 || seed == 99) { check($"P3: clean without knowing the spots ({seed + 1} of 100)", r.Mistakes.Count == 0, r); break; }
        }

        // Transition. Seed 0 is replaced by a fixed draw: spreads H1 M1 M2 R2, stacks MT H2, nothing R1 OT, as on the slides.
        P3Pull Slides() => new(0) { Spreads = [3, 7, 4, 6], Stacks = [1, 8], None = [5, 2], FirstFists = 0 };
        {
            var s = Slides(); s.At["snipe"] = p => p[7] = P3Pull.Out(150, 17); // H1 goes south-east, where M2 is
            var r = s.Report(); check("P3: spread at the wrong spot", Only(r, Sureness.Likely, "p3-sniper-spot", 7) && r.Mistakes[0].Tip.Contains("south-west"), r);
            r = s.Report(false); check("P3: a guessed spot only gives a maybe", r.Mistakes.Count > 0 && r.Mistakes.All(m => m.Sure == Sureness.Unsure), r);
        }
        {
            var s = Slides(); s.At["snipe"] = p => p[2] = P3Pull.Out(322, 17); // OT follows the other stack
            var r = s.Report(); check("P3: no debuff at the wrong stack", Only(r, Sureness.Likely, "p3-sniper-spot", 2) && r.Mistakes[0].Text.Contains("north-east"), r);
        }
        {
            var s = Slides(); s.At["snipe"] = p => p[2] = P3Pull.Out(48, 17);
            var r = s.Report(); check("P3: partner too far from the stack", Only(r, Sureness.Likely, "p3-sniper-stack", 2), r);
            s.Dead.Add((2, 90)); r = s.Report(); check("P3: a dead partner is not blamed", r.Mistakes.Count == 0, r);
        }
        {
            var s = Slides(); s.At["snipe"] = p => p[8] = P3Pull.Out(45, 10); // the partner is where they belong, H2 with the stack is not
            var r = s.Report(); check("P3: stack player away from the partner", Only(r, Sureness.Likely, "p3-sniper-stack", 8), r);
        }
        {
            var s = Slides(); s.At["fist1"] = p => p[8] = P3Pull.Out(0, 14); s.At["ring6"] = p => p[8] = P3Pull.Out(30, 9); s.Kill(8, 126.6);
            var r = s.Report(); check("P3: fist and ring", r.Mistakes.Any(m => m.Kind == "p3-fist" && m.Who[0] == 8) && r.Mistakes.Any(m => m.Kind == "p3-ring") && r.Headline == "P3 TRANSITION | fist explosion hit YOU" && r.MyFault, r);
        }

        // Hello World. First jobs: defam MT OT, blue tether M1 M2, stack R1 R2, green tether H1 H2. Defams on the left and right of north, red.
        P3Pull Hello() => new(0) { Pairs = [[1, 2], [3, 4], [5, 6], [7, 8]], North = 0, Red = true };
        { var r = Hello().Report(); check("P3: Hello World, clean", r.Mistakes.Count == 0, r); }
        {
            var s = Hello(); s.At["set1"] = p => p[8] = P3Pull.Xz(2.4f, 10.3f); s.Kill(8, s.Set(0) + 2.9);
            var r = s.Report(); check("P3: green tether without a defam", r.Mistakes.Any(m => m.Kind == "p3-defam-missed" && m.Who.SequenceEqual([8u]) && m.Sure == Sureness.Sure), r);
        }
        {
            var s = Hello(); s.At["set1"] = p => p[1] = P3Pull.Xz(-6, -8);
            var r = s.Report(); check("P3: defam too far in", Only(r, Sureness.Likely, "p3-defam-in", 1), r);
        }
        {
            var s = Hello(); s.At["set1"] = p => p[5] = P3Pull.Xz(-11, 8.5f);
            var r = s.Report(); check("P3: stack player at the wrong edge of the tower", r.Mistakes.Any(m => m.Kind == "p3-defam-hit" && m.Who.SequenceEqual([5u])) && r.Mistakes.All(m => !m.Who.Contains(1u)), r);
        }
        {
            var s = Hello(); s.At["set1"] = p => (p[2], p[5]) = (p[5], p[2]);
            var r = s.Report(); check("P3: towers of the wrong colour", r.Mistakes.Count == 2 && r.Mistakes.All(m => m.Kind == "p3-tower-colour" && m.Sure == Sureness.Sure), r);
        }
        {
            var s = Hello(); s.At["set1"] = p => p[6] = P3Pull.Xz(0, 5);
            var r = s.Report(); check("P3: tower missed", Only(r, Sureness.Sure, "p3-tower-missed", 6), r);
            s.Dead.Add((6, s.Set(0) - 5)); r = s.Report(); check("P3: a dead player did not miss the tower", r.Faults.Count == 0 && r.Mistakes.Any(m => m.Kind == "p3-tower-dead"), r);
        }
        {
            var s = Hello(); s.At["set1"] = p => p[1] = P3Pull.Xz(11, -9); // both defams right
            var r = s.Report(); check("P3: both in one tower names both", Only(r, Sureness.Likely, "p3-tower-shared", 1, 2) && r.Faults.Count == 0, r);
        }
        {
            var s = Hello(); s.At["set1"] = p => p[4] = P3Pull.Xz(0, 15);
            var r = s.Report(); check("P3: stack missed", Only(r, Sureness.Sure, "p3-stack-missed", 4), r);
            s.At["set1"] = p => p[4] = p[3];
            r = s.Report(); check("P3: both blue tethers at one stack", r.Mistakes.Any(m => m.Kind == "p3-stack-shared" && m.Who.Order().SequenceEqual([3u, 4u])), r);
            s.StopAt = s.Set(0) + 0.01; s.FirstBurstOnly = true; r = s.Report(); check("P3: a sim try that stopped halfway blames nobody for what never landed", r.Mistakes.Count == 0, r);
        }
        {
            var s = Hello(); s.At["rot1"] = p => p[5] = P3Pull.Xz(-7, 13); // R1 stays at the tower, M1 stands there after taking the rot
            s.At["rot1"] += p => p[3] = P3Pull.Xz(-5.2f, 11.5f);
            var r = s.Report(); check("P3: stack player stays at the tower", Only(r, Sureness.Likely, "p3-rot-stay", 5), r);
        }
        {
            var s = Hello(); s.At["rot1"] = p => p[7] = P3Pull.Xz(-9, -8); // H1 runs back to the defam that explodes
            var r = s.Report(); check("P3: walked into a rot explosion", r.Mistakes.Any(m => m.Kind == "p3-rot-hit" && m.Who.SequenceEqual([7u])) || Only(r, Sureness.Likely, "p3-rot-close", 1, 7), r);
        }
        {
            var s = Hello(); s.NoRot = (1, 8); s.At["meet1"] = p => p[8] = P3Pull.Xz(2, -11);
            var r = s.Report(); check("P3: rot not picked up", Only(r, Sureness.Likely, "p3-rot-missed", 8) && r.Mistakes[0].Tip.Contains("defam player"), r);
            s.RotsRecorded = false; r = s.Report(); check("P3: no verdict when hand-overs are not recorded", !r.Mistakes.Any(m => m.Kind.StartsWith("p3-rot")), r);
            s = Hello(); s.NoRot = (1, 8); s.At["meet1"] = p => p[2] = P3Pull.Xz(14, 0); // OT with the defam does not wait at the marker
            r = s.Report(); check("P3: defam player left with the rot", Only(r, Sureness.Likely, "p3-rot-kept", 2), r);
            s = Hello(); s.NoRot = (1, 8); r = s.Report(); check("P3: both met and still no rot, only a maybe", r.Mistakes.Count == 1 && r.Mistakes[0].Sure == Sureness.Unsure, r);
        }
        {
            var s = Hello(); s.At["set1"] = p => p[5] = P3Pull.Xz(-9.5f, 14.5f); // R1 at the outer edge, M1 in the right place gets nothing
            var r = s.Report(); check("P3: stack player out of reach", Only(r, Sureness.Likely, "p3-stack-out", 5), r);
        }
        {
            var s = Hello(); s.At["set1"] = p => p[1] = P3Pull.Xz(-6.5f, -12.5f); // far enough out, but on the side of the other tower
            var r = s.Report(); check("P3: defam on the wrong side of the tower", r.Mistakes.Count > 0 && r.Mistakes.All(m => m.Who.Contains(1u)), r);
        }
        {
            var s = Hello(); s.Unbroken = (0, false);
            var r = s.Report(); check("P3: blue tether not broken", Only(r, Sureness.Sure, "p3-tether-late", 3, 4), r);
            s = Hello(); s.GreenBreak = 1.9; r = s.Report(); check("P3: two tethers at once", r.Mistakes.Any(m => m.Kind == "p3-tether-fast" && m.Who.Order().SequenceEqual([7u, 8u])), r);
            s = Hello(); s.BlueBreak = 0.5; r = s.Report(); check("P3: tether on top of the vulnerability", r.Mistakes.Any(m => m.Kind == "p3-tether-early" && m.Who.Order().SequenceEqual([3u, 4u])), r);
        }

        // Monitors: H1 M1 R2 have one, so H2 is the 1st without. Omega scans west.
        P3Pull Monitors(bool east = false) => new(0) { Screens = [7, 3, 6], BossEast = east };
        foreach (var east in new[] { false, true })
        {
            var s = Monitors(east); s.Turn[3] = MathF.PI; // M1 looks north, the monitor points sideways
            var r = s.Report(); check($"P3: monitor facing wrong, Omega {(east ? "east" : "west")}", Only(r, Sureness.Likely, "p3-monitor-side", 3) && r.Mistakes[0].Text.Contains("2nd with a monitor it had to point north"), r);
            s = Monitors(east); s.At["monitors"] = p => p[8] = P3Pull.Xz(east ? 9 : -9, 0); s.Kill(8, 335);
            r = s.Report(); check($"P3: wrong place without a monitor, Omega {(east ? "east" : "west")}", Only(r, Sureness.Likely, "p3-monitor-spot", 8) && r.Headline.StartsWith("P3 MONITORS | probably: YOU") && r.Advice.Contains("1st without a monitor: go north"), r);
        }
        {
            var s = Monitors(); s.At["monitors"] = p => p[1] = p[8] + new Vector2(4, 2);
            var r = s.Report(); check("P3: too close, or in the wrong spot", r.Mistakes.Any(m => m.Kind is "p3-monitor-close" or "p3-monitor-spot" && m.Who.Contains(1u)), r);
        }
        {
            var s = Monitors(); s.Turn[3] = MathF.PI; s.Dead.Add((5, 320));
            var r = s.Report(); check("P3: monitors with somebody dead give no verdict", r.Mistakes.Count == 0, r);
        }
    }
}

/// <summary>Phase 3 from the transition to the monitors. Numbers and places are from the simulator, which copies the real fight.</summary>
class P3Pull
{
    static readonly (string Name, string Job, string Spot)[] Party = [("Max", "WAR", "MT"), ("Ola", "PLD", "OT"), ("Mia", "NIN", "M1"), ("Moe", "SAM", "M2"), ("Rin", "BRD", "R1"), ("Rex", "BLM", "R2"), ("Heidi", "WHM", "H1"), ("Hal", "SCH", "H2")];
    static readonly uint[] Conga = [5, 3, 1, 7, 8, 2, 4, 6], WestLine = [7, 8, 1, 2, 3, 4, 5, 6];
    public uint[] Spreads, Stacks, None, Screens;
    public uint[][] Pairs;
    public int North, FirstFists;
    public bool Red, BossEast, FirstBurstOnly, RotsRecorded = true;
    /// <summary>Moves somebody at a moment: snipe, fist1, fist2, ring1 to ring8, set1 to set4, rot1 to rot4, monitors.</summary>
    public Dictionary<string, Action<Dictionary<uint, Vector2>>> At = [];
    public Dictionary<uint, float> Turn = [];
    public List<(uint Who, double T)> Dead = [];
    public (int Set, uint Who)? NoRot;
    public (int Set, bool Green)? Unbroken;
    public double GreenBreak = 4.4, BlueBreak = 1.6, StopAt = double.MaxValue;
    readonly Random random;
    
    readonly bool[] rightScreen;
    readonly List<PullDeath> deaths = [];
    const double Hello = 200, Snipe = 128.3, Scan = 334.85;

    public P3Pull(int seed)
    {
        random = new(seed);
        var all = Enumerable.Range(1, 8).Select(i => (uint)i).OrderBy(_ => random.Next()).ToArray();
        (Spreads, Stacks, None) = (all[..4], all[4..6], all[6..]);
        all = [.. all.OrderBy(_ => random.Next())];
        Pairs = [all[..2], all[2..4], all[4..6], all[6..]];
        Screens = [.. all.OrderBy(_ => random.Next()).Take(3)];
        (North, Red, BossEast, FirstFists) = (random.Next(8), random.Next(2) == 0, random.Next(2) == 0, random.Next(2));
        rightScreen = [.. Enumerable.Range(0, 9).Select(_ => random.Next(2) == 0)];
    }

    public double Set(int set) => Hello + 29.1 + 21 * set;
    public void Kill(uint who, double t) => deaths.Add(new(t, who));
    public static Vector2 Xz(float x, float z) => new(100 + x, 100 + z);
    public static Vector2 Out(double degrees, float far) => Xz(far * (float)Math.Sin(degrees * Math.PI / 180), -far * (float)Math.Cos(degrees * Math.PI / 180));

    public WipeReport Report(bool known = true)
    {
        var pull = Build();
        return PullAnalyzer.Analyze(pull, known ? "H2" : "", known ? Party.ToDictionary(p => p.Name + " Test", p => p.Spot) : new Dictionary<string, string>(), "");
    }

    Pull Build()
    {
        var pull = new Pull { Territory = 1122, Me = 8 };
        for (var i = 0; i < 8; i++) pull.Players.Add(new((uint)i + 1, Party[i].Name + " Test", Party[i].Job));
        Transition(pull);
        HelloWorld(pull);
        Monitors(pull);
        pull.Effects.RemoveAll(e => e.T > StopAt);
        pull.Statuses.RemoveAll(s => s.T > StopAt);
        pull.Deaths.AddRange(deaths);
        pull.Deaths.AddRange(Dead.Select(d => new PullDeath(d.T, d.Who)));
        return pull;
    }

    Dictionary<uint, Vector2> Places(string moment, Dictionary<uint, Vector2> at)
    {
        // Everybody is a bit off their spot.
        foreach (var p in at.Keys.ToList()) at[p] += 0.3f * new Vector2(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f);
        if (At.TryGetValue(moment, out var move)) move(at);
        return at;
    }

    bool Lives(uint p, double t) => !Dead.Any(d => d.Who == p && d.T < t);

    /// <summary>An attack around a place that hits everyone between two distances.</summary>
    void Hit(Pull pull, double t, uint action, Vector2 place, float reach, Dictionary<uint, Vector2> at, uint main = 0, float inner = 0)
        => pull.Effects.Add(new(t, action, $"attack {action}", main, place, [.. at.Where(p => Lives(p.Key, t) && Vector2.Distance(p.Value, place) <= reach && Vector2.Distance(p.Value, place) >= inner).Select(p => new PullHit(p.Key, 200_000, 100_000, 100_000))], new(at)));

    void Around(Pull pull, double t, uint action, uint who, float reach, Dictionary<uint, Vector2> at) { if (Lives(who, t)) Hit(pull, t, action, at[who], reach, at, who); }

    void Give(Pull pull, double t, uint who, uint id, float seconds) { if (Lives(who, t)) pull.Statuses.Add(new(t, who, id, seconds)); }

    void Transition(Pull pull)
    {
        List<uint> Line(uint[] who) => [.. who.OrderBy(p => Array.IndexOf(Conga, p))];
        var (spreads, stacks, none) = (Line(Spreads), Line(Stacks), Line(None));
        foreach (var p in spreads) Give(pull, Snipe - 19, p, 3425, 19);
        foreach (var p in stacks) Give(pull, Snipe - 19, p, 3426, 19);
        var angle = new Dictionary<uint, double>();
        for (var i = 0; i < 4; i++) angle[spreads[i]] = 270 - 60 * i;
        for (var i = 0; i < 2; i++) angle[stacks[i]] = angle[none[i]] = i == 0 ? 330 : 30;
        // The first three fists are north, or south. Everybody waits 9 degrees away from the nearest of them, then crosses 14 degrees to the other side.
        double Away(double a) => Enumerable.Range(0, 3).Select(k => FirstFists * 60 + 120 * k).Any(f => Math.Abs((a + 30 - f + 540) % 360 - 180) < 1) ? -1 : 1;
        Dictionary<uint, Vector2> Wall(double turn, float far) => angle.ToDictionary(x => x.Key, x => Out(x.Value + Away(x.Value) * turn, far));
        var (outside, waiting, crossed) = (Wall(0, 19), Wall(9, 19), Wall(-14.2, 17));
        void Ring(int number, double t, int step, Dictionary<uint, Vector2> at) => Hit(pull, t, 31567 + (uint)step, new(100, 100), 6 * step + 6, Places($"ring{number}", new(at)), 0, 6 * step);
        for (var i = 0; i < 4; i++) Ring(i + 1, 114.35 + 2.06 * i, i, i < 3 ? outside : Wall(9, 17));
        Ring(5, 122.55, 0, waiting); Ring(6, 124.61, 1, waiting); Ring(7, 126.67, 2, waiting);
        foreach (var (group, t, at) in new[] { (FirstFists, 126.4, waiting), (1 - FirstFists, 128.95, crossed) })
        {
            var places = Places(t < 127 ? "fist1" : "fist2", new(at));
            for (var k = 0; k < 3; k++) Hit(pull, t, 31566, Out(group * 60 + 120 * k, 14), 11, places);
        }
        var shot = Places("snipe", new(crossed));
        foreach (var p in spreads) Around(pull, Snipe, 31571, p, 6, shot);
        foreach (var p in stacks) Around(pull, Snipe, 31572, p, 6, shot);
        Ring(8, 128.73, 3, crossed);
    }

    void HelloWorld(Pull pull)
    {
        pull.Casts.Add(new(Hello, 99, 31573, 5, 99));
        uint red = 3526, blue = 3429;
        var (defamRot, stackRot) = Red ? (red, blue) : (blue, red);
        uint[] Of(int set, int job) => Pairs[((job - set) % 4 + 4) % 4]; // 0 defam, 1 blue tether, 2 stack, 3 green tether
        for (var set = 0; set < 4; set++)
        {
            foreach (var p in Of(set, 3)) Give(pull, Hello + 5, p, 3503, 23 + 21 * set);
            foreach (var p in Of(set, 1)) Give(pull, Hello + 5, p, 3441, 23 + 21 * set);
        }
        foreach (var p in Of(0, 0)) Give(pull, Hello + 5, p, Red ? 3438u : 3439u, 3);
        foreach (var p in Of(0, 2)) Give(pull, Hello + 5, p, Red ? 3439u : 3438u, 3);
        foreach (var p in Of(0, 0)) Give(pull, Hello + 8, p, defamRot, 27);
        foreach (var p in Of(0, 2)) Give(pull, Hello + 8, p, stackRot, 27);
        for (var set = 0; set < 4; set++)
        {
            var t = Set(set);
            Vector2 Side(int side, float x, float z)
            {
                var (sin, cos) = MathF.SinCos(North * MathF.PI / 4 + set);
                x = side == 0 ? -x : x;
                return Xz(x * cos - z * sin, x * sin + z * cos);
            }
            var turn = MathF.SinCos(North * MathF.PI / 4 + set);
            void Turned(Dictionary<uint, Vector2> at, string moment)
            {
                // Tests write places as if the defam towers were north.
                if (!At.TryGetValue(moment, out var move)) return;
                Vector2 Back(Vector2 p) => Xz((p.X - 100) * turn.Cos + (p.Y - 100) * turn.Sin, -(p.X - 100) * turn.Sin + (p.Y - 100) * turn.Cos);
                Vector2 There(Vector2 p) => Xz((p.X - 100) * turn.Cos - (p.Y - 100) * turn.Sin, (p.X - 100) * turn.Sin + (p.Y - 100) * turn.Cos);
                foreach (var p in at.Keys.ToList()) at[p] = Back(at[p]);
                move(at);
                foreach (var p in at.Keys.ToList()) at[p] = There(at[p]);
            }
            var last = set == 3;
            var at = new Dictionary<uint, Vector2>();
            for (var i = 0; i < 2; i++)
            {
                at[Of(set, 0)[i]] = Side(i, 11.36f, -10.05f);
                at[Of(set, 2)[i]] = Side(i, 5.16f, 11.49f);
                at[Of(set, 1)[i]] = Side(i, 2.4f, 10.33f);
                at[Of(set, 3)[i]] = last ? Side(i, 2.4f, 10.33f) : Side(i, 13.5f, -3.75f);
            }
            at = Places("", at);
            Turned(at, $"set{set + 1}");
            for (var i = 0; i < 2; i++)
            {
                Around(pull, t, 31575, Of(set, 0)[i], 20, at);
                Around(pull, t, 31574, Of(set, 2)[i], 5, at);
                if (FirstBurstOnly) return;
                Hit(pull, t, Red ? 31583u : 31584u, Side(i, 9.9f, -9.9f), 6, at);
                Hit(pull, t, Red ? 31584u : 31583u, Side(i, 9.9f, 9.9f), 6, at);
            }
            // The receivers get the rot, and both pairs break their tethers.
            foreach (var p in last ? [] : Of(set, 3)) if (RotsRecorded && NoRot != (set + 1, p)) Give(pull, t + 2.1, p, defamRot, 27);
            foreach (var p in last ? [] : Of(set, 1)) if (RotsRecorded && NoRot != (set + 1, p)) Give(pull, t + 1.7, p, stackRot, 27);
            foreach (var (pair, debuff, green) in new[] { (Of(set, 3), 3529u, true), (Of(set, 1), 3530u, false) })
            {
                var late = Unbroken == (set, green);
                var broke = late ? 8.85 : green ? last ? -1.1 : GreenBreak : last ? 3.2 : BlueBreak;
                foreach (var p in pair) { Give(pull, t - 1.15, p, debuff, 10); pull.Statuses.Add(new(t + broke, p, debuff, 0, 0, true)); }
                for (var i = 0; i < 2; i++) Hit(pull, t + broke, late ? 32505u : 31587u, at[pair[i]], 100, at);
            }
            // The pairs meet to hand over the rots.
            var meet = new Dictionary<uint, Vector2>(at);
            for (var i = 0; i < 2 && !last; i++)
            {
                meet[Of(set, 0)[i]] = meet[Of(set, 3)[i]] = Side(i, 9.19f, -9.19f);
                meet[Of(set, 1)[i]] = at[Of(set, 2)[i]];
            }
            Turned(meet, $"meet{set + 1}");
            for (var i = 0; i < 12; i++) pull.Track.Add(new(t + 1.3 + 0.25 * i, new(meet)));
            // The old rots explode. The stack players have walked away by then.
            var later = new Dictionary<uint, Vector2>();
            for (var i = 0; i < 2; i++)
            {
                later[Of(set, 0)[i]] = last ? Side(i, 11.36f, -10.05f) : Side(i, 9.19f, -9.19f);
                later[Of(set, 2)[i]] = Side(i, 12, 4);
                later[Of(set, 1)[i]] = Side(i, 9.5f, 14.2f);
                later[Of(set, 3)[i]] = last ? Side(i, 2.4f, 10.33f) : Side(i, 2, -11);
            }
            later = Places("", later);
            Turned(later, $"rot{set + 1}");
            foreach (var job in new[] { 0, 2 })
                foreach (var p in Of(set, job))
                {
                    var rot = job == 0 ? defamRot : stackRot;
                    if (NoRot == (set, p)) Hit(pull, t + 10.63, rot == red ? 31581u : 31582u, later[p], 100, later, p);
                    else Around(pull, t + (set == 0 ? 6 : 7.9), rot == red ? 31578u : 31579u, p, 5, later);
                }
        }
        Hit(pull, Hello + 113.5, 31588, new(100, 100), 100, Enumerable.Range(1, 8).ToDictionary(i => (uint)i, i => Out(45 * i, 3)));
    }

    void Monitors(Pull pull)
    {
        var line = WestLine.Where(Screens.Contains).Concat(WestLine.Where(p => !Screens.Contains(p))).ToList();
        var m = BossEast ? -1 : 1;
        (float X, float Z)[] spots = [(9.2f, -11.6f), (-9.2f, -8.4f), (-9.2f, 8.4f), (1.9f, -16.6f), (13.3f, -4.5f), (13.4f, 4.8f), (6, 10.9f), (2.1f, 17.9f)];
        var at = new Dictionary<uint, Vector2>();
        for (var i = 0; i < 8; i++) at[line[i]] = Xz(spots[i].X * m, spots[i].Z);
        at = Places("monitors", at);
        // 0 is south, a quarter turn east. Looking north, a right monitor points east.
        float Facing(int i) => (i, rightScreen[line[i]]) switch
        {
            (0, var right) => right == !BossEast ? MathF.PI : 0,
            (1, var right) => right ? -MathF.PI / 2 : MathF.PI / 2,
            (_, var right) => right ? MathF.PI / 2 : -MathF.PI / 2,
        };
        var turns = line.ToDictionary(p => p, _ => 0f);
        for (var i = 0; i < 3; i++) turns[line[i]] = Turn.TryGetValue(line[i], out var own) ? own : Facing(i);
        foreach (var p in line.Take(3)) Give(pull, Scan - 10, p, rightScreen[p] ? 3452u : 3453u, 0);
        for (var i = 0; i < 6; i++) pull.Track.Add(new(Scan - 1.4 + 0.25 * i, new(at), Turn: new(turns)));
        var boss = BossEast ? 31595u : 31596u;
        pull.Casts.Add(new(Scan - 10, 99, boss, 9.7f, 99));
        pull.Effects.Add(new(Scan, boss, "Oversampled Wave Cannon", 99, new(100, 100), [], new(at), Angle: MathF.PI));
        void Look(uint who, Vector2 from, float facing, bool right)
        {
            var side = (right ? 1 : -1) * new Vector2(-MathF.Cos(facing), MathF.Sin(facing));
            var others = at.Keys.Where(p => p != who && Lives(p, Scan)).ToList();
            var found = others.Where(p => Vector2.Dot(at[p] - from, side) > 0).ToList();
            found = found.Count < 2 ? [.. found, .. others.Except(found).Take(2 - found.Count)] : who == 0 ? found : [.. found.TakeLast(2)]; // players scan only two, by chance
            foreach (var p in found) Around(pull, Scan + 0.1, 31597, p, 7, at);
        }
        Look(0, new(100, 100), MathF.PI, BossEast);
        foreach (var p in line.Take(3)) Look(p, at[p], turns[p], rightScreen[p]);
    }
}
