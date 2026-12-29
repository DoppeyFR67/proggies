using System.Numerics;
using Proggies;

/// <summary>Made-up pulls of phase 5.</summary>
static class Phase5Tests
{
    static readonly (string Name, string Job)[] Party = [("Ann", "WAR"), ("Ben", "PLD"), ("Cat", "WHM"), ("Dan", "SCH"), ("Eva", "NIN"), ("Fay", "SAM"), ("Gus", "BRD"), ("Hal", "BLM")];
    static Vector2 P(double x, double y) => new((float)(100 + x), (float)(100 + y));
    static Vector2 Turned(double degrees, double r) => P(-r * Math.Sin(degrees * Math.PI / 180), -r * Math.Cos(degrees * Math.PI / 180)); // counterclockwise from north
    static float Way(Vector2 a, Vector2 b) => MathF.Atan2(b.X - a.X, b.Y - a.Y);

    static Pull Empty(bool sim = false)
    {
        var pull = new Pull { Territory = 1122, Me = 1, Sim = sim };
        foreach (var ((name, job), i) in Party.Select((p, i) => (p, i))) pull.Players.Add(new((uint)i + 1, name + " Test", job));
        return pull;
    }

    static WipeReport Look(Pull pull)
    {
        pull.Effects.Sort((a, b) => a.T.CompareTo(b.T)); // a recording is always in order
        return PullAnalyzer.Analyze(pull, "MT", new Dictionary<string, string>(), "MTRH");
    }
    static Dictionary<uint, Vector2> With(Dictionary<uint, Vector2> at, uint who, Vector2 where) => new(at) { [who] = where };
    static void Fx(Pull pull, double t, uint action, uint main, Vector2 from, uint[] hit, Dictionary<uint, Vector2> at, float? angle = null, uint caster = 0, Vector2? place = null, int damage = 30000)
        => pull.Effects.Add(new(t, action, $"attack {action}", main, from, [.. hit.Select(h => new PullHit(h, damage))], at, place, null, angle, caster));

    /// <summary>The six world hits, decided by where everybody stands.</summary>
    static void Worlds(Pull pull, double t, uint near, uint distant, Dictionary<uint, Vector2> at)
    {
        foreach (var (first, jump, holder, sign) in new[] { (31625u, 31626u, near, 1), (33040u, 33041u, distant, -1) })
        {
            var from = holder;
            for (var step = 0; step < 3; step++)
            {
                if (step > 0) from = at.Where(x => x.Key != from).OrderBy(x => sign * Vector2.Distance(x.Value, at[from])).First().Key;
                var target = from;
                Fx(pull, t + step, step == 0 ? first : jump, target, at[target], [.. at.Where(x => Vector2.Distance(x.Value, at[target]) < (step == 0 ? 8 : 4)).Select(x => x.Key)], at);
            }
        }
    }

    // Delta, the eye is north. 1 + 2 long blues, 3 + 4 short blues, 5 + 6 inner greens, 7 + 8 outer greens, the first of each north.
    static readonly Dictionary<uint, Vector2> AtFists = new()
    {
        [1] = P(-10, -4.2), [2] = P(-10, 4.2), [3] = P(-9.2, -3.5), [4] = P(-9.2, 3.5), [5] = P(10.2, -10.2), [6] = P(10.2, 10.2), [7] = P(11.1, -10.3), [8] = P(11.1, 10.3),
    };
    static readonly Dictionary<uint, Vector2> AtArms = new()
    {
        [1] = P(-18.5, -7.5), [2] = P(-18.5, 7.5), [3] = P(0, -5.6), [4] = P(0, 5.6), [5] = P(2.8, -18.8), [6] = P(2.8, 18.8), [7] = P(15.5, -12), [8] = P(15.5, 12),
    };
    static readonly Dictionary<uint, Vector2> AtMonitors = new()
    {
        [1] = P(-1, 1.2), [2] = P(1, 1.2), [3] = P(-12.6, 1.2), [4] = P(0, 4), [5] = P(-9.2, -9.2), [6] = P(-10.2, 15), [7] = P(9.2, -9.2), [8] = P(10.2, 15),
    };
    static readonly Dictionary<uint, Vector2> AtWorlds = new()
    {
        [1] = P(0, 19.4), [2] = P(11, 15.2), [3] = P(0, 6.4), [4] = P(11, 15.2), [5] = P(-9.6, 4.5), [6] = P(-10.7, 11.2), [7] = P(-18.9, 1.3), [8] = P(15.8, 10.6),
    };

