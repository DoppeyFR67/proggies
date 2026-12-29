using System.Numerics;
using Proggies;

/// <summary>Made-up pulls of phase 1.</summary>
static class Phase1Tests
{
    // 1 Max WAR, 2 Ola PLD, 3 Mia NIN, 4 Moe SAM, 5 Rin BRD, 6 Rex BLM, 7 Heidi WHM (me), 8 Hal SCH. Pantokrator numbers go out at 70.
    static readonly Dictionary<string, string> Named = new() { ["Max Test"] = "MT", ["Ola Test"] = "OT", ["Mia Test"] = "M1", ["Moe Test"] = "M2", ["Rin Test"] = "R1", ["Rex Test"] = "R2", ["Heidi Test"] = "H1", ["Hal Test"] = "H2" };

    static Vector2 On(double degrees, float far = 9) => new(100 + far * (float)Math.Sin(degrees * Math.PI / 180), 100 - far * (float)Math.Cos(degrees * Math.PI / 180));

    static WipeReport Report(Pull pull, bool named = true) => PullAnalyzer.Analyze(pull, "H1", named ? Named : new Dictionary<string, string>(), "MTRH");

    public static void Run(Action<string, bool, WipeReport> check)
    {
        Cones(check);
        Lasers(check);
        Groups(check);
        {
            var pull = new Sim().Build();
            pull.Track.Add(new(127.5, [], Foes: new() { [90] = new(100, 100, 0, 4), [91] = new(100, 100, 0, 100, true) }));
            pull.Effects.Add(new(128, 31480, "Atomic Ray", 0, new(100, 100), [.. Enumerable.Range(1, 8).Select(i => new PullHit((uint)i, 900000))], []));
            pull.Deaths.AddRange(Enumerable.Range(1, 8).Select(i => new PullDeath(128.4, (uint)i)));
            var r = Report(pull);
            check("enrage: names what was left and nobody", (r.Headline, r.Advice) == ("P1 ENRAGE | Omega had 4% HP left", "Not enough damage in P1") && r.Faults.Count == 0, r);
        }
        {
            var s = new Sim { Extra = (1, 6, 0) };
            var r = s.Report(); check("extra player in a soaked tower: told to wait behind it", r.Mistakes is [{ Kind: "tower-number", Who: [6], Tip: "wait behind the tower, not in it" }], r);
        }
        {
            var s = new Sim { Clip = (3, 7, [2]) };
            var r = s.Report(); check("tether next to somebody idle: says where to wait", r.Mistakes.Any(m => m.Kind == "tether-near" && m.Who is [2] && m.Tip == "wait by the north and south towers, 15y away from tethers"), r);
        }
    }

    /// <summary>Five pairs of cones on two tanks. Damage is what the second of each pair shows.</summary>
    static Pull Tanks(int war, int pld, bool sim = false)
    {
        var pull = new Pull { Territory = 1122, Me = 7, Sim = sim };
        var made = new Sim().Build();
        pull.Players.AddRange(made.Players); pull.Numbers.AddRange(made.Numbers); pull.Effects.AddRange(made.Effects);
        for (var i = 0; i < 5; i++)
            foreach (var second in new[] { false, true })
                pull.Effects.Add(new(108.8 + 2.08 * i + (second ? 0.05 : 0), 31504, "Diffuse Wave Cannon Kyrios", 0, new(100, 100), [new(1, second ? war : 50000), new(2, pld == 0 ? 0 : second ? pld : 50000)], []));
        return pull;
    }

    static void Cones(Action<string, bool, WipeReport> check)
    {
        check("tank cones: a warrior who survives the full damage had invuln up", Report(Tanks(900000, 0)).Mistakes.Count == 0, Report(Tanks(900000, 0)));
        check("tank cones: two of those are fine too", Report(Tanks(900000, 900000)).Mistakes.Count == 0, Report(Tanks(900000, 900000)));
        var pull = Tanks(900000, 900000); pull.Deaths.Add(new(117.7, 1));
        var r = Report(pull); check("tank cones: died to the last one, so it ran out", r.Headline.EndsWith("Max's invuln ran out before tank cone 5/5") && r.Faults.SequenceEqual([new Fault("Max Test", "invuln")]), r);
        pull = Tanks(900000, 0); pull.Deaths.Add(new(109.3, 1));
        r = Report(pull); check("tank cones: died to the first one, so there was none", r.Cause is { Kind: "invuln", Who: [1] } && r.Cause.Brief == "Max had no invuln for tank cone 1/5", r);
        pull = Tanks(900000, 0); pull.Deaths.Add(new(125, 1));
        r = Report(pull); check("tank cones: a death long after them is something else", r.Mistakes.Count == 0, r);
        r = Report(Tanks(900000, 0, sim: true)); check("tank cones: in the sim the damage counts, nobody dies there", r.Faults.SequenceEqual([new Fault("Max Test", "invuln")]), r);
    }

