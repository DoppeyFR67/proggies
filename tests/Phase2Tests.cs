using System.Numerics;
using Proggies;

/// <summary>Made-up pulls of phase 2.</summary>
static class Phase2Tests
{
    // 1 MT, 2 OT, 3 H1, 4 H2 (you), 5 M1, 6 M2, 7 R1, 8 R2. Odd players are group 1. Symbols: 1+2, 3+4, 5+6, 7+8 from the eye down.
    private static readonly (string Name, string Job, string Spot)[] Party =
        [("Max", "WAR", "MT"), ("Ola", "PLD", "OT"), ("Heidi", "WHM", "H1"), ("Hal", "SCH", "H2"), ("Mia", "NIN", "M1"), ("Moe", "SAM", "M2"), ("Rin", "BRD", "R1"), ("Rex", "BLM", "R2")];
    private static readonly uint[] All = [1, 2, 3, 4, 5, 6, 7, 8];
    private static readonly Vector2 Mid = new(100, 100);

    /// <summary>A clean phase 2. The eye and the middle Omega-M are north, so the safe gaps are west, south and east. Change places before Report.</summary>
    private sealed class Fight(bool far = false, bool shield = false, bool blades = false)
    {
        public Dictionary<uint, Vector2> Opening = All.ToDictionary(i => i, i => Mid + new Vector2(i % 2 == 1 ? -6 : 6, i < 3 ? -5 : 4));
        public Dictionary<uint, Vector2> Clones = All.ToDictionary(i => i, i => Mid + new Vector2(i % 2 == 1 ? -1 : 1, 0) * (blades ? new Vector2(1.5f, 0) : shield ? new(6.8f, 0) : new(8, 0)) + new Vector2(0, blades ? shield ? 4 : -4 : shield ? 5.5f : 0));
        public Dictionary<uint, Vector2> Spread = All.ToDictionary(i => i, i => far ? Far(i) : Mid + new Vector2(i % 2 == 1 ? -11.5f : 11.5f, -13.95f + 9.3f * ((i - 1) / 2)));
        public Dictionary<uint, Vector2> Stack = All.ToDictionary(i => i, i => Mid + (i % 2 == 1 ? new Vector2(-1, 0) : far ? new(1, 0) : new(0, 1)) * (far ? 18.5f : 17.5f));
        public Dictionary<uint, Vector2> Lane = All.ToDictionary(i => i, i => i switch { 1 => Mid + new Vector2(-4.8f, -18.4f), 2 => Mid + new Vector2(4.8f, 18.4f), _ => Mid });
        public Dictionary<uint, Vector2> Bait = All.ToDictionary(i => i, i => i switch { 1 => Mid + new Vector2(6.9f, -4), 2 => Mid + new Vector2(6.9f, 4), _ => Mid });
        public uint[] Marked = [3, 6];
        public uint North = 1, South = 2, Bashed = 1, FemaleAggro = 2;
        public HashSet<uint> Pile = [.. All.Except([1u])];
        public (double T, uint Id)[] Dead = [];
        public Vector2 Archer = Mid - new Vector2(22, 0);
        public bool Tethers;

        private static Vector2 Far(uint i)
        {
            // Partners stand right across from each other.
            var angle = (-90 - ((i - 1) / 2 - 1.5f) * 37) * MathF.PI / 180;
            return Mid + (i % 2 == 1 ? 18.9f : -18.9f) * new Vector2(MathF.Sin(angle), -MathF.Cos(angle));
        }

        private static float Aim(Vector2 a, Vector2 b) => MathF.Atan2(b.X - a.X, b.Y - a.Y);
        private bool Lives(uint id, double t) => !Dead.Any(d => d.Id == id && d.T < t);
        private static float Aside(Vector2 p, Vector2 at, float angle) => Math.Abs((p.X - at.X) * MathF.Cos(angle) - (p.Y - at.Y) * MathF.Sin(angle));