    sealed class DeltaPull
    {
        public Dictionary<uint, Vector2> Fists = AtFists, Arms = AtArms, Monitors = AtMonitors, World = AtWorlds;
        public HashSet<uint> Yellow = [1, 4, 5, 8];
        public bool InnerLate, Timeout;
        public float Turn4 = MathF.PI / 2; // the monitor player looks east, the screen on the right covers south
        public bool Wrong; // the north arm turns inwards
        public uint? Lasered;

        public Pull Build(bool sim = false)
        {
            const double s = 400;
            var pull = Empty(sim);
            pull.Casts.Add(new(s, 90, 31624, 5, 0));
            for (var t = s; t < s + 65; t += 0.25)
            {
                var u = t - s;
                var at = u < 28.4 ? Fists : u < 36 ? Arms : u < 45 ? Monitors : World;
                List<PullTether> tethers = [];
                if (u is > 8 and < 26) tethers.Add(new(1, 2, 201));
                if (u is > 8 and < 29.4) tethers.Add(new(3, 4, (ushort)(u < 26 ? 201 : 225)));
                if (u > 8 && u < (InnerLate ? 42 : 47.5)) tethers.Add(new(5, 6, (ushort)(u < 26 ? 200 : 224)));
                if (u > 8 && u < 61) tethers.Add(new(7, 8, (ushort)(u < 26 ? 200 : 224)));
                pull.Track.Add(new(t, at, null, tethers, null, at.Keys.ToDictionary(k => k, k => k == 4 ? Turn4 : 0f)));
            }
            // fists
            for (uint i = 1; i <= 8; i++)
            {
                pull.Looks.Add(new(100 + i, "Rocket Punch", 0, null, null, null, 0, false, false, Yellow.Contains(i) ? 15710u : 15709u, 0));
                var fine = Fists.Any(o => Yellow.Contains(o.Key) != Yellow.Contains(i) && Vector2.Distance(o.Value, Fists[i]) < 2);
                Fx(pull, s + 31.25, fine ? 31482u : 31483u, 0, P(0, 0), fine ? [] : [1, 2, 3, 4, 5, 6, 7, 8], Arms, null, 100 + i, Fists[i]);
            }
            foreach (var t in new[] { 26.05, 29.4, InnerLate ? 42.1 : 47.6 }) Fx(pull, s + t, 31587, 0, P(0, 0), [1, 2, 3, 4, 5, 6, 7, 8], t < 40 ? Arms : World);
            if (Timeout) Fx(pull, s + 61.1, 32505, 0, P(0, 0), [1, 2, 3, 4, 5, 6, 7, 8], World);
            Fx(pull, s + 33.6, 31528, 3, P(0, 0), [.. Arms.Where(a => Vector2.Distance(a.Value, Arms[3]) < 5).Select(a => a.Key)], Arms);
            // the arm in the north, baited by 5 from the east: it goes there and turns away from the middle, clockwise seen from above it goes to the wall
            var arm = P(0, -20);
            var aim = Way(arm, Arms[5]);
            pull.Casts.Add(new(s + 33.7, 200, 31600, 2.5f, 0, arm, aim));
            for (var k = 0; k < 6; k++)
                Fx(pull, s + (k == 0 ? 36.2 : 36.2 + 0.575 * k), k == 0 ? 31600u : 31601u, 0, arm, k == 3 && Lasered is { } hit ? [hit] : [], Monitors, aim + k * (Wrong ? -1 : 1) * MathF.PI / 9, 200);
            // monitors: Final Omega in the east looks west and covers the north with its right
            pull.Casts.Add(new(s + 28.5, 91, 31638, 10, 0, P(20, 0), -MathF.PI / 2));
            pull.Statuses.Add(new(s + 28.5, 4, 3452, 10));
            foreach (var target in new uint[] { 5, 7, 6, 8 })
                Fx(pull, s + 38.5, 31597, target, Monitors[target], [.. Monitors.Where(m => Vector2.Distance(m.Value, Monitors[target]) < 7).Select(m => m.Key)], Monitors);
            foreach (var target in new uint[] { 5, 6, 7, 8 }) pull.Statuses.Add(new(s + 38.6, target, 2941, 7));
            // attacks that phase 2 has too
            pull.Casts.Add(new(s + 26.9, 92, 31521, 1, 0, P(0, -45), 0));
            Fx(pull, s + 27.9, 31521, 0, P(0, -45), [], Fists, 0, 92);
            Fx(pull, s + 38.7, 31529, 4, P(0, 0), [1, 2, 4], Monitors);
            Fx(pull, s + 51.5, 31636, 0, P(-20, 0), [], World);
            Worlds(pull, s + 52.15, 3, 1, World);
            return pull;
        }
    }

