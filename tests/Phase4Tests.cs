using System.Numerics;
using Proggies;

/// <summary>Made-up pulls of phase 4.</summary>
static class Phase4Tests
{
    private const uint MT = 1, OT = 2, H1 = 3, H2 = 4, M1 = 5, M2 = 6, R1 = 7, R2 = 8, Boss = 0x40000001;

    /// <summary>Degrees clockwise from north, like a compass.</summary>
    private static Vector2 On(double degrees, float far = 13.25f) => new(100 + far * (float)Math.Sin(degrees * Math.PI / 180), 100 - far * (float)Math.Cos(degrees * Math.PI / 180));

    /// <summary>One phase 4 where everybody does it right, unless something is changed. H2 is the player.</summary>
    private sealed class Try
    {
        public readonly Dictionary<uint, Vector2>[] Spread = [Spots(), Spots(), Spots()], Stack = [Souths(1), Souths(2), Souths(3)];
        public readonly (uint A, uint B)[] Marked = [(H1, R2), (MT, M2), (R1, OT)];
        public readonly List<(uint Who, double T)> Dead = [];
        public readonly List<(uint Action, double T, uint Who)> Rings = [];
        public Dictionary<uint, string> Named = new() { [MT] = "MT", [OT] = "OT", [H1] = "H1", [M1] = "M1", [M2] = "M2" };
        public bool Markers = true;
        public byte? Omega = 15;
        public uint Hp = 80000;
        public string[] Buffs = [];

        private static readonly (uint Id, string Name, string Job)[] Party =
            [(MT, "Pol Test", "PLD"), (OT, "Gus Test", "GNB"), (H1, "Wim Test", "WHM"), (H2, "Me Test", "SCH"), (M1, "Sam Test", "SAM"), (M2, "Dan Test", "DRG"), (R1, "Mac Test", "MCH"), (R2, "Sue Test", "SMN")];
        private static Dictionary<uint, Vector2> Spots() => new() { [MT] = On(292.5), [R1] = On(270), [H1] = On(247.5), [M1] = On(225), [OT] = On(67.5), [R2] = On(90), [H2] = On(112.5), [M2] = On(135) };
        private static Dictionary<uint, Vector2> Souths(int round) => new uint[] { MT, R1, H1, M1, OT, R2, H2, M2 }.ToDictionary(p => p, p => South(p is MT or R1 or H1 or M1, round));
        public static Vector2 South(bool west, int round = 1) => round == 2 ? On(west ? 200 : 160, 11) : On(west ? 202.5 : 157.5);

        /// <summary>Both stacks of a round on one side, with the right swap.</summary>
        public Try Both(int round, uint a, uint b, params uint[] cross)
        {
            Marked[round - 1] = (a, b);
            foreach (var p in cross) Stack[round - 1][p] = South(p is OT or R2 or H2 or M2, round);
            return this;
        }

        public WipeReport Report()
        {
            var pull = new Pull { Territory = PullAnalyzer.OmegaProtocol, Me = H2, Level = 90 };
            foreach (var (id, name, job) in Party) pull.Players.Add(new(id, name, job));
            pull.Looks.Add(new(Boss, "Omega", 0, null, null, null, 0, false, false, 15717, 7636));
            pull.Casts.Add(new(516.4, Boss, 31617, 5, 0));
            pull.Casts.Add(new(554.2, Boss, 31611, 8, 0));
            bool Up(uint p, double t) => !Dead.Any(d => d.Who == p && d.T < t - 0.3);
            for (var round = 0; round < 3; round++)
            {
                double[] marks = [519, 529.15, 539.35];
                var (t, from, to) = (marks[round], Spread[round], Stack[round]);
                foreach (var p in new[] { Marked[round].A, Marked[round].B }) if (Markers) pull.Effects.Add(new(t, 22393, "x", p, new(100, 100), [], from));
                foreach (var p in from.Keys.Where(p => Up(p, t + 3.08)))
                {
                    pull.Effects.Add(Line(31614, t + 3.08, from[p], from, 30000));
                    pull.Effects.Add(Line(31616, t + 7.55, from[p], to, 60000));
                }
                foreach (var p in new[] { Marked[round].A, Marked[round].B }) pull.Effects.Add(Line(31615, t + 8, to[p], to, 45000));
            }
            foreach (var (action, t, who) in Rings) pull.Effects.Add(new(t, action, "Rapid-fire Wave Cannon", 0, new(100, 100), [new(who, 40000, Hp, 80000)], []));
            pull.Effects.Add(new(562.2, 31612, "Blue Screen", 0, new(100, 100), [.. Everybody.Where(p => Up(p, 562.2)).Select(p => new PullHit(p, 76000, Hp, 80000, 0, Buffs))], []));
            if (Omega is { } omega) pull.Track.Add(new(561.9, [], Foes: new() { [Boss] = new(100, 100, 0, omega) }));
            foreach (var (who, t) in Dead) pull.Deaths.Add(new(t, who));
            var named = Named.ToDictionary(x => Party.First(p => p.Id == x.Key).Name, x => x.Value);
            return PullAnalyzer.Analyze(pull, "H2", named, "MTRH");

            // A line, 6 wide, from the middle through a place.
            PullEffect Line(uint action, double at, Vector2 through, Dictionary<uint, Vector2> places, int damage)
            {
                var way = Vector2.Normalize(through - new Vector2(100, 100));
                var hits = places.Where(x => Up(x.Key, at) && Vector2.Dot(x.Value - new Vector2(100, 100), way) > 0 && Math.Abs((x.Value.X - 100) * way.Y - (x.Value.Y - 100) * way.X) <= 3);
                return new(at, action, "Wave Cannon", 0, new(100, 100), [.. hits.Select(x => new PullHit(x.Key, damage, Hp, 80000))], places, Angle: MathF.Atan2(way.X, way.Y));
            }
        }