        public WipeReport Report(bool named = true)
        {
            var pull = new Pull { Territory = 1122, Me = 4 };
            foreach (var i in All) pull.Players.Add(new(i, Party[i - 1].Name + " Test", Party[i - 1].Job));
            void Hit(double t, uint action, uint main, Vector2 from, Dictionary<uint, Vector2> at, Func<uint, bool> hits, float? angle = null, int damage = 30000)
                => pull.Effects.Add(new(t, action, $"#{action}", main, from, [.. All.Where(i => Lives(i, t) && hits(i)).Select(i => new PullHit(i, damage))], at, Angle: angle));
            void Cast(double t, uint action, Vector2 at, float angle = 0) => pull.Casts.Add(new(t, 50, action, 3, 0, at, angle));
            bool Near(Dictionary<uint, Vector2> at, uint i, Vector2 p, float r) => Vector2.Distance(at[i], p) < r;

            Vector2 west = Mid + new Vector2(-3, 0), east = Mid + new Vector2(3, 0);
            Cast(100, 31552, west); Cast(100, 31553, east);
            var toEast = All.OrderByDescending(i => Vector2.Distance(Opening[i], west)).Take(4).ToHashSet();
            Hit(103, 31552, 0, west, Opening, toEast.Contains, damage: 0); Hit(103, 31553, 0, east, Opening, i => !toEast.Contains(i), damage: 0);
            Hit(111, 32362, 1, west, Opening, i => Near(Opening, i, Opening[1], 5)); Hit(111, 32363, FemaleAggro, east, Opening, i => Near(Opening, i, Opening[FemaleAggro], 5));

            // Omega-F north, Omega-M south.
            Cast(125, 31550, Mid);
            Vector2 female = Mid - new Vector2(0, 10), male = Mid + new Vector2(0, 10);
            if (blades) { Hit(138.5, 31530, 0, female, Clones, _ => false); Hit(138.5, 31531, 0, female, Clones, i => Math.Abs(Clones[i].X - 100) > 4); }
            else Hit(138.5, 31533, 0, female, Clones, i => Math.Abs(Clones[i].X - 100) < 5 || Math.Abs(Clones[i].Y - female.Y) < 5);
            Hit(138.5, shield ? 31525u : 31526u, 0, male, Clones, i => Near(Clones, i, male, 10) != shield);

            Vector2 eye = Mid - new Vector2(0, 45);
            Cast(144, 31521, eye);
            var symbols = new List<PullTether>();
            foreach (var i in new uint[] { 1, 3, 5, 7 }) { symbols.Add(new(i, i + 1, 222)); symbols.Add(new(i + 1, i, 222)); }
            pull.Track.Add(new(144.8, Spread, Tethers: symbols));
            foreach (var i in All) Hit(145, 31535, i, Mid, Spread, j => Near(Spread, j, Spread[i], 7));
            Hit(145.3, 31521, 0, eye, Spread, i => Math.Abs(Spread[i].X - 100) < 8);

            var slashes = new[] { 0, 45, -45, 135, -135 }.Select(d => Mid + 13 * new Vector2(MathF.Sin(d * MathF.PI / 180), -MathF.Cos(d * MathF.PI / 180))).ToList();
            foreach (var s in slashes) Cast(155, 31526, s);
            foreach (var m in Marked) Hit(156.4, 31536, m, Mid, Stack, j => Near(Stack, j, Stack[m], 6));
            foreach (var s in slashes) Hit(156.5, 31526, 0, s, Stack, i => Near(Stack, i, s, 10));

            Cast(175, 31544, Mid);
            Vector2 nw = Mid - new Vector2(15.6f, 15.6f), se = Mid + new Vector2(15.6f, 15.6f), archer = Archer;
            if (Tethers) pull.Track.Add(new(193.2, Lane, Tethers: [new(60, North, 84), new(61, South, 84)], Foes: new() { [60] = new(nw.X, nw.Y, 0, 100), [61] = new(se.X, se.Y, 0, 100) }));
            var line = Aim(archer, Mid + new Vector2(0, 7.5f));
            Hit(193.4, 31539, 0, archer, Lane, i => Aside(Lane[i], archer, line) < 5, line);
            foreach (var (clone, holder) in new[] { (nw, North), (se, South) })
            {
                var aim = Aim(clone, Lane[holder]);
                Hit(193.5, 32629, 0, clone, Lane, i => Math.Abs(MathF.IEEERemainder(Aim(clone, Lane[i]) - aim, MathF.Tau)) < MathF.PI / 4, aim, 300000);
            }
            Hit(204.5, 31528, Bashed, Mid + new Vector2(22, 0), Bait, i => Near(Bait, i, Bait[Bashed], 5));
            Hit(207.7, 31529, 4, Mid + new Vector2(12, 2), Bait, Pile.Contains);
            foreach (var (t, id) in Dead) pull.Deaths.Add(new(t, id));
            return PullAnalyzer.Analyze(pull, "H2", named ? Party.ToDictionary(p => p.Name + " Test", p => p.Spot) : [], "MTRH");
        }
    }