    // Sigma with Omega-M in the north: markers 4 2, 1 3, D B, A C are the four pairs. 1 and 3 have no Wave Cannon marker.
    static readonly double[] MarkerDegrees = [45, 225, 315, 135, 90, 270, 0, 180];
    // The tower of the same players, in degrees counterclockwise from the north of the pattern.
    static readonly double[] FarTower = [225, 0, 0, 135, 270, 135, 90, 225], MidTower = [247.5, 337.5, 22.5, 112.5, 247.5, 157.5, 112.5, 202.5];

    sealed class SigmaPull
    {
        public bool Far;
        public double North = 0;
        public Dictionary<uint, Vector2> Spread = [], Towers = [], World = [];
        public uint LeftArm = 1, RightArm = 3, NorthWestArm = 3;

        public SigmaPull(bool far = false, double north = 0)
        {
            (Far, North) = (far, north);
            for (uint i = 1; i <= 8; i++)
            {
                Spread[i] = Turned(MarkerDegrees[i - 1], far ? 19 : 11.5);
                var tower = (far ? FarTower : MidTower)[i - 1] + north;
                Towers[i] = Turned(tower, far ? 19.2 : 17);
            }
            if (far) // everybody leans away from their partner
                foreach (var (who, by) in new (uint, double)[] { (2, 3), (3, -3), (1, -3), (8, 3), (4, 3), (6, -3), (5, 3), (7, -3) }) Towers[who] = Turned(FarTower[who - 1] + north + by, 19.2);
            // Omega-F north, the laser turns counterclockwise. 1 distant, 2 near, 3 + 4 arms, 5 north, 6 + 7 near jumps, 8 south.
            World = new() { [1] = P(0, 9.7), [2] = P(10.2, 0), [3] = P(-13.4, -13.4), [4] = P(13.4, -13.4), [5] = P(0, -19.4), [6] = P(19.4, 0), [7] = P(18.2, 6.8), [8] = P(0, 19.4) };
        }

        public Pull Build()
        {
            const double s = 500;
            var pull = Empty();
            pull.Casts.Add(new(s, 90, 32788, 5, 0));
            for (uint i = 1; i <= 8; i++) pull.Statuses.Add(new(s + 8, i, Far ? 3428u : 3427u, 32));
            for (var t = s + 8.0; t < s + 40; t += 0.25) pull.Track.Add(new(t, t < s + 30 ? Spread : Towers, null, [new(1, 2, 222), new(3, 4, 222), new(5, 6, 222), new(7, 8, 222)]));
            Fx(pull, s + 27.1, 31602, LeftArm, P(7, 7), [LeftArm], Spread);
            Fx(pull, s + 27.1, 31602, RightArm, P(-7, 7), [RightArm], Spread);
            foreach (var target in new uint[] { 2, 4, 5, 6, 7, 8 }) Fx(pull, s + 27.3, 31604, target, P(0, 0), [target], Spread);
            foreach (var tower in (Far ? FarTower : MidTower).GroupBy(d => d))
            {
                var place = Turned(tower.Key + North, 17);
                var inside = Towers.Where(x => Vector2.Distance(x.Value, place) < 3).Select(x => x.Key).ToArray();
                if (inside.Length < tower.Count()) Fx(pull, s + 39.85, 31494, 0, place, [1, 2, 3, 4, 5, 6, 7, 8], Towers, damage: 200000);
                else Fx(pull, s + 39.85, tower.Count() == 2 ? 31493u : 31492u, 0, place, inside, Towers);
            }
            Fx(pull, s + 35.9, 31534, 0, P(0, 0), [1, 2, 3, 4, 5, 6, 7, 8], Towers, damage: 0);
            Fx(pull, s + 57.5, 31533, 0, P(0, -10), [], World);
            Worlds(pull, s + 64.15, 2, 1, World);
            Fx(pull, s + 64.3, 31602, NorthWestArm, P(14.1, 14.1), [NorthWestArm], World);
            Fx(pull, s + 64.3, 31602, 4, P(-14.1, 14.1), [4], World);
            return pull;
        }
    }