    static void Lasers(Action<string, bool, WipeReport> check)
    {
        WipeReport Shot(double melee, double ranged, bool named = true, double shift = 0)
        {
            var pull = new Sim().Build();
            var at = new Dictionary<uint, Vector2> { [1] = On(0, 15), [2] = On(2, 15), [3] = On(melee + shift), [4] = On(120 + shift), [5] = On(ranged + shift), [6] = On(160 + shift), [7] = On(272 + shift), [8] = On(86 + shift) };
            pull.Effects.Add(new(108.8, 31505, "Wave Cannon Kyrios", 0, new(100, 100), [new(5, 40000), new(3, 40000)], at));
            return Report(pull, named);
        }
        var r = Shot(210, 200); check("lasers: on the one who left their spot", r.Mistakes is [{ Kind: "laser-spot", Sure: Sureness.Likely, Who: [3], Tip: "spread south-west, inside the hitbox" }] && r.Faults.Count == 1, r);
        r = Shot(235, 228); check("lasers: the other one", r.Mistakes is [{ Kind: "laser-spot", Who: [5], Tip: "spread south, a bit west, inside the hitbox" }], r);
        r = Shot(220, 212); check("lasers: both a bit off names both and counts for nobody", r.Mistakes is [{ Kind: "laser", Who.Length: 2 }] && r.Faults.Count == 0, r);
        r = Shot(210, 200, shift: 60); check("lasers: a group with other spots is not measured by these", r.Mistakes is [{ Kind: "laser" }] && r.Faults.Count == 0, r);
        r = Shot(210, 200, named: false); check("lasers: guessed spots stay a maybe", r.Mistakes is [{ Sure: Sureness.Unsure } or { Kind: "laser" }] && r.Faults.Count == 0, r);
    }

    static void Groups(Action<string, bool, WipeReport> check)
    {
        // Nobody shares a number with their own group: MT M1 R1 H1 are 1 2 3 4, and so are OT M2 R2 H2.
        Dictionary<uint, int> own = new() { [1] = 1, [3] = 2, [5] = 3, [7] = 4, [2] = 1, [4] = 2, [6] = 3, [8] = 4 };
        WipeReport First(float? flames, double later = 0)
        {
            var pull = new Pull { Territory = 1122, Me = 7 };
            var made = new Sim().Build();
            pull.Players.AddRange(made.Players); pull.Effects.AddRange(made.Effects); pull.Numbers.AddRange([made.Numbers[0], new(70, own)]);
            pull.Effects.Add(new(76, 31501, "Flame Thrower", 0, new(100, 100), [], [], Angle: flames));
            if (later > 0) pull.Effects.Add(new(82, 31502, "Guided Missile Kyrios", 1, new(100, 100), [new(1, 20000)], []));
            pull.Effects.Add(new(82 + later, 31503, "Condensed Wave Cannon Kyrios", 0, new(100, 100), [new(3, 20000), new(5, 20000)], []));
            pull.Effects.Add(new(82 + later, 31503, "Condensed Wave Cannon Kyrios", 0, new(100, 100), [new(4, 20000), new(6, 20000), new(8, 20000), new(7, 20000)], []));
            return Report(pull);
        }
        const float quarter = MathF.PI / 2;
        var r = First(quarter); check("first stack: says which side the group starts", r.Mistakes is [{ Kind: "line-missing", Who: [7], Tip: "get into the line stack, your group starts north" }], r);
        r = First(-MathF.PI); check("first stack: flames on north and south turn it clockwise", r.Mistakes is [{ Tip: "get into the line stack, your group starts east, flames were north and south" }], r);
        r = First(null); check("first stack: no angle in older recordings", r.Mistakes is [{ Tip: "get into the line stack" }], r);
        r = First(quarter, 6); check("later stacks: the group has moved on", r.Mistakes.Any(m => m is { Kind: "line-missing", Tip: "get into the line stack" }), r);
    }
}