    public static void Run(Action<string, bool, WipeReport> check)
    {
        void One(string name, Fight f, string kind, uint[] who, string part = "", Sureness sure = Sureness.Likely)
        {
            var r = f.Report();
            check($"P2 {name}", r.Mistakes is [var m] && m.Kind == kind && m.Who.Order().SequenceEqual(who) && m.Sure == sure && (m.Text + "|" + m.Brief + "|" + m.Tip).Contains(part), r);
        }
        void Clean(string name, Fight f) { var r = f.Report(); check($"P2 {name}", r.Mistakes.Count == 0, r); }

        foreach (var far in new[] { false, true })
            foreach (var shield in new[] { false, true })
                foreach (var blades in new[] { false, true }) Clean($"clean run, {(far ? "far" : "mid")}, {(shield ? "shield" : "sword")} + {(blades ? "blades" : "staff")}", new(far, shield, blades));

        // Phase 5 has a shield clone too.
        var late = new Pull { Territory = 1122, Me = 4 };
        foreach (var i in All) late.Players.Add(new(i, Party[i - 1].Name + " Test", Party[i - 1].Job));
        late.Effects.Add(new(700, 31528, "Beyond Defense", 5, new(100, 100), [new(5, 1000), new(6, 1000)], All.ToDictionary(i => i, i => Mid + new Vector2(i, 10))));
        var delta = PullAnalyzer.Analyze(late, "H2", Party.ToDictionary(p => p.Name + " Test", p => p.Spot), "MTRH"); check("P2 rules stay out of phase 5", delta.Mistakes.Count == 0, delta);

        // The opening.
        var f = new Fight(); f.Opening[7] = new(107, 102); One("firewall: on whoever stood at the other Omega, not on who was pushed over", f, "p2-side", [7], "Omega-M, west");
        f = new(); f.Opening[7] = new(107, 102); var guess = f.Report(false); check("P2 firewall: silent while spots are guessed", guess.Mistakes.Count == 0, guess);
        f = new(); (f.Opening[1], f.Opening[2]) = (f.Opening[2], f.Opening[1]); f.FemaleAggro = 2; Clean("tanks may swap sides", f);
        f = new(); (f.Opening[3], f.Opening[4]) = (f.Opening[4], f.Opening[3]); Clean("healers traded sides, so that is agreed", f);
        f = new() { FemaleAggro = 6 }; f.Opening[6] = new(112, 100); f.Dead = [(111.4, 6)];
        var solar = f.Report(); check("P2 solar ray on a melee: names both, counts for nobody", solar.Cause is { Kind: "p2-solar-aggro", Who: [2, 6] } && !solar.Faults.Any(x => x.Kind == "p2-solar-aggro") && solar.Headline.StartsWith("P2 |"), solar);
        f = new(); f.Opening[4] = new(105, 97); One("too close to solar ray", f, "p2-solar-near", [4], "6y away");

        // First clones.
        f = new(); f.Clones[4] = new(101, 97); f.Dead = [(139, 4)];
        var cross = f.Report(); check("P2 in the cross", cross.MyFault && cross.Cause is { Kind: "p2-clones", Sure: Sureness.Sure } && cross.Headline == "P2 SYMBOLS | YOU stood in the staff cross" && cross.Advice.Contains("sword + staff"), cross);
        f = new(shield: true, blades: true); f.Clones[5] = new(100, 97); One("outside the shield ring", f, "p2-clones", [5], "close to Omega-M", Sureness.Sure);
        f = new(blades: true); f.Clones[5] = new(94, 96); One("in the blades", f, "p2-clones", [5], "blades", Sureness.Sure);

        // Spread.
        f = new(); f.Spread[4] = new(106, 95.35f); f.Dead = [(145.6, 4)];
        var laser = f.Report(); check("P2 in the eye laser", laser.MyFault && laser.Cause is { Kind: "p2-laser", Who: [4] } && laser.Mistakes[^1].Text.Contains("6y"), laser);
        f = new(); f.Spread[8] = new(110, 109.5f); var row = f.Report(); check("P2 spread: on whoever left their row", row.Mistakes.Any(m => m is { Kind: "spread-off", Who: [8] }), row);
        f = new(); f.Spread[6] = new(111.5f, 107.5f); f.Spread[8] = new(111.5f, 111); row = f.Report(); check("P2 spread: both off a bit, names both", row.Mistakes.Any(m => m is { Kind: "spread-close", Who: [6, 8] }) && row.Mistakes.All(m => m.Kind != "spread-off"), row);

        // Stacks.
        void Go(uint id, int place) => f.Stack[id] = Mid + 17.5f * (place switch { 0 => new Vector2(-1, 0), 1 => new(0, 1), _ => new(1, 0) });
        f = new() { Marked = [3, 5] }; Go(5, 1); Go(6, 0); Clean("both stacks left, the southern pair swaps", f);
        f = new() { Marked = [3, 5] }; Go(3, 1); Go(4, 0); Clean("both stacks left, the other pair swaps, works too", f);
        f = new() { Marked = [3, 5] }; f.Dead = [(157, 1)]; var swap = f.Report(); check("P2 nobody swapped: on the southern pair", swap.Mistakes is [{ Kind: "p2-swap", Who: [5, 6] }] && !swap.MyFault, swap);
        f = new() { Marked = [3, 5] }; Go(5, 1); One("only one of the pair swapped", f, "p2-swap", [6], "further from the eye");
        f = new(); Go(4, 0); f.Dead = [(157, 4)]; swap = f.Report(); check("P2 wrong stack without a swap", swap.MyFault && swap.Cause is { Kind: "p2-stack-side", Who: [4] } && swap.Advice.Contains("OPPOSITE") && swap.Mistakes.Count == 1, swap);
        f = new(true) { Marked = [4, 6] }; (f.Stack[3], f.Stack[4]) = (f.Stack[4], f.Stack[3]); Clean("far, the right side is upside down, so the second pair swaps", f);
        f = new(true) { Marked = [4, 6] }; One("far, nobody swapped", f, "p2-swap", [3, 4]);
        f = new() { Marked = [3, 5] }; (f.Spread[5], f.Spread[7]) = (f.Spread[7], f.Spread[5]); swap = f.Report(); check("P2 rows already mixed up: nobody is told to have swapped", swap.Mistakes.All(m => !m.Kind.StartsWith("p2-")), swap);
        f = new(); f.Stack[8] = Mid + 17.5f * new Vector2(0.45f, 0.9f); swap = f.Report(); check("P2 beside the gap", swap.Mistakes.Any(m => m is { Kind: "p2-slash", Who: [8], Sure: Sureness.Sure } && m.Text.Contains("8y beside")), swap);

        // Limitless Synergy.
        f = new(); f.Lane[1] = new(112, 92); f.Dead = [(194, 3)];
        var cone = f.Report(); check("P2 tank cone through the group", cone.Cause is { Kind: "p2-cone-tank", Who: [1] } && cone.Headline.StartsWith("P2 LIMITLESS | probably: Max pointed") && cone.Advice == "Not on you", cone);
        f = new() { Archer = Mid + new Vector2(22, 0) }; f.Lane[1] = new(81.6f, 104.8f); One("counterclockwise into the other tank", f, "p2-cone-tank", [1], "clockwise along the wall");
        f = new() { Archer = Mid + new Vector2(22, 0) }; f.Lane[1] = new(81.6f, 104.8f); f.Lane[2] = new(118.4f, 95.2f); Clean("both tanks counterclockwise leaves a lane too", f);
        f = new(); f.Lane[6] = new(103, 88); One("too far north in the lane", f, "p2-cone-stood", [6], "only that lane");
        f = new() { South = 6 }; f.Lane[6] = new(104.8f, 118.4f); f.Lane[2] = new(101, 100); One("tether not taken", f, "p2-tether", [2], "right after the arrow");
        f = new() { South = 6 }; f.Lane[6] = new(104.8f, 118.4f); f.Dead = [(180, 2)]; f.Pile.Add(2); cone = f.Report(); check("P2 tether, tank dead: nobody", cone.Mistakes.Any(m => m is { Kind: "p2-tether-dead", Who: [] }) && cone.Mistakes.All(m => m.Kind != "p2-tether"), cone);
        f = new() { South = 6 }; f.Lane[6] = f.Lane[2]; cone = f.Report(); check("P2 two on one line: silent", cone.Mistakes.All(m => m.Kind != "p2-tether"), cone);
        f = new() { South = 6, Tethers = true }; f.Lane[6] = f.Lane[2]; cone = f.Report(); check("P2 two on one line, but the tether was recorded", cone.Mistakes.Any(m => m is { Kind: "p2-tether", Who: [2] }), cone);
        f = new(); f.Lane[4] = new(100, 104); One("in the arrow", f, "p2-arrow", [4], "hitbox", Sureness.Sure);
        f = new() { Bashed = 5, Pile = [.. All.Except([5u])] }; f.Bait[5] = new(107, 100); f.Bait[1] = f.Bait[2] = Mid; One("a melee pulled the shield", f, "p2-bash", [5], "exact middle");
        f = new() { Bashed = 5, Pile = [.. All] }; f.Bait[5] = new(101, 100); f.Bait[1] = f.Bait[2] = new(94, 100); var bash = f.Report(); check("P2 tanks behind the group", bash.Mistakes.Any(m => m is { Kind: "p2-bash", Who: [1, 2] }), bash);
        f = new(); f.Bait[1] = new(103, 99); bash = f.Report(); check("P2 bait too close to the group", bash.Mistakes.Any(m => m is { Kind: "p2-bash-near", Who: [1] }), bash);
        f = new() { Pile = [.. All] }; One("tank took the shield and the stack", f, "p2-ruin", [1], "10y away", Sureness.Sure);
        f = new(); f.Pile.Remove(2); One("other tank missing from the last stack", f, "p2-pile", [2], "exact middle");
    }
}