    // Omega. First set: the screen hits east. 1 distant, 2 near, 3 + 4 screens, 5 to 8 are attack 1 to 4. Second set: the beetle is north, 5 distant, 6 near, 1 + 8 tethers.
    sealed class OmegaPull
    {
        public Dictionary<uint, Vector2> First = new() { [1] = P(-1, 9.6), [2] = P(-10.3, -0.9), [3] = P(10.3, -10.3), [4] = P(10.3, 10.3), [5] = P(-1.5, -19.2), [6] = P(-18.9, -3.4), [7] = P(-18.8, 3.9), [8] = P(-1.5, 19.2) };
        public Dictionary<uint, Vector2> Second = new() { [5] = P(10.2, 0), [6] = P(0, 9.9), [1] = P(-9.4, -16.6), [8] = P(9.4, -16.6), [2] = P(19.4, 0), [4] = P(4, 18.9), [7] = P(-4, 18.9), [3] = P(-19.4, 0) };
        public uint[] Screens = [3, 4], Tethers = [1, 8];
        public int[] Stacks = [2, 1, 2, 2, 1, 1, 1, 2];
        public (uint Action, uint[] Who)? Clone;

        public Pull Build()
        {
            const double s = 600;
            var pull = Empty();
            pull.Casts.Add(new(s, 90, 32789, 5, 0));
            pull.Casts.Add(new(s + 30.55, 91, 31638, 10, 0, P(0, 0), MathF.PI)); // looks north, the right screen covers east
            for (uint i = 1; i <= 8; i++)
            {
                pull.Statuses.Add(new(s - 30, i, 3444, 0, Stacks[i - 1]));
                pull.Statuses.Add(new(s + 43, i, 3444, 0, Stacks[i - 1] + (i is 3 or 4 ? 0 : 1)));
            }
            foreach (var t in new[] { 22.0, 27.4 })
                foreach (var a in new uint[] { 31526, 31533, 31609 }) Fx(pull, s + t, a, 0, P(-7, -7), [], First, 0, 95 + a);
            if (Clone is { } c) Fx(pull, s + 27.3, c.Action, 0, P(7, 7), c.Who, First);
            Worlds(pull, s + 40.1, 2, 1, First);
            foreach (var target in Screens) Fx(pull, s + 40.55, 31597, target, First[target], [.. First.Where(x => Vector2.Distance(x.Value, First[target]) < 7).Select(x => x.Key)], First);
            foreach (var target in Tethers) Fx(pull, s + 56.4, 32373, target, P(0, -20), [.. Second.Where(x => Vector2.Distance(x.Value, Second[target]) < 15).Select(x => x.Key)], Second);
            Worlds(pull, s + 58.1, 6, 5, Second);
            return pull;
        }
    }

    /// <summary>The same pull with everybody in another spot, turned around the middle and maybe mirrored, from a time on.</summary>
    static Pull Turn(Pull pull, uint[] who, double by, bool mirror, double from = 0)
    {
        uint Id(uint id) => id is >= 1 and <= 8 ? who[id - 1] : id;
        float Way(float h) => (float)((mirror ? Math.PI - h : h) + by);
        Vector2 At(Vector2 v)
        {
            var (x, y) = (v.X - 100.0, (v.Y - 100.0) * (mirror ? -1 : 1));
            return P(x * Math.Cos(by) + y * Math.Sin(by), y * Math.Cos(by) - x * Math.Sin(by));
        }
        uint Side(uint a) => !mirror ? a : a switch { 31638 => 31639, 31639 => 31638, 3452 => 3453, 3453 => 3452, _ => a };
        Dictionary<uint, Vector2> All(Dictionary<uint, Vector2> at) => at.ToDictionary(x => Id(x.Key), x => At(x.Value));

        var made = new Pull { Territory = pull.Territory, Me = pull.Me };
        made.Players.AddRange(pull.Players);
        made.Looks.AddRange(pull.Looks);
        made.Statuses.AddRange(pull.Statuses.Select(s => s with { Who = Id(s.Who), Id = Side(s.Id) }));
        made.Casts.AddRange(pull.Casts.Select(c => c.T < from ? c with { Who = Id(c.Who) } : c with { Action = Side(c.Action), At = c.At is { } at ? At(at) : null, Angle = Way(c.Angle) }));
        made.Track.AddRange(pull.Track.Select(t => t with
        {
            At = t.T < from ? t.At.ToDictionary(x => Id(x.Key), x => x.Value) : All(t.At), Tethers = t.Tethers?.Select(x => x with { From = Id(x.From), To = Id(x.To) }).ToList(),
            Turn = t.Turn?.ToDictionary(x => Id(x.Key), x => Way(x.Value)),
        }));
        made.Effects.AddRange(pull.Effects.Select(e => e with
        {
            MainTarget = Id(e.MainTarget), Hits = [.. e.Hits.Select(h => h with { Id = Id(h.Id) })], Positions = e.T < from ? e.Positions.ToDictionary(x => Id(x.Key), x => x.Value) : All(e.Positions),
            Source = e.T < from ? e.Source : At(e.Source), Place = e.T >= from && e.Place is { } place ? At(place) : e.Place, Angle = e.Angle is { } angle ? Way(angle) : null,
        }));
        return made;
    }