        private static readonly uint[] Everybody = [MT, OT, H1, H2, M1, M2, R1, R2];
    }

    public static void Run(Action<string, bool, WipeReport> check)
    {
        void Quiet(string name, Try x) { var r = x.Report(); check("p4 " + name, r.Mistakes.Count == 0, r); }
        void Only(string name, Try x, string kind, Sureness sure, params uint[] who)
        {
            var r = x.Report();
            check("p4 " + name, r.Mistakes is [var m] && m.Kind == kind && m.Sure == sure && m.Who.Order().SequenceEqual(who.Order()), r);
        }

        Quiet("clean run", new Try());
        Quiet("two stacks west, M1 goes over and M2 fills", new Try().Both(1, H1, M1, M1, M2));
        Quiet("two stacks east, H2 goes over and M1 fills", new Try().Both(2, OT, H2, H2, M1));
        Quiet("the northern one of the two goes over instead", new Try().Both(3, R1, M1, R1, M2));
        Quiet("spots are only a guess", new Try { Named = [] }.Both(1, H1, M1, M1, M2));
        Quiet("no markers in the recording", new Try { Markers = false }.Both(1, H1, M1, M1, M2));
        { var x = new Try(); x.Stack[1][MT] = On(337.5); Quiet("marked tank solos in the north", x); }
        { var x = new Try(); x.Stack[1][MT] = On(337.5); foreach (var p in new[] { R1, H1, M1 }) x.Stack[1][p] = Try.South(false, 2); Quiet("marked tank solos, seven in the other stack", x); }
        {
            // The healers south of the melees, as in another macro.
            var x = new Try().Both(1, R1, H1, H1, M2);
            foreach (var s in x.Spread) (s[H1], s[M1], s[H2], s[M2]) = (s[M1], s[H1], s[M2], s[H2]);
            Quiet("healers south of the melees", x);
        }
        {
            var x = new Try();
            foreach (var s in x.Spread.Concat(x.Stack)) foreach (var p in s.Keys.ToList()) s[p] = new(200 - s[p].X, s[p].Y);
            Quiet("groups the other way round", x);
        }

        Only("southmost stack did not go over", new Try().Both(1, H1, M1, M2), "p4-swap", Sureness.Likely, M1);
        Only("nobody swapped at all: only the southmost stack", new Try().Both(3, OT, H2), "p4-swap", Sureness.Likely, H2);
        Only("melee did not fill in", new Try().Both(2, H1, M1, M1), "p4-swap", Sureness.Likely, M2);
        Only("both stacks went over", new Try().Both(1, R1, H1, R1, H1, M2), "p4-side", Sureness.Likely, R1);
        { var x = new Try(); x.Stack[0][M2] = Try.South(true); Only("melee swapped for no reason", x, "p4-side", Sureness.Likely, M2); }
        { var x = new Try(); x.Stack[0][M1] = Try.South(false); x.Stack[0][R1] = Try.South(false); var r = x.Report(); check("p4 two on the wrong side", r.Mistakes.Count == 2 && r.Mistakes.All(m => m.Kind == "p4-side") && r.Mistakes.SelectMany(m => m.Who).Order().SequenceEqual([M1, R1]), r); }
        { var x = new Try(); x.Stack[0][R1] = On(330); Only("one not in the stack", x, "p4-missing", Sureness.Likely, R1); }
        { var x = new Try(); x.Stack[0][H1] = On(330); Only("marked player not south", x, "p4-late", Sureness.Likely, H1); }
        { var x = new Try(); x.Stack[0][H1] = Try.South(false); Only("marked player on the wrong side: not on the people there", x, "p4-side", Sureness.Likely, H1); }
        { var x = new Try(); x.Stack[0][H1] = On(185); Only("marked player due south, group on its spot", x, "p4-late", Sureness.Likely, H1); }
        { var x = new Try().Both(3, MT, M2); foreach (var p in new[] { R1, H1, M1 }) x.Stack[2][p] = Try.South(false); x.Dead.Add((MT, 547.6)); Only("tank dies alone in the south, all others in the other stack: agreed or not, only a guess", x, "p4-solo", Sureness.Unsure, MT); }
        { var x = new Try().Both(3, MT, M2); x.Stack[2][R1] = On(330); x.Stack[2][H1] = On(345); x.Stack[2][M1] = Try.South(false); x.Dead.Add((MT, 547.6)); var r = x.Report(); check("p4 tank dies alone in the south while the group is scattered", r.Mistakes.Count > 0 && !r.Mistakes.Any(m => m.Who.Contains(MT)) && r.Mistakes.SelectMany(m => m.Who).Order().SequenceEqual([H1, M1, R1]), r); }
        { var x = new Try().Both(3, MT, M2); x.Stack[2][MT] = On(337.5); x.Dead.Add((MT, 547.6)); Only("tank dies soloing in the north", x, "p4-solo", Sureness.Likely, MT); }
        {
            // Healers south of the melees: maybe the healer fills there.
            var x = new Try().Both(1, R1, H1, H1);
            foreach (var s in x.Spread) (s[H1], s[M1], s[H2], s[M2]) = (s[M1], s[H1], s[M2], s[H2]);
            Only("nobody filled, melee not southmost", x, "p4-swap", Sureness.Unsure, M2);
        }
        EveryPair(check);
        { var x = new Try(); x.Stack[0][H2] = On(180, 5); Only("in both stacks", x, "p4-both", Sureness.Likely, H2); }

        { var x = new Try(); x.Stack[1][M1] = x.Spread[1][M1]; var r = x.Report(); check("p4 stayed in the own line", r.Mistakes.Any(m => m.Kind == "p4-repeat" && m.Sure == Sureness.Sure && m.Who is [M1] && m.Text.Contains("their own")) && r.Mistakes.All(m => m.Who is [M1]), r); }
        { var x = new Try(); x.Spread[0][M1] = On(208); x.Spread[0][H1] = On(240); var r = x.Report(); check("p4 line through the stack spot is on whoever aimed it", r.Mistakes.Any(m => m.Kind == "p4-line-south" && m.Who is [M1]) && !r.Mistakes.Any(m => m.Kind == "p4-repeat" && !m.Who.Contains(M1)), r); }

        { var x = new Try(); x.Spread[1][H2] = On(98); Only("off the spread spot", x, "p4-spread", Sureness.Likely, H2); }
        { var x = new Try { Named = [] }; x.Spread[1][M1] = On(240); Only("off the spread spot, spots only guessed", x, "p4-spread", Sureness.Unsure, M1); }
        { var x = new Try(); x.Spread[1][H2] = On(112.5, 6); Only("too far in for the spread", x, "p4-spread", Sureness.Likely, H2); }
        { var x = new Try(); x.Spread[1][H2] = On(104); x.Spread[1][R2] = On(97); var r = x.Report(); check("p4 both a bit off: too close, counted for nobody", r.Mistakes is [{ Kind: "p4-spread-close" }] && r.Faults.Count == 0, r); }

        { var x = new Try(); x.Dead.Add((R1, 510)); var r = x.Report(); check("p4 dead player: short stack is nobody's fault", r.Mistakes.Count > 0 && r.Mistakes.All(m => m.Kind == "p4-stack" && m.Who.Length == 0 && m.Text.Contains("Mac (MCH) already dead")), r); }

        { var x = new Try(); x.Rings.Add((31568, 548.96, H2)); var r = x.Report(); check("p4 stepped in too early", r.Mistakes is [{ Kind: "p4-ring", Sure: Sureness.Sure, Who: [H2] } m] && m.Tip.Contains("wait outside"), r); }
        { var x = new Try(); x.Rings.Add((31568, 480, H2)); Quiet("the rings on the way to phase 3 are not from here", x); }

        { var x = new Try { Omega = 27 }; foreach (var p in new[] { MT, OT, H1, H2, M1, M2, R1, R2 }) x.Dead.Add((p, 562.4)); var r = x.Report(); check("p4 boss too high at Blue Screen", r.Headline == "P4 BLUE SCREEN | Omega still at 27%, Blue Screen needs 20%" && r.Cause!.Sure == Sureness.Sure, r); }
        { var x = new Try { Hp = 60000 }; x.Dead.Add((R2, 562.4)); var r = x.Report(); check("p4 Blue Screen with too little HP", r.Headline == "P4 BLUE SCREEN | HP too low for Blue Screen: Sue (75%)" && r.Faults.Count == 0, r); }
        { var x = new Try { Hp = 60000, Omega = null }; x.Dead.Add((R2, 562.4)); Only("Blue Screen without Omega's HP is not certain", x, "hp", Sureness.Likely); }
        { var x = new Try { Hp = 40000 }; x.Dead.Add((R2, 527.2)); var r = x.Report(); check("p4 full stack with too little HP", r.Cause is { Kind: "hp" } && r.Headline == "P4 CANNON 1/3 | HP too low for a full stack: Sue (50%)", r); }

        { var x = new Try().Both(1, H1, M1, M2); x.Dead.AddRange([(H1, 527.2), (MT, 527.3), (R1, 527.3), (M1, 527.3), (M2, 527.3)]); var r = x.Report(); check("p4 wipe headline names the missed swap", r.Headline == "P4 CANNON 1/3 | probably: both stacks west, Sam had to go east" && r.Faults.Count == 1, r); }
        { var x = new Try().Both(3, OT, H2, M1); x.Dead.AddRange([(OT, 547.5), (H2, 547.5), (R2, 547.5)]); var r = x.Report(); check("p4 my own missed swap", r.Headline == "P4 CANNON 3/3 | probably: both stacks east, YOU had to go west" && r.Advice == "FIX: two stacks on your side and yours is southmost: go west", r); }
    }

