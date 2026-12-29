// Made-up pulls for the wipe checker. Run: dotnet run --project tests
using System.Numerics;
using System.Text.Json;
using Proggies;

if (args.Length > 0) return Rerun.Run(args[0]);

var failed = 0;
void Check(string name, bool ok, WipeReport r)
{
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}");
    if (ok) return;
    failed++;
    Console.WriteLine($"     {r.FirstDeath} | cause: {r.Cause?.Sure} {r.Cause?.Text} | job: {r.MyJob}\n     {r.Headline}\n     {r.Advice}");
    foreach (var m in r.Mistakes) Console.WriteLine($"     {m.T} {m.Sure} {m.Text}");
}
bool Has(WipeReport r, Sureness s, string text) => r.Mistakes.Any(m => m.Sure == s && m.Text.Contains(text));

// Me = H1 = 7. Numbers: H1+R1 = 1, M1+H2 = 2, MT+M2 = 3, OT+R2 = 4.
{ var r = new Sim().Report(); Check("a clean pull has no mistakes", r.Mistakes.Count == 0 && r.FirstDeath == "Nobody died.", r); }
{ var r = new Sim().Report(); Check("my job: later in the pair, second spot clockwise", r.MyJob == "number 1 with Rin (BRD): tower 1 south, tether 3 west", r); }
{
    var s = new Sim(); s.Number[8] = 1; s.Number[5] = 2; // H1 with H2: H1 is the earlier one now
    (s.TowerAt[7], s.TowerAt[8], s.TowerAt[5]) = (0, 2, 3); (s.TetherAt[7], s.TetherAt[8], s.TetherAt[5]) = (1, 3, 2);
    var r = s.Report(); Check("my job with H2 as partner: first spot", r.MyJob == "number 1 with Hal (SCH): tower 1 north, tether 3 east" && r.Mistakes.Count == 0, r);
}
{
    var s = new Sim(); s.TowerAt[7] = 0; // I join R1 north, south stays empty
    s.Missed = (1, 2); s.Kill(7, 21);
    var r = s.Report(); Check("both in one tower blames the one on the wrong side", Has(r, Sureness.Likely, "you should have been south") && r.Mine.Count == 1 && r.Cause != null, r);
}
{
    var s = new Sim(); s.TowerAt[5] = 2; s.Missed = (1, 0);
    var r = s.Report(); Check("same, when the partner is wrong it is not on me", Has(r, Sureness.Likely, "Rin (BRD) should have been north") && r.Mine.Count == 0, r);
}
{
    var s = new Sim(); s.TowerAt.Remove(7); s.Missed = (1, 2);
    var r = s.Report(); Check("not soaking at all is certain", Has(r, Sureness.Sure, "you had number 1 and did not soak"), r);
}
{
    var s = new Sim(); s.Extra = (1, 6, 0);
    var r = s.Report(); Check("wrong number in a tower", Has(r, Sureness.Sure, "Rex (BLM) had number 4 but stood in a number 1 tower"), r);
}
{
    var s = new Sim(); (s.TowerAt[5], s.TowerAt[7]) = (s.TowerAt[7], s.TowerAt[5]); (s.TetherAt[5], s.TetherAt[7]) = (s.TetherAt[7], s.TetherAt[5]);
    var r = s.Report(); Check("a clean swap is not a mistake", r.Mistakes.Count == 0, r);
}
{
    var s = new Sim(); s.TetherAt[7] = 1;
    var r = s.Report(); Check("tether to the partner's side", Has(r, Sureness.Likely, "you took the tether east, should have been west") && Has(r, Sureness.Likely, "tethers were too close") && !Has(r, Sureness.Likely, "Rin (BRD) took"), r);
}
{
    var s = new Sim(); s.TetherAt[7] = 0;
    var r = s.Report(); Check("tether onto a tower side", Has(r, Sureness.Likely, "you took the tether north, should have been west"), r);
}
{
    var s = new Sim(); s.TetherOut[7] = 6; s.Clip = (3, 7, [1]);
    var r = s.Report(); Check("tether not far enough out", Has(r, Sureness.Likely, "you were only 6y out with the tether and hit Max (WAR)"), r);
}
{
    var s = new Sim(); s.Late = (3, 7, 6);
    var r = s.Report(); Check("tether not picked up", r.Mistakes.Count == 1 && r.Mistakes[0] is { Sure: Sureness.Sure } && r.Mistakes[0].Text.Contains("you should have taken the tether from Rex (BLM) but didn't"), r);
}
{
    var s = new Sim(); s.TowerAt[1] = 0; s.Missed = (3, 2); // MT + M2 pair, both north
    var open = s.Report(); var lpdu = s.Report("MTRH"); var tanks = s.Report("TMRH");
    Check("tank and melee pair without a confirmed priority stays unsure", Has(open, Sureness.Unsure, "both took the north tower"), open);
    Check("MTRH: melee goes first, tank was wrong", Has(lpdu, Sureness.Likely, "Max (WAR) should have been south"), lpdu);
    Check("TMRH: tank goes first, melee was wrong", Has(tanks, Sureness.Likely, "Moe (SAM) should have been south"), tanks);
}
{
    var s = new Sim(); s.Kill(5, 15); s.TowerAt.Remove(5); s.Missed = (1, 0);
    var r = s.Report(); Check("a dead player is not blamed for the empty tower", Has(r, Sureness.Sure, "Rin (BRD) was already dead") && !Has(r, Sureness.Sure, "did not soak") && r.Cause == null, r);
}
{
    var s = new Sim(); s.Panto(31501, 7, [7]); s.Kill(7, 80);
    var r = s.Report(); Check("chat: my own mistake", r.Headline.EndsWith("| Flame Thrower hit YOU") && r.Advice == "FIX: move with the rotation" && r.MyFault, r);
    Check("flame thrower", r.Cause?.Text == "you got hit by a Flame Thrower" && r.FirstDeath.Contains("you died first, to Flame Thrower"), r);
}
{
    var s = new Sim(); s.Panto(31502, 5, [5, 7]); s.Panto(31503, 0, [8, 1]); s.Panto(31504, 1, [1, 2, 7]); s.Panto(31505, 6, [6, 4]);
    var r = s.Report(); Check("missile, line stack, tank cone and final lasers", Has(r, Sureness.Likely, "you got hit by Rin (BRD)'s missile") && Has(r, Sureness.Sure, "only 2 took") && Has(r, Sureness.Sure, "you stood in a tank cone") && Has(r, Sureness.Likely, "Rex (BLM) and Moe (SAM)"), r);
}
{
    // From a real pull: the M1 never took the tether from me, and everything after that was fallout.
    var pull = new Pull { Territory = 1122, Me = 7 };
    foreach (var (id, name, job) in new (uint, string, string)[] { (1, "Pol A", "PLD"), (2, "Exa A", "GNB"), (3, "Nia A", "RPR"), (4, "Edd A", "DRG"), (5, "Aur A", "MNK"), (6, "Bre A", "SMN"), (7, "Me A", "WHM"), (8, "Ror A", "SGE") }) pull.Players.Add(new(id, name, job));
    pull.Numbers.Add(new(14.9, new() { [7] = 1, [6] = 1, [3] = 2, [1] = 2, [5] = 3, [4] = 3, [8] = 4, [2] = 4 }));
    Vector2 Deg(float deg, float r) => new Vector2(100, 100) + r * new Vector2(MathF.Sin(deg * MathF.PI / 180), -MathF.Cos(deg * MathF.PI / 180));
    void Fx(double t, uint action, uint main, Vector2 src, uint[] hit, Dictionary<uint, Vector2> at) => pull.Effects.Add(new(t, action, action == 31492 ? "Storage Violation" : "Blaster", main, src, [.. hit.Select(h => new PullHit(h, 20000))], at));
    void Round(double t, (uint Id, float Deg)[] towers, (uint Id, float Deg)[] tethers)
    {
        var at = towers.ToDictionary(x => x.Id, x => Deg(x.Deg, 12)); foreach (var x in tethers) at[x.Id] = Deg(x.Deg, 15);
        foreach (var x in towers) Fx(t, 31492, 0, Deg(x.Deg, 12), [x.Id], at);
        foreach (var x in tethers) Fx(t + 0.1, 31498, x.Id, new(100, 99), [x.Id], at);
    }
    Round(28.3, [(6, 104), (7, 284)], [(5, 180), (4, 0)]);
    Round(37.4, [(1, 346), (3, 76)], [(2, 180), (8, 270)]);
    Round(46.3, [(4, 166), (5, 256)], [(6, 0), (7, 90)]);
    var last = new Dictionary<uint, Vector2> { [1] = Deg(90, 10), [7] = Deg(90, 6), [3] = Deg(60, 5), [4] = Deg(100, 8), [2] = Deg(14, 12), [8] = Deg(194, 12) };
    Fx(55.27, 31498, 1, new(100, 99), [1, 3, 7, 4], last);
    Fx(55.27, 31498, 7, new(100, 99), [7, 2, 3, 1], last);
    Fx(55.33, 31492, 0, Deg(14, 12), [2], last);
    Fx(55.33, 31492, 0, Deg(194, 12), [8], last);
    pull.Deaths.Add(new(55.3, 7));
    var named = new Dictionary<string, string> { ["Pol A"] = "MT", ["Nia A"] = "M1", ["Aur A"] = "R1" };
    var r = PullAnalyzer.Analyze(pull, "H1", named, "TMRH");
    Check("real pull: names who should have taken my tether", r.Cause is { Sure: Sureness.Sure } && r.Cause.Text == "Nia (RPR) should have taken the tether from you but didn't" && r.Mine.Count == 0, r);
    Check("chat: someone else's fault", (r.Headline, r.Advice, r.MyFault) == ("LOOP 4/4 | Nia didn't take YOUR tether", "Not on you", false), r);
    Check("real pull: my job with a fake ranged", r.MyJob == "number 1 with Bre (SMN): tower 1 west, tether 3 east", r);
}
{
    // Second real pull: a clean loop, then two of my group were missing from the first line stack.
    Dictionary<uint, int> second = new() { [7] = 1, [8] = 4, [5] = 2, [3] = 4, [4] = 2, [2] = 3, [6] = 1, [1] = 3 };
    WipeReport Panto(params (double T, uint Action, uint Main, uint[] Hit)[] hits)
    {
        var pull = new Pull { Territory = 1122, Me = 7 };
        foreach (var (id, name, job) in new (uint, string, string)[] { (1, "Pol A", "PLD"), (2, "Exa A", "GNB"), (3, "Nia A", "RPR"), (4, "Edd A", "DRG"), (5, "Aur A", "MNK"), (6, "Bre A", "SMN"), (7, "Me A", "WHM"), (8, "Ror A", "SGE") }) pull.Players.Add(new(id, name, job));
        pull.Numbers.Add(new(14.9, new() { [7] = 4, [8] = 1, [5] = 1, [3] = 2, [4] = 4, [2] = 2, [6] = 3, [1] = 3 }));
        pull.Numbers.Add(new(68.4, second));
        foreach (var (t, action, main, hit) in hits) pull.Effects.Add(new(t, action, "Kyrios", main, new(100, 100), [.. hit.Select(h => new PullHit(h, 20000))], []));
        pull.Deaths.AddRange([new(80.5, 1), new(81, 3)]);
        return PullAnalyzer.Analyze(pull, "H1", new Dictionary<string, string> { ["Pol A"] = "MT", ["Nia A"] = "M1", ["Aur A"] = "R1" }, "TMRH");
    }
    var r = Panto((80.44, 31503, 0, [1]), (80.44, 31502, 6, [6]), (80.44, 31502, 7, [7, 3]), (80.44, 31503, 0, [2, 4, 8]), (86.46, 31503, 0, [6, 2, 8]), (92.45, 31503, 0, [6, 8]), (92.45, 31503, 0, [7, 5]));
    Check("real pull: names who was missing from the line stack", r.Cause?.Text == "Pol (PLD)'s line stack only had 1: Nia (RPR) and Aur (MNK) should have been in it", r);
    Check("chat: likely causes say probably", (r.Headline, r.Advice) == ("PANTO 1/4 | probably: Nia + Aur missing from Pol's line stack", "Not on you"), r);
    Check("real pull: standing in my missile is not on me", Has(r, Sureness.Likely, "Nia (RPR) got hit by your missile") && r.Mine.Count == 0, r);
    Check("real pull: later line stacks were short because of deaths", Has(r, Sureness.Sure, "your line stack only had 2: Nia (RPR) already dead") || Has(r, Sureness.Sure, "Nia (RPR) already dead"), r);
    r = Panto((80.44, 31503, 0, [1, 3, 5]), (80.44, 31502, 7, [7, 3]), (80.44, 31503, 0, [2, 4, 8]));
    Check("my missile into the group is on me", r.Mine.Count == 1 && r.Mine[0].Contains("your missile was too close"), r);
    r = Panto((80.44, 31503, 0, [1, 3]), (80.44, 31503, 0, [2, 4, 8, 5]));
    Check("line stack: someone went to the other one", Has(r, Sureness.Likely, "Aur (MNK) should have been in it (Aur (MNK) went to the other one)"), r);
    r = Panto((80.44, 31503, 0, [1, 3, 5]), (80.44, 31503, 0, [2, 4, 8]), (86.46, 31503, 0, [1, 3, 8]));
    Check("sharing a number and a line means nobody swapped", r.Mistakes.Any(m => m.Kind == "swap-missed") == false, r);
    second = new() { [7] = 4, [5] = 4, [3] = 1, [6] = 1, [2] = 2, [8] = 2, [1] = 3, [4] = 3 };
    r = Panto((80.47, 31503, 0, [5, 7, 2, 1, 4]), (80.47, 31502, 3, [3]), (80.47, 31503, 0, [5, 7, 2, 1, 4]), (80.47, 31502, 6, [6]));
    Check("real pull: both stacks on one side names who was in the wrong group", r.Headline == "PANTO 1/4 | probably: Edd + Aur stacked with the wrong group" && r.Mistakes.Count == 1, r);
    r = Panto((80.47, 31503, 0, [1, 5, 7]), (80.47, 31503, 0, [4, 8, 2]));
    Check("a pair that did not swap is found by its shared line", r.Mistakes.Any(m => m.Kind == "swap-missed" && m.Text.Contains("Aur (MNK) should have swapped")), r);
}
{
    var s = new Sim(); s.Late = (2, 2, 7); s.Kill(2, 25);
    var r = s.Report(); Check("tether not taken because that player was dead", Has(r, Sureness.Sure, "because Ola (PLD) was already dead"), r);
}
{ var s = new Sim { Territory = 1 }; s.TowerAt.Remove(7); s.Kill(7, 21); var r = s.Report(); Check("chat: unknown cause", r.Headline.StartsWith("WIPE 0:21 | YOU died to ") && r.Headline.EndsWith("cause unclear") && !r.MyFault, r); Check("other duties only list deaths", r.Mistakes.Count == 0 && r.Deaths.Count == 1, r); }
{ var s = new Sim(); s.Players = 5; var r = s.Report(); Check("a half-filled party does not crash", r.Mistakes.Count == 0, r); }
{
    var s = new Sim(); s.TowerAt[5] = 2; s.TowerAt.Remove(7); s.Missed = (1, 0); s.Kill(7, 20.5);
    var r = s.Report(); Check("partner took my tower: on them, not on me", r.Cause is { Kind: "tower-stolen" } && r.Headline == "LOOP 1/4 | probably: Rin took YOUR tower, belonged north" && !r.MyFault, r);
}
{
    var s = new Sim(); s.TowerAt.Remove(7); s.Fill = (1, 2, 6);
    var r = s.Report(); Check("wrong number took my tower: not on me", Has(r, Sureness.Sure, "Rex (BLM) had number 4") && r.Mine.Count == 0, r);
}
{
    var s = new Sim(); s.Late = (3, 7, 3); // Mia has number 2 and held nothing in round 2
    var r = s.Report(); Check("someone walked through my tether: on them", Has(r, Sureness.Likely, "Mia (NIN) ended up with a tether that belonged to you") && r.Mine.Count == 0, r);
}
{
    var s = new Sim(); s.TetherOut[7] = 13; s.Clip = (3, 7, [1]);
    var r = s.Report(); Check("tether hit someone in their own tower: on the holder", Has(r, Sureness.Likely, "your tether was too close to the tower") && r.Mistakes.Count == 1, r);
}
{
    var s = new Sim(); s.Panto(31500, 0, [6]); s.Skip(5); s.Panto(31500, 0, [7]); s.Kill(7, 85.5);
    var r = s.Report(); Check("a survived mistake is not the cause of a later death", r.Headline.EndsWith("| puddle hit YOU") && r.MyFault, r);
}
{
    var s = new Sim(); s.Kill(1, 30); s.Raise(1, 40); s.Panto(31500, 0, [7]); s.Kill(7, 80);
    var r = s.Report(); Check("a raised death did not start the wipe", r.FirstDeath.Contains("you died first") && r.Cause?.Kind == "puddle", r);
    Check("a raised player counts as alive again", !r.Mistakes.Any(m => m.Text.Contains("Max (WAR) was already dead") && m.T > 40), r);
}
{
    var s = new Sim(); s.Panto(31502, 7, [7, 5]); s.Panto(31502, 5, [5, 7]); s.Kill(7, 80);
    var r = s.Report(); Check("two missiles on one side: not told to stack", r.Mistakes.Count == 1 && r.Cause is { Kind: "missile-both", Sure: Sureness.Unsure } && r.Advice == "FIX: go to the opposite side of your own group" && r.Faults.Count == 0, r);
}
{
    var s = new Sim(); s.Panto(31503, 0, [1, 5, 7]); s.Kill(7, 80);
    var r = s.Report(); Check("a full stack that kills means low HP", r.Headline == "PANTO 1/4 | probably: HP too low for a normal hit: YOU" && r.Advice.StartsWith("Mechanic was fine") && !r.MyFault, r);
}
{
    var s = new Sim(); s.Panto(31505, 1, [1, 2]);
    var r = s.Report(); Check("tanks may share the final lasers", r.Mistakes.Count == 0, r);
}
{
    var s = new Sim(); s.Panto(31500, 0, [6]); s.Skip(5); s.Panto(31500, 0, [7]); s.Kill(7, 85.5); s.Skip(5); s.Panto(31500, 0, [5]);
    var r = s.Report(); Check("faults: survived ones count, fallout does not", string.Join(",", r.Faults.Select(f => f.Name + f.Kind)) == "Rex Testpuddle,Heidi Testpuddle", r);
    var b = new FailBoard(); b.Add(r.Faults); b.Add([new("Heidi Test", "puddle"), new("Heidi Test", "flame")]);
    var top = b.Rows()[0];
    Check("scoreboard: totals and repeats", b.Pulls == 2 && top.Name == "Heidi Test" && top.Total == 3 && top.Kinds[0] == ("puddle", 2), r);
    Check("scoreboard: chat text", b.Repeats("puddle", ["Heidi Test"]) == " (2x tonight)" && b.Repeats("puddle", ["Rex Test"]) == "" && b.Repeats("puddle", ["Rex Test", "Heidi Test"]) == " (Heidi 2x tonight)", r);
}
{
    var r = new Sim().Report();
    void Is(string name, bool ok) => Check(name, ok, r);
    RaidPlayer[] party = [new(1, "A A", "PLD"), new(2, "B B", "GNB"), new(3, "C C", "RPR"), new(4, "D D", "DRG"), new(5, "E E", "MNK"), new(6, "F F", "SMN"), new(7, "G G", "WHM"), new(8, "H H", "SGE")];
    var auto = PullAnalyzer.Assign(party, new Dictionary<string, string>());
    Is("spots: two of a role are a guess, a lone caster is not", auto.Where(a => !a.Guessed).Select(a => a.Player.Id).SequenceEqual([6u]) && auto.Select(a => a.Spot).Distinct().Count() == 8);
    var set = PullAnalyzer.Assign(party, new Dictionary<string, string> { ["A A"] = "MT", ["C C"] = "M1", ["E E"] = "R1", ["G G"] = "H1" });
    Is("spots: with four picked the rest is certain", set.All(a => !a.Guessed) && string.Join(",", set.Select(a => a.Player.Id)) == "3,4,1,2,5,6,7,8");
    Is("spots: alone or empty does not crash", PullAnalyzer.Assign([party[0]], new Dictionary<string, string>()).Count == 1 && PullAnalyzer.Assign([], new Dictionary<string, string>()).Count == 0);
    Is("orders", PullAnalyzer.IsOrder("tmrh") && !PullAnalyzer.IsOrder("MTRR") && !PullAnalyzer.IsOrder(""));
    var s = new Sim(); s.Kill(7, 20); s.Raise(7, 30); s.Panto(31500, 0, [7]);
    var pull = s.Build(); var copy = PullFile.Read(PullFile.Write(pull));
    Is("a saved pull reads back the same", PullFile.Write(copy) == PullFile.Write(pull) && copy.Effects.Count == pull.Effects.Count && copy.Effects[0].Positions.Count == 8 && copy.Effects[0].Positions[5] == pull.Effects[0].Positions[5] && copy.Raises.Count == 1);
}
{
    // Real pull: a melee 13y out was farther than one tank, and the cone aimed at them also hit two others.
    var pull = new Sim().Build();
    var at = new Dictionary<uint, Vector2> { [1] = new(100, 88), [2] = new(100, 86), [3] = new(93, 107), [4] = new(111.4f, 106.3f), [5] = new(97, 108), [6] = new(103, 108), [7] = new(91, 99), [8] = new(109, 99) };
    pull.Effects.Add(new(107.2, 31504, "Diffuse Wave Cannon Kyrios", 0, new(100, 100), [new(8, 78506), new(6, 81232), new(4, 1617040)], at));
    var r = PullAnalyzer.Analyze(pull, "H1", new Dictionary<string, string>(), "MTRH");
    Check("tank cone: on whoever pulled it, not on those hit with them", r.Faults.Count == 1 && r.Faults[0] == new Fault("Moe Test", "cone-bait"), r);
}
{
    // Dragging players between slots.
    List<RaidPlayer> party = [new(1, "Tank A", "PLD"), new(2, "Tank B", "GNB"), new(3, "Mel A", "RPR"), new(4, "Mel B", "DRG"), new(5, "Fake R", "MNK"), new(6, "Cast", "SMN"), new(7, "Heal A", "WHM"), new(8, "Heal B", "SGE")];
    var config = new Configuration();
    string Now() => string.Join(" ", PullAnalyzer.Assign(party, config.SpotsFor(party)).OrderBy(a => a.Player.Id).Select(a => a.Spot));
    void Drag(int who, string spot) => config.Move(party[who - 1], spot, PullAnalyzer.Assign(party, config.SpotsFor(party)), party);
    void Expect(string what, string spots) { var now = Now(); Console.WriteLine($"{(now == spots ? "ok  " : "FAIL")} {what}: {now}"); if (now != spots) failed++; }
    Drag(1, "MT"); Drag(3, "M1"); Drag(5, "R1"); Drag(7, "H1");
    Expect("four placed, the other four fill in", "MT OT M1 M2 R1 R2 H1 H2");
    Drag(4, "M1");
    Expect("dropping on a placed player swaps the two", "MT OT M2 M1 R1 R2 H1 H2");
    Drag(2, "MT"); Drag(8, "H1");
    Expect("tanks and healers swap too", "OT MT M2 M1 R1 R2 H2 H1");
    config = new();
    Drag(4, "M1"); Drag(5, "R1");
    Expect("the other melee moves to M2 by itself", "MT OT M2 M1 R1 R2 H1 H2");
    if (config.Spots.Count != 2) { Console.WriteLine("FAIL automatic players must stay automatic"); failed++; }
}
foreach (var ahead in new[] { true, false })
{
    // Both groups walk clockwise. Someone 35 degrees ahead drops a puddle, and a group member who would walk into it dodges and misses the stack.
    var pull = new Sim().Build();
    static Vector2 On(double degrees, float far = 9) => new(100 + far * (float)Math.Sin(degrees * Math.PI / 180), 100 - far * (float)Math.Cos(degrees * Math.PI / 180));
    Dictionary<uint, Vector2> Places(double t) => new() { [1] = On(8 * t), [3] = On(8 * t + 4), [5] = On(8 * t - 4), [7] = On(8 * t + (ahead ? 38 : 0)), [2] = On(8 * t + 180), [4] = On(8 * t + 184), [6] = On(8 * t + 176), [8] = On(8 * t + 178) };
    for (var t = 78.0; t < 90; t += 0.25) pull.Track.Add(new(t, Places(t - 78)));
    pull.Effects.Add(new(84, 31500, "Ballistic Impact", 0, new(100, 100), [new(3, 40000)], Places(6), Places(3)[7]));
    var r = PullAnalyzer.Analyze(pull, "H1", new Dictionary<string, string>(), "MTRH");
    Check(ahead ? "puddle in front of the group: on whoever dropped it" : "puddle from inside the group: on whoever stayed in it",
        r.Faults.Count == 1 && r.Faults[0] == (ahead ? new Fault("Heidi Test", "puddle-front") : new Fault("Mia Test", "puddle")), r);
}
foreach (var (damage, want) in new[] { (55000, "would probably have saved"), (500000, "One-shot") })
{
    var pull = new Pull { Territory = 1, Me = 7, Level = 90 };
    foreach (var (id, name, job) in new (uint, string, string)[] { (1, "Pol A", "PLD"), (2, "Exa A", "GNB"), (3, "Nia A", "RPR"), (4, "Edd A", "DRG"), (5, "Xen A", "MCH"), (6, "Bre A", "SMN"), (7, "Me A", "WHM"), (8, "Ror A", "SGE") }) pull.Players.Add(new(id, name, job));
    pull.Uses.AddRange([new(-10, 5, 16889), new(50, 1, 7535), new(10, 2, 7535), new(55, 7, 16536), new(60, 6, 7560)]);
    pull.Deaths.Add(new(59, 8)); // the sage is dead already
    pull.Effects.Add(new(75, 1, "Big Hit", 4, new(100, 100), [new(4, damage, 50000, 80000, 0, ["Temperance"])], [], null, ["Addle"]));
    pull.Deaths.Add(new(75.5, 4));
    var r = PullAnalyzer.Analyze(pull, "", new Dictionary<string, string>(), "MTRH");
    var m = r.Mits.Single();
    var ready = string.Join("; ", m.Ready);
    // Pol's Reprisal is on cooldown, Exa's is back after 60 s; Tactician from before the pull has 5 s to go; Addle and Temperance are up; the sage is dead.
    var good = ready == "Reprisal (Exa); Feint (Nia + Edd); Dismantle (Xen); Divine Veil (Pol); Passage of Arms (Pol, if standing still); Heart of Light (Exa)" && m.OnPlayer.SequenceEqual(["Temperance"]) && m.OnBoss.SequenceEqual(["Addle"]) && m.Verdict.Contains(want);
    Console.WriteLine($"{(good ? "ok  " : "FAIL")} mits at a death ({damage}): ready {ready} | {m.Verdict}");
    if (!good) failed++;
}
{
    // Two hits at the same moment kill together; the second player still has 1% max HP from their tether.
    var pull = new Pull { Territory = 1, Me = 7, Level = 90 };
    foreach (var (id, name, job) in new (uint, string, string)[] { (3, "Nia A", "RPR"), (4, "Edd A", "DRG"), (7, "Me A", "WHM") }) pull.Players.Add(new(id, name, job));
    pull.Effects.Add(new(37, 31498, "Blaster", 3, new(100, 100), [new(3, 20000, 80000, 80000, 0, [])], [], null, []));
    pull.Effects.Add(new(46, 1, "Tower", 4, new(100, 100), [new(3, 52000, 800, 800, 0, []), new(4, 52000, 74000, 74000, 0, [])], [], null, []));
    pull.Effects.Add(new(46.04, 1, "Tower", 4, new(100, 100), [new(3, 57000, 800, 800, 0, []), new(4, 57000, 74000, 74000, 0, [])], [], null, []));
    pull.Deaths.AddRange([new(47, 4), new(47.1, 3)]);
    var m = PullAnalyzer.Analyze(pull, "", new Dictionary<string, string>(), "MTRH").Mits;
    var good = m.Count == 2 && m[0].Hit.StartsWith("2 hits at once: Tower (109") && m[0].Verdict.StartsWith("Not enough even with everything, Edd needed 32") && m[1].Verdict.Contains("tether the round before") && m[1].Hopeless;
    Console.WriteLine($"{(good ? "ok  " : "FAIL")} double hit and cut max HP: {string.Join(" | ", m.Select(x => x.Hit + ": " + x.Verdict))}");
    if (!good) failed++;
}
foreach (var (name, others, hit, want) in new[] { ("alone", false, false, "Nia ran into the wall"), ("reset", true, false, "Nia + Edd walled it, no mistake seen"), ("killed by a hit at the edge", false, true, "Nia died to Big Hit") })
{
    var pull = new Pull { Territory = PullAnalyzer.OmegaProtocol, Me = 7, Level = 90 };
    foreach (var (id, who, job) in new (uint, string, string)[] { (3, "Nia A", "RPR"), (4, "Edd A", "DRG"), (7, "Me A", "WHM"), (8, "Ror A", "SGE") }) pull.Players.Add(new(id, who, job));
    for (var t = 8.0; t < 16; t += 0.25) pull.Track.Add(new(t, new() { [3] = new(100 + Math.Min(21, 10 + 5 * (float)Math.Max(0, t - 8)), 100), [4] = new(100, 100 + (others ? Math.Min(21, 10 + 5 * (float)Math.Max(0, t - 10)) : 10)), [7] = new(100, 95), [8] = new(95, 100) }));
    if (hit) pull.Effects.Add(new(9.5, 1, "Big Hit", 3, new(100, 100), [new(3, 90000, 80000, 80000, 0, [])], [], null, []));
    pull.Deaths.Add(new(10, 3));
    pull.Deaths.Add(new(12, 4));
    if (!others) pull.Effects.Add(new(11.5, 1, "Late Hit", 4, new(100, 100), [new(4, 90000, 70000, 70000, 0, [])], [], null, []));
    var r = PullAnalyzer.Analyze(pull, "", new Dictionary<string, string>(), "MTRH");
    var good = r.Headline.Contains(want) && r.Faults.Count(f => f.Kind == "wall") == (name == "alone" ? 1 : 0);
    Console.WriteLine($"{(good ? "ok  " : "FAIL")} wall, {name}: {r.Headline}");
    if (!good) failed++;
}
{
    var pull = new Pull { Territory = 1, Me = 7, Level = 90, Length = 4 };
    pull.Players.AddRange([new(3, "Nia A", "RPR"), new(7, "Me A", "WHM")]);
    for (var t = 0; t <= 4; t++) pull.Track.Add(new(t, new() { [3] = new(100 + t * 2, 100), [7] = t < 3 ? new(90, 100) : new(110, 100) }, new() { [3] = 80, [7] = 50 }, t >= 2 ? [new(3, 0x40000001)] : null, new() { [0x40000001] = new(100, 95, 3, 90) }, new() { [3] = t % 2 == 0 ? 3 : -3 }));
    pull.Effects.Add(new(3, 5, "Puddle", 0, new(100, 100), [new(3, 100)], [], new(104, 100)));
    pull.Effects.Add(new(3, 6, "Laser", 0, new(100, 100), [new(3, 50)], new() { [3] = new(106, 100) }));
    pull.Deaths.Add(new(3.5, 3));
    pull.Raises.Add(new(3.9, 3));
    var r = new Replay(PullFile.Read(PullFile.Write(pull))); // also checks that everything survives saving
    AttackShape? Look(uint id) => id == 5 ? new(ShapeKind.Circle, 5, Warn: 2) : id == 6 ? new(ShapeKind.Line, 50, 6) : null;
    var (early, soon, hit) = (r.Shapes(0.5, Look), r.Shapes(2, Look), r.Shapes(3.1, Look));
    // The direction must turn the short way round, across the jump from 180 to -180 degrees.
    var good = r.Where(3, 1.5) == new Vector2(103, 100) && r.Where(7, 2.5) == new Vector2(110, 100) // walks, but jumps when it is too far
        && !r.Dead(3, 3.4) && r.Dead(3, 3.6) && !r.Dead(3, 4) && early.Count == 0 && soon.Count == 1 && !soon[0].Landed && soon[0].At == new Vector2(104, 100)
        && hit.Count == 2 && hit.All(s => s.Landed) && Math.Abs(hit[1].Angle - Math.PI / 2) < 0.01 && r.Tethers(1).Count == 0 && r.Tethers(2.5) is [var line] && line.To == new Vector2(100, 95)
        && r.Foes(1)[0] is { Hp: 90 } foe && foe.At == new Vector2(100, 95) && Math.Abs(Math.Abs(r.Facing(3, 0.5)!.Value) - MathF.PI) < 0.01 && r.Players(3.1)[0] is { HitAgo: < 0.2f, Hp: 0.8f, Dead: false } && r.Log(3.6)[0] == "Nia died";
    Console.WriteLine($"{(good ? "ok  " : "FAIL")} replay");
    if (!good) failed++;
}
{
    void Say(string name, bool good) { Console.WriteLine($"{(good ? "ok  " : "FAIL")} {name}"); if (!good) failed++; }
    MapShape Shape(ShapeKind kind, float range, float width = 0, float fan = 90, float angle = 0, float inner = 0) => new(kind, new(100, 100), range, width, fan, angle, true, 1, inner);

    // The drawn pieces must cover exactly what counts as inside.
    var random = new Random(1);
    static bool Covers(Vector2[] piece, Vector2 p)
    {
        var (left, right) = (false, false);
        for (var i = 0; i < piece.Length; i++)
        {
            var (a, b) = (piece[i], piece[(i + 1) % piece.Length]);
            var side = (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
            if (side > 1e-4f) left = true; else if (side < -1e-4f) right = true;
        }
        return !(left && right);
    }
    foreach (var s in new[] { Shape(ShapeKind.Circle, 8), Shape(ShapeKind.Donut, 20, inner: 10), Shape(ShapeKind.Cone, 15, fan: 60, angle: 1), Shape(ShapeKind.Cone, 15, fan: 270, angle: -2), Shape(ShapeKind.Line, 18, 6, angle: 2.5f), Shape(ShapeKind.Cross, 18, 6, angle: 0.4f) })
    {
        var fill = s.Outline().Fill;
        var wrong = 0;
        for (var i = 0; i < 4000; i++)
        {
            var p = new Vector2(100 + (random.NextSingle() - 0.5f) * 50, 100 + (random.NextSingle() - 0.5f) * 50);
            if (fill.Any(f => Covers(f, p)) != s.Inside(p)) wrong++;
        }
        Say($"{s.Kind} {s.Fan} is drawn where it hits ({wrong} of 4000 off)", wrong <= 12); // curves are drawn with straight pieces
    }

    Say("sizes from marker names", ShapeBook.FanOf("er_gl_fan120_1bf") == 120 && ShapeBook.FanOf("general_1bf") == null && ShapeBook.HoleOf("gl_sircle_2010bf", 20) == 10 && ShapeBook.HoleOf("gl_sircle_2010bf", 30) == null);
    Say("sources in order", ShapeBook.Fan(31504, null, null, [], () => null) == (120, true) && ShapeBook.Fan(1, null, "vfx/omen/eff/gl_fan030_1bf.avfx", [], () => null) == (30, true)
        && ShapeBook.Fan(1, null, null, ["gl_fan060_1bf"], () => null) == (60, true) && ShapeBook.Fan(1, null, null, ["gl_fan060_1bf"], () => (90, true)) == (90, true) && ShapeBook.Fan(1, null, null, [], () => null).Sure == false);

    var pull = new Pull { Territory = 1, Me = 1, Height = 5 };
    pull.Players.AddRange([new(1, "Me A", "WHM"), new(2, "Bo B", "RPR")]);
    var at = new Dictionary<uint, Vector2> { [1] = new(110, 100), [2] = new(100, 112) };
    pull.Effects.Add(new(5, 7, "Cone", 0, new(100, 100), [new(1, 100)], at, null, null, 1.5f, 0x40000001, 3));
    pull.Effects.Add(new(8, 8, "Charge", 2, new(100, 112), [new(2, 100)], at, null, null, 0, 0x40000001, 3));
    pull.Casts.Add(new(2, 0x40000001, 7, 3, 0, new(100, 100), 1.5f, new(100, 100), 3));
    pull.Casts.Add(new(6, 0x40000001, 8, 2, 2, new(100, 100), 0, new(100, 112), 3));
    pull.Looks.Add(new(0x40000001, "Boss", 0, null, null, null, 0, false, false, 11, 0, 3, 1, 0));
    pull.Looks.Add(new(0x40000001, "Boss", 0, null, null, null, 0, false, false, 11, 0, 4, 2, 6));
    var scene = new PullScene { Game = "x" };
    for (var i = 0; i <= 100; i++) scene.Track.Add(new(i / 10.0, at, Up: new() { [1] = 7, [2] = 5 }));
    scene.Effects.Add(new("vfx/omen/eff/a.avfx", new(1, 2, 3), new(0, 0, 0, 1), new(4), 1, double.MaxValue, 3));
    scene.EffectMoves.Add(new(2, 0, new(2, 2, 3), new(0, 0, 0, 1)));
    scene.Triggers.Add(new(3, 0, 5));
    scene.Anims.AddRange([new(1, 2, 0, 34), new(2, 2, 1, 900), new(4, 2, 0, 50), new(4.5, 2, 1, 0)]);
    scene.Lights.Add(new(new(1), new(0, 0, 0, 1), new(1), 2, 1, new(1, 0.5f, 0), 3, 1, new(0), 1, 45, 10, 20, float.PositiveInfinity, 0.1f, 50, 0, double.MaxValue));
    scene.Env.Add(new(0, [1, 2, 3], 4, 5));
    var file = Path.GetTempFileName();
    scene.Write(file);
    var back = PullScene.Read(file);
    File.Delete(file);
    Say("the big recording survives saving", back.Effects[0] == scene.Effects[0] && back.EffectMoves[0] == scene.EffectMoves[0] && back.Triggers[0] == scene.Triggers[0] && back.Lights[0] == scene.Lights[0]
        && !back.Lights[0].Usable && (back.Lights[0] with { ShadowRange = 1 }).Usable && back.Env[0].State.SequenceEqual(new byte[] { 1, 2, 3 }) && back.Anims.SequenceEqual(scene.Anims) && back.Track.Count == 101);

    pull.Scene = back;
    var r = new Replay(pull);
    pull.Scene = null;
    Say("animations, height and looks", r.Pose(2, 0.5) == null && r.Pose(2, 3) == 34 && r.Pose(2, 4) == 50 && r.Anims(1, 2).Single().Id == 900 && !r.Anims(2, 3.9).Any() && r.Up(1, 3) == 2 && r.Up(2, 3) == 0
        && r.LookOf(0x40000001, 5)?.Model == 1 && r.LookOf(0x40000001, 7)?.Model == 2);
    AttackShape? Look(uint id) => id == 7 ? new(ShapeKind.Cone, 10, Fan: 30, Reach: true) : id == 8 ? new(ShapeKind.Line, 40, 4, Charge: true) : null;
    var (none, warning, charge) = (r.Shapes(1.9, Look), r.Shapes(3, Look), r.Shapes(7, Look));
    Say("a warning uses the numbers of the cast", none.Count == 0 && warning is [{ Landed: false, Range: 13, Angle: 1.5f }] && charge.Count == 1 && charge[0].Range == 12 && charge[0].At == new Vector2(100, 100) && charge[0].Angle == 0);
    var ghosts = r.Ghosts(5.5, Look, 1.5);
    pull.Casts.Add(new(9, 3, 9, 1, 0, new(0, 0), float.NaN, new(float.PositiveInfinity, 0)));
    Say("a broken number does not cost the pull", PullFile.Read(PullFile.Write(pull)).Casts[^1] is { Place: { X: float.PositiveInfinity } });
    Say("a snapshot shows who was hit", ghosts.Count == 2 && ghosts.Single(g => g.Hit).Who == 1 && r.Shapes(5, Look)[0] is var cone && ghosts.All(g => cone.Inside(g.At) == g.Hit) && r.Ghosts(4.9, Look).Count == 0 && r.Ghosts(6.6, Look, 1.5).Count == 0);
}
{
    // P2 symbol tethers. The eye is north, so mid pairs stand 11.5y left and right of the middle line, one row per symbol.
    WipeReport Symbols(bool far, bool sim, Vector2 me, Vector2 partner, bool die = true, bool stack = false)
    {
        var pull = new Pull { Territory = 1122, Me = 1, Sim = sim, FarGlitch = far };
        foreach (var (i, job) in new[] { "WHM", "SCH", "WAR", "PLD", "NIN", "SAM", "BRD", "BLM" }.Index()) pull.Players.Add(new((uint)i + 1, ((char)('A' + i)) + "x Test", job));
        Dictionary<uint, Vector2> At(bool last) => Enumerable.Range(1, 8).ToDictionary(i => (uint)i, i => i == 1 && last ? me : i == 2 && last ? partner : far
            ? new Vector2(100, 100) + 18.5f * new Vector2(MathF.Cos((i + 1) / 2 * 0.6f), MathF.Sin((i + 1) / 2 * 0.6f)) * (i % 2 == 0 ? 1 : -1)
            : stack && last ? new Vector2(100, 100) + 16.5f * (i % 2 == 0 ? new Vector2(0, 1) : new(-1, 0)) : new(i % 2 == 0 ? 111.5f : 88.5f, 86 + (i + 1) / 2 * 9.3f - 9.3f));
        pull.Casts.Add(new(100, 50, 31550, 3, 0)); pull.Casts.Add(new(118.9, 51, 31521, 1, 0, new Vector2(100, 55)));
        pull.Track.Add(new(119.8, At(!stack), null, [new(1, 2, 222), new(3, 4, 222), new(6, 5, 222), new(5, 6, 222), new(7, 8, 222)]));
        for (uint i = 1; i <= 8; i++) pull.Effects.Add(new(119.9, 31535, "Optimized Fire III", i, new(100, 100), [new(i, 30000)], At(!stack)));
        if (stack) pull.Effects.Add(new(131.4, 31536, "Spotlight", 1, new(100, 100), [new(1, 500000)], At(true)));
        if (die) pull.Deaths.Add(new(stack ? 132 : 120.5, 1));
        return PullAnalyzer.Analyze(pull, "H1", new Dictionary<string, string>(), "MTRH");
    }
    var r = Symbols(false, false, new(88.5f, 86), new(111.5f, 86), false); Check("mid tether fine", r.Mistakes.Count == 0, r);
    r = Symbols(false, false, new(94, 86), new(111.5f, 86)); Check("mid too close: on whoever was too far in", r.MyFault && r.Cause is { Kind: "glitch", Who: [1] } && r.Headline.StartsWith("P2 SYMBOLS | YOUR tether with Bx was 18y") && r.Advice.Contains("6y further out"), r);
    r = Symbols(false, false, new(88.5f, 86), new(118, 86)); Check("mid too far: partner's fault", !r.MyFault && r.Cause is { Who: [2] } && r.Advice == "Not on you", r);
    r = Symbols(false, false, new(108, 86), new(111.5f, 90)); Check("mid on one side: both", r.Cause is { Kind: "glitch-pair" } && r.Faults.Count == 0 && r.Advice.Contains("had to swap"), r);
    r = Symbols(false, false, new(89, 86), new(111.5f, 104.6f)); Check("mid in different rows", r.Cause is { Kind: "glitch-pair" } && r.Advice.Contains("level with each other"), r);
    r = Symbols(true, false, new(110, 100), new(81.5f, 100)); Check("far too close: go to the wall", r.MyFault && r.Advice.Contains("9y further out"), r);
    r = Symbols(false, false, new(84, 101), new(83, 99), stack: true); Check("both in one stack", r.Cause is { Kind: "glitch-pair" } && r.Advice.Contains("same stack"), r);
    r = Symbols(false, true, new(94, 86), new(111.5f, 86), false); Check("in the sim a mistake counts without a death", r.MyFault && r.Headline.StartsWith("P2 SYMBOLS | YOUR tether"), r);
    r = Symbols(false, true, new(88.5f, 86), new(111.5f, 86), false); Check("in the sim a clean try stays quiet", r.Cause == null && r.Headline == "Nobody died", r);
}
foreach (var phase in new Action<Action<string, bool, WipeReport>>[] { Phase1Tests.Run, Phase2Tests.Run, Phase3Tests.Run, Phase4Tests.Run, Phase5Tests.Run, Phase6Tests.Run }) phase(Check);
Console.WriteLine(failed == 0 ? "all passed" : $"{failed} failed");
return failed;

class Sim
{
    static readonly (string, string)[] Party = [("Max", "WAR"), ("Ola", "PLD"), ("Mia", "NIN"), ("Moe", "SAM"), ("Rin", "BRD"), ("Rex", "BLM"), ("Heidi", "WHM"), ("Hal", "SCH")];
    // Rounds 1 and 3 have towers north and south, 2 and 4 east and west. Tethers go to the other two.
    public Dictionary<uint, int> Number = new() { [7] = 1, [5] = 1, [3] = 2, [8] = 2, [1] = 3, [4] = 3, [2] = 4, [6] = 4 };
    public Dictionary<uint, int> TowerAt = [], TetherAt = [];
    public Dictionary<uint, float> TetherOut = [];
    public (int Round, int Side)? Missed;
    public (int Round, uint Who, int Side)? Extra;
    public (int Round, uint Holder, uint[] Hit)? Clip;
    public (int Round, uint Instead, uint Holder)? Late;
    public uint Territory = 1122;
    public int Players = 8;
    readonly List<PullEffect> panto = [];
    readonly List<PullDeath> deaths = [];

    public Sim()
    {
        // Spots as the checker assigns them without help; MT and M2 share number 3, LPDU puts the melee first.
        foreach (var (id, side) in new (uint, int)[] { (5, 0), (7, 2), (3, 1), (8, 3), (4, 0), (1, 2), (2, 1), (6, 3) }) TowerAt[id] = side;
        foreach (var (id, side) in new (uint, int)[] { (5, 1), (7, 3), (3, 0), (8, 2), (4, 1), (1, 3), (2, 0), (6, 2) }) TetherAt[id] = side;
    }

    static Vector2 At(int side, float out_) => new Vector2(100, 100) + out_ * (side switch { 0 => new Vector2(0, -1), 1 => new(1, 0), 2 => new(0, 1), _ => new(-1, 0) });
    static PullHit[] Hits(IEnumerable<uint> ids) => ids.Select(i => new PullHit(i, 50000)).ToArray();
    public void Kill(uint id, double t) => deaths.Add(new(t, id));
    public void Raise(uint id, double t) => raises.Add(new(t, id));
    public void Skip(double seconds) => skipped += seconds;
    double skipped;
    readonly List<PullRaise> raises = [];
    public (int Round, int Side, uint Who)? Fill;
    public void Panto(uint action, uint main, uint[] hit) => panto.Add(new(79.5 + skipped + panto.Count * 0.1, action, action == 31501 ? "Flame Thrower" : "Kyrios", main, new(100, 100), Hits(hit), Enumerable.Range(1, 8).ToDictionary(i => (uint)i, i => At(i % 4, 10))));

    public WipeReport Report(string priority = "") => PullAnalyzer.Analyze(Build(), "H1", new Dictionary<string, string>(), priority);

    public Pull Build()
    {
        var pull = new Pull { Territory = Territory, Me = Players == 8 ? 7u : 1u };
        for (var i = 0; i < Players; i++) pull.Players.Add(new((uint)i + 1, Party[i].Item1 + " Test", Party[i].Item2));
        var numbers = Number.Where(x => x.Key <= Players).ToDictionary();
        pull.Numbers.Add(new(10, numbers));
        pull.Numbers.Add(new(70, numbers));
        int[] tetherNumber = [3, 4, 1, 2];
        for (var round = 1; round <= 4; round++)
        {
            var t = 11.0 + 9 * round;
            var places = Enumerable.Range(1, 8).ToDictionary(i => (uint)i, _ => new Vector2(100, 104));
            var soakers = TowerAt.Where(x => numbers.GetValueOrDefault(x.Key) == round).ToList();
            var holders = TetherAt.Where(x => numbers.GetValueOrDefault(x.Key) == tetherNumber[round - 1]).Select(x => x.Key).ToList();
            foreach (var (id, side) in soakers) places[id] = At(side, 12);
            foreach (var id in holders) places[id] = At(TetherAt[id], TetherOut.GetValueOrDefault(id, 15));
            foreach (var tower in soakers.GroupBy(x => x.Value))
            {
                var ids = tower.Select(x => x.Key).ToList();
                if (Extra is { } e && e.Round == round && e.Side == tower.Key) ids.Add(e.Who);
                pull.Effects.Add(new(t, 31492, "Storage Violation", ids[0], At(tower.Key, 12) + (tower.Key == 0 ? new(-3, 0) : new(0, 0)), Hits(ids), places));
            }
            if (Fill is { } f && f.Round == round) pull.Effects.Add(new(t, 31492, "Storage Violation", f.Who, At(f.Side, 12), Hits([f.Who]), places));
            if (Missed is { } m && m.Round == round) pull.Effects.Add(new(t + 0.1, 31494, "Storage Violation Obliteration", 0, At(m.Side, 12), Hits([1, 2]), places));
            foreach (var id in holders)
            {
                var main = Late is { } l && l.Round == round && l.Instead == id ? l.Holder : id;
                if (main != id) places[main] = places[id];
                var hit = new List<uint> { main };
                hit.AddRange(holders.Where(o => o != id && Vector2.Distance(places[o], places[id]) < 15));
                if (Clip is { } c && c.Round == round && c.Holder == id) hit.AddRange(c.Hit);
                pull.Effects.Add(new(t + 0.5, 31498, "Blaster", main, new(100, 100), Hits(hit), places));
            }
        }
        pull.Effects.AddRange(panto);
        pull.Deaths.AddRange(deaths);
        pull.Raises.AddRange(raises);
        return pull;
    }
}

/// <summary>Replays saved pulls (real_*.json is the format from before Proggies): dotnet run --project tests -- FOLDER</summary>
static class Rerun
{
    public static int Run(string folder)
    {
        var named = new Dictionary<string, string>();
        foreach (var x in (Environment.GetEnvironmentVariable("SPOTS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)) named[x.Split('=')[0]] = x.Split('=')[1];
        var board = new FailBoard();
        foreach (var file in Directory.GetFiles(folder, "real_*.json").Concat(Directory.GetFiles(folder, "20*.json")).Order())
        {
            var pull = Path.GetFileName(file).StartsWith("real_") ? Old(file) : PullFile.Read(File.ReadAllText(file));
            var players = pull.Players;
            var r = PullAnalyzer.Analyze(pull, "H1", named, "MTRH");
            if (pull.Numbers.Count > 0) board.Add(r.Faults);
            var again = r.Cause is { Sure: not Sureness.Unsure } c ? board.Repeats(c.Kind, c.Who.Select(w => players.First(p => p.Id == w).Name).ToList()) : "";
            Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)[^6..]} {r.Headline}{again}\n       {r.Advice}   [{r.FirstDeath}]");
        }
        Console.WriteLine($"\n{board.Pulls} pulls");
        foreach (var (name, total, kinds) in board.Rows()) Console.WriteLine($"{total,3} {name}: {string.Join(", ", kinds.Select(k => $"{k.Times}x {k.Label}"))}");
        File.WriteAllText(Path.Combine(folder, "fails.json"), JsonSerializer.Serialize(board));
        return 0;
    }

    private static Pull Old(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var raw = doc.RootElement.GetProperty("raw");
        var players = raw.GetProperty("players").EnumerateArray().Select(p => new RaidPlayer(p.GetProperty("id").GetUInt32(), p.GetProperty("name").GetString()!, p.GetProperty("job").GetString()!)).ToList();
        var pull = new Pull { Territory = 1122, Me = players[0].Id };
        pull.Players.AddRange(players);
        foreach (var n in raw.GetProperty("numbers").EnumerateArray())
            pull.Numbers.Add(new(n.GetProperty("t").GetDouble(), n.GetProperty("of").EnumerateObject().ToDictionary(x => uint.Parse(x.Name), x => x.Value.GetInt32())));
        foreach (var e in raw.GetProperty("effects").EnumerateArray())
        {
            var at = new Dictionary<uint, Vector2>();
            if (e.TryGetProperty("at", out var a) && a.ValueKind == JsonValueKind.Object) foreach (var x in a.EnumerateObject()) at[uint.Parse(x.Name)] = new(x.Value[0].GetSingle(), x.Value[1].GetSingle());
            pull.Effects.Add(new(e.GetProperty("t").GetDouble(), e.GetProperty("action").GetUInt32(), e.GetProperty("name").GetString()!, e.GetProperty("mainTarget").GetUInt32(), new(e.GetProperty("x").GetSingle(), e.GetProperty("y").GetSingle()),
                [.. e.GetProperty("hits").EnumerateArray().Select(h => new PullHit(h.GetProperty("id").GetUInt32(), h.GetProperty("damage").GetInt32()))], at));
        }
        if (raw.TryGetProperty("deaths", out var exact)) foreach (var d in exact.EnumerateArray()) pull.Deaths.Add(new(d.GetProperty("t").GetDouble(), d.GetProperty("id").GetUInt32()));
        else
            foreach (var line in doc.RootElement.GetProperty("deaths").EnumerateArray().Select(d => d.GetString()!)) // older files only have "1:20 Name (JOB): ..."
            {
                var clock = line.Split(' ')[0].Split(':');
                var second = int.Parse(clock[0]) * 60 + int.Parse(clock[1]);
                var name = line.Split(' ')[1].TrimEnd(':');
                pull.Deaths.Add(new(second + 0.9, name == "you" ? pull.Me : players.First(p => p.Name.StartsWith(name + " ")).Id));
            }
        if (raw.TryGetProperty("raises", out var raised)) foreach (var d in raised.EnumerateArray()) pull.Raises.Add(new(d.GetProperty("t").GetDouble(), d.GetProperty("id").GetUInt32()));
        return pull;
    }
}