    /// <summary>Clean runs in random patterns, everybody up to 0.3 yalms off their spot.</summary>
    static void Shuffled(Action<string, bool, WipeReport> check)
    {
        var dice = new Random(5);
        Dictionary<uint, Vector2> Loose(Dictionary<uint, Vector2> at) => at.ToDictionary(x => x.Key, x =>
        {
            var (r, a) = (0.3 * Math.Sqrt(dice.NextDouble()), dice.NextDouble() * Math.Tau);
            return x.Value + new Vector2((float)(r * Math.Sin(a)), (float)(r * Math.Cos(a)));
        });
        uint[] People() { uint[] who = [1, 2, 3, 4, 5, 6, 7, 8]; dice.Shuffle(who); return who; }
        foreach (var name in new[] { "delta", "sigma", "omega" })
        {
            WipeReport? bad = null;
            for (var i = 0; i < 300 && bad == null; i++)
            {
                Pull pull;
                if (name == "delta") pull = Turn(new DeltaPull { Fists = Loose(AtFists), Arms = Loose(AtArms), Monitors = Loose(AtMonitors), World = Loose(AtWorlds) }.Build(), People(), dice.Next(4) * Math.PI / 2, dice.Next(2) == 0);
                else if (name == "sigma")
                {
                    var s = new SigmaPull(dice.Next(2) == 0, dice.Next(8) * 45);
                    (s.Spread, s.Towers, s.World) = (Loose(s.Spread), Loose(s.Towers), Loose(s.World));
                    pull = Turn(s.Build(), People(), dice.Next(8) * Math.PI / 4, dice.Next(2) == 0, 545);
                }
                else
                {
                    var o = new OmegaPull();
                    (o.First, o.Second) = (Loose(o.First), Loose(o.Second));
                    pull = Turn(o.Build(), People(), dice.Next(4) * Math.PI / 2, dice.Next(2) == 0);
                }
                var r = Look(pull);
                if (r.Mistakes.Count > 0) bad = r;
            }
            check($"p5 {name}: 300 random clean runs", bad == null, bad ?? Look(Empty()));
        }
    }