    /// <summary>All 28 pairs of marked players in all three rounds: done right, and with each player alone on the wrong side or in the north.</summary>
    private static void EveryPair(Action<string, bool, WipeReport> check)
    {
        uint[] order = [MT, R1, H1, M1, OT, R2, H2, M2]; // north to south, west and then east
        WipeReport? wrong = null;
        for (var round = 1; round <= 3; round++)
            for (var i = 0; i < 8; i++)
                for (var j = i + 1; j < 8; j++)
                {
                    var (a, b) = (order[i], order[j]);
                    Try Right() => i / 4 != j / 4 ? new Try().Both(round, a, b) : new Try().Both(round, a, b, b, i < 4 ? M2 : M1);
                    var clean = Right().Report();
                    if (clean.Mistakes.Count > 0) wrong ??= clean;
                    foreach (var p in order)
                    {
                        var x = Right();
                        x.Stack[round - 1][p] = Try.South(x.Stack[round - 1][p].X > 100, round);
                        var r = x.Report();
                        if (r.Mistakes is not [{ Sure: Sureness.Likely } m] || m.Who is not [var who] || who != p) wrong ??= r;

                        x = Right();
                        x.Stack[round - 1][p] = On(p is MT or R1 or H1 or M1 ? 340 : 20);
                        r = x.Report();
                        var solo = p is MT or OT && (p == a || p == b);
                        if (solo ? r.Mistakes.Count > 0 : r.Mistakes is not [var n] || n.Who is not [var lost] || lost != p) wrong ??= r;
                    }
                }
        // Nobody stands on the exact spot: up to 1y off, half of that for the second stack further in.
        var random = new Random(4);
        for (var i = 0; i < 1000; i++)
        {
            var x = new Try();
            for (var round = 1; round <= 3; round++)
            {
                var two = Enumerable.Range(0, 8).OrderBy(_ => random.Next()).Take(2).Order().ToArray();
                if (two[0] / 4 == two[1] / 4) x.Both(round, order[two[0]], order[two[1]], order[two[1]], two[0] < 4 ? M2 : M1);
                else x.Both(round, order[two[0]], order[two[1]]);
                foreach (var p in order)
                {
                    Vector2 Near(Vector2 at, float far) => at + (On(random.Next(360), far * random.NextSingle()) - new Vector2(100, 100));
                    x.Spread[round - 1][p] = Near(x.Spread[round - 1][p], 1);
                    x.Stack[round - 1][p] = Near(x.Stack[round - 1][p], round == 2 ? 0.5f : 1);
                }
            }
            var r = x.Report();
            if (r.Mistakes.Count > 0) wrong ??= r;
        }
        check("p4 every pair of stacks: right is silent, a single slip is on that player", wrong == null, wrong ?? new Try().Report());
    }
}