    public static void Run(Action<string, bool, WipeReport> check)
    {
        bool Only(WipeReport r, string kind, params uint[] who) => r.Mistakes.Count == 1 && r.Mistakes[0].Kind == kind && r.Mistakes[0].Who.Order().SequenceEqual(who.Order());
        Mistake? Of(WipeReport r, string kind) => r.Mistakes.FirstOrDefault(m => m.Kind == kind);

        Shuffled(check);
        var r = Look(new DeltaPull().Build());
        check("p5 delta clean", r.Mistakes.Count == 0, r);
        {
            // 1 and 3 are the north west corner. Both yellow means that 3 and 4, the short pair, had to swap.
            var pull = new DeltaPull { Yellow = [1, 3, 5, 8] }.Build(); pull.Deaths.Add(new(431.6, 1));
            r = Look(pull);
            check("p5 fists: short blue did not swap", Of(r, "p5-fist-swap") is { Sure: Sureness.Likely, Who: [3] or [4] } && r.Headline.StartsWith("P5 DELTA | probably: YOU + Cat both yellow fists") && !r.MyFault, r);
            pull = new DeltaPull { Yellow = [1, 4, 5, 7] }.Build();
            r = Look(pull); check("p5 fists: greens with one colour name both", r.Mistakes.Count == 2 && r.Mistakes.All(m => m.Kind == "p5-fist-colour") && r.Faults.Count == 0, r);
            pull = new DeltaPull { Fists = With(AtFists, 1, P(-11.4, -6.8)) }.Build();
            r = Look(pull); check("p5 fists: long blue did not join", Only(r, "p5-fist-apart", 1, 3) && r.Faults.Count == 0, r);
            pull.Looks.Clear();
            r = Look(pull); check("p5 fists: quiet when the colours are unknown", r.Mistakes.Count == 0, r);
        }
        {
            var pull = new DeltaPull { InnerLate = true }.Build(); pull.Deaths.Add(new(442.3, 7));
            r = Look(pull); check("p5 tether broken with a vuln up", Of(r, "p5-tether-early") is { Who: [5, 6] } && r.Headline.StartsWith("P5 DELTA | probably: Eva + Fay broke the tether too early"), r);
            r = Look(new DeltaPull { InnerLate = true }.Build()); check("p5 tether: survived, so quiet", r.Mistakes.Count == 0, r);
            r = Look(new DeltaPull { Timeout = true }.Build()); check("p5 tether never broken", Only(r, "p5-tether-late", 7, 8), r);
        }
        r = Look(new DeltaPull { Arms = With(AtArms, 4, P(1, -3)) }.Build());
        check("p5 shield: too close to the target", Only(r, "p5-shield-near", 4), r);
        r = Look(new DeltaPull { Lasered = 7 }.Build());
        check("p5 arm: walked into a good one", Only(r, "p5-arm-hit", 7) && r.Mistakes[0].Sure == Sureness.Sure, r);
        r = Look(new DeltaPull { Lasered = 7, Wrong = true }.Build());
        check("p5 arm: baited on the wrong side", Only(r, "p5-arm-side", 5) && r.Mistakes[0].Text.Contains("hit Gus (BRD)"), r);
        {
            // 5 is not there, so the arm takes 3, who only waits for the shield.
            var pull = new DeltaPull { Arms = With(AtArms, 5, P(8, 2)), Lasered = 7, Wrong = true }.Build();
            r = Look(pull); check("p5 arm: nobody baited it, so the closest is not to blame", r.Mistakes.All(m => m.Kind != "p5-arm-side"), r);
        }
        {
            // A hit that belongs to no screen landed in the stack.
            var pull = new DeltaPull().Build(); pull.Effects.RemoveAll(e => e.Action == 31597 && e.MainTarget == 5); Fx(pull, 438.5, 31597, 1, AtMonitors[1], [1, 2, 4], With(AtMonitors, 1, P(-1, 0.6)));
            r = Look(pull); check("p5 monitor: a random hit in the stack is nobody's fault", r.Mistakes.Count == 0, r);
        }
        r = Look(new DeltaPull { Turn4 = -MathF.PI / 2 }.Build());
        check("p5 monitor faces the wrong way", Only(r, "p5-monitor-facing", 4), r);
        r = Look(new DeltaPull { Turn4 = 0.1f }.Build());
        check("p5 monitor faces sideways: quiet", r.Mistakes.Count == 0, r);
        r = Look(new DeltaPull { Monitors = With(AtMonitors, 4, P(6, 9.5)) }.Build());
        check("p5 monitor: too close names both", Only(r, "p5-monitor-near", 4, 8) && r.Faults.Count == 0, r);
        {
            var pull = new DeltaPull().Build(); pull.Effects.RemoveAll(e => e.Action == 31636); Fx(pull, 451.5, 31636, 0, P(-20, 0), [2, 1], AtWorlds);
            r = Look(pull); check("p5 swivel", Only(r, "p5-swivel", 1, 2), r);
        }
        {
            // Near World goes 3, 5, and then back to 3 because 6 is too far from 5.
            r = Look(new DeltaPull { World = With(AtWorlds, 6, P(-9, 16)) }.Build());
            check("p5 near world came back", Of(r, "p5-world-missed") is { Sure: Sureness.Likely, Who: [6], Tip: "be closer to Eva than anybody else, it was 12y and Cat had 10y" } && r.Mistakes.Count == 1, r);
            // An idle blue stands closer than the inner greens and takes the jump instead.
            r = Look(new DeltaPull { World = With(AtWorlds, 4, P(6, 12.2)) }.Build());
            check("p5 near world went to a bystander", Of(r, "p5-world-wrong") is { Sure: Sureness.Unsure, Who: [5, 4] } && r.Mistakes.Count == 1 && r.Faults.Count == 0, r);
            var pull = new DeltaPull { World = With(AtWorlds, 6, P(-9, 16)) }.Build(); pull.Deaths.Add(new(420, 8));
            r = Look(pull); check("p5 worlds: quiet when somebody was dead", r.Mistakes.All(m => !m.Kind.StartsWith("p5-world")), r);
            pull = new DeltaPull { World = With(AtWorlds, 6, P(-9, 16)) }.Build(); foreach (var t in pull.Track) t.Tethers?.Clear();
            r = Look(pull); check("p5 worlds: quiet without tethers", r.Mistakes.Count == 0, r);
        }

        foreach (var (far, north) in new[] { (false, 0.0), (false, 180.0), (true, 0.0), (true, 45.0) })
        {
            r = Look(new SigmaPull(far, north).Build());
            check($"p5 sigma clean, {(far ? "far" : "mid")}, pattern turned by {north}", r.Mistakes.Count == 0, r);
        }
        {
            var s = new SigmaPull(true); s.Spread[1] = Turned(45, 14);
            r = Look(s.Build()); check("p5 sigma: far tether, not at the wall", Only(r, "p5-glitch", 1) && r.Mistakes[0].Tip.Contains("5y further out"), r);
            s = new SigmaPull(); s.Spread[2] = Turned(225, 16);
            r = Look(s.Build()); check("p5 sigma: mid tether, too far out", Only(r, "p5-glitch", 2) && r.Mistakes[0].Tip.Contains("4y further in"), r);
            s = new SigmaPull(); s.Spread[2] = Turned(225, 14);
            r = Look(s.Build()); check("p5 sigma: mid tether still fine", r.Mistakes.Count == 0, r);
            // Player 3 stood on marker 1 and has to take the left north tower, but went to the right one.
            s = new SigmaPull(); s.Towers[3] = Turned(337.5, 17);
            r = Look(s.Build()); check("p5 sigma: wrong tower", Only(r, "p5-tower", 3) && r.Mistakes[0].Brief == "Cat missed the north-northwest tower" && r.Mistakes[0].Tip == "after marker 1 take the left one of the two north towers", r);
            var pull = s.Build(); pull.Deaths.Add(new(540, 1));
            r = Look(pull); check("p5 sigma: a missed tower is the cause", r.Cause is { Kind: "p5-tower" }, r);
            s = new SigmaPull(); (s.Towers[3], s.Towers[4], s.Towers[5]) = (Turned(180, 5), Turned(180, 5), Turned(180, 5));
            r = Look(s.Build()); check("p5 sigma: towers of another strat stay quiet", r.Mistakes.Count == 0, r);
            s = new SigmaPull(); s.Spread[1] = Turned(45, 9.5); s.LeftArm = 7; s.Spread[2] = Turned(225, 11.5);
            r = Look(s.Build()); check("p5 sigma: arm not baited", Only(r, "p5-arm-bait", 1), r);
            s = new SigmaPull { LeftArm = 7 }; s.Spread[7] = Turned(0, 14);
            r = Look(s.Build()); check("p5 sigma: a marked player too far out took the arm", Only(r, "p5-arm-bait", 7) && r.Mistakes[0].Tip.Contains("3y further in"), r);
            s = new SigmaPull { NorthWestArm = 5 }; s.World[3] = P(-10, -10);
            r = Look(s.Build()); check("p5 sigma: worlds quiet when an arm went to the wrong player", r.Mistakes.Count == 0, r);
            s = new SigmaPull(); s.World[8] = P(0, 12);
            r = Look(s.Build()); check("p5 sigma: distant world without its last jump", r.Mistakes.Any(m => m.Kind is "p5-world-near" or "p5-world-missed") && r.Faults.All(f => f.Name.StartsWith("Hal")), r);
            pull = new SigmaPull().Build(); Fx(pull, 556, 31632, 0, P(0, 0), [6], AtWorlds); Fx(pull, 556.6, 31632, 0, P(0, 0), [6, 7], AtWorlds);
            r = Look(pull); check("p5 sigma: rear lasers count once per player", r.Mistakes.Count == 2 && r.Mistakes.All(m => m.Kind == "p5-laser"), r);
        }

        r = Look(new OmegaPull().Build());
        check("p5 omega clean", r.Mistakes.Count == 0, r);
        r = Look(new OmegaPull { Clone = (31526, [1, 2, 3, 4, 5, 6, 7, 8]) }.Build());
        check("p5 omega: the whole party in the wrong spot", r.Mistakes.Count == 1 && r.Mistakes[0].Brief == "wrong safe spot, Omega-M's sword circle hit 8 people", r);
        {
            var o = new OmegaPull { Screens = [3, 4, 2] }; o.First[2] = P(3, 0);
            r = Look(o.Build()); check("p5 omega: world holder on the screen side", Of(r, "p5-monitor-side") is { Who: [2], Sure: Sureness.Sure }, r);
            // Nobody but 3 on the screen side, so the second hit is random.
            o = new OmegaPull { Screens = [3, 2] }; o.First[4] = P(-4, 14);
            r = Look(o.Build()); check("p5 omega: a random screen hit is nobody's fault", r.Mistakes.All(m => m.Kind is not ("p5-monitor-side" or "p5-monitor-near" or "p5-world-wrong" or "p5-world-missed")), r);
            // 7 has only two stacks and holds a tether that was not theirs, so who missed which jump is unknown.
            o = new OmegaPull { Tethers = [1, 7] }; (o.Second[7], o.Second[8]) = (o.Second[8], P(-9, 12)); o.Second[3] = P(-10, -4);
            r = Look(o.Build()); check("p5 omega: worlds quiet when the wrong player had the tether", r.Mistakes.All(m => !m.Kind.StartsWith("p5-world-") || m.Kind == "p5-world-near"), r);
            o = new OmegaPull(); o.Second[8] = P(4, -9);
            r = Look(o.Build()); check("p5 omega: tether not at the wall", Of(r, "p5-blaster-spot") is { Who: [8] } && Of(r, "p5-blaster") == null, r);
            o = new OmegaPull(); (o.Second[1], o.Second[8]) = (P(-5, -18.5), P(5, -18.5));
            r = Look(o.Build()); check("p5 omega: both tethers together", Only(r, "p5-blaster-pair", 1, 8) && r.Faults.Count == 0, r);
        }
        {
            var o = new OmegaPull(); o.First[7] = P(-14, 13);
            r = Look(o.Build()); check("p5 omega: near world came back", Only(r, "p5-world-missed", 7), r);
            o = new OmegaPull(); o.Second[2] = P(16, -5);
            r = Look(o.Build()); check("p5 omega: in the blaster", Of(r, "p5-blaster") is { Who: [2] }, r);
        }

        {
            var pull = Empty(); var at = AtWorlds;
            Fx(pull, 300, 33196, 1, P(0, 0), [1], at); Fx(pull, 303.2, 31489, 1, P(0, 0), [1], at, damage: 900000); pull.Deaths.Add(new(303.4, 1));
            r = Look(pull); check("p5 solar ray: one tank took both", Only(r, "p5-buster-swap", 1, 2) && r.Headline == "P5 | YOU took both Solar Rays, no swap and no invuln" && r.Faults.Count == 0, r);
            pull.Deaths.Clear();
            r = Look(pull); check("p5 solar ray: invuln is fine", r.Mistakes.Count == 0, r);
            pull = Empty(); Fx(pull, 300, 33196, 1, P(0, 0), [1, 2], at); Fx(pull, 303.2, 31489, 2, P(0, 0), [2], at, damage: 900000); pull.Deaths.Add(new(303.4, 2));
            r = Look(pull); check("p5 solar ray: swapped, but the tanks stood together", Only(r, "p5-buster-tanks", 1, 2) && r.Faults.Count == 0, r);
            pull = Empty(); Fx(pull, 300, 33196, 1, P(0, 0), [1, 5], at); Fx(pull, 303.2, 31489, 2, P(0, 0), [2], at);
            r = Look(pull); check("p5 solar ray: melee too close", Only(r, "p5-buster", 5), r);
        }
    }
}
