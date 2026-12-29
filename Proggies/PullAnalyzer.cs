using System.Numerics;

namespace Proggies;

public sealed record RaidPlayer(uint Id, string Name, string Job);
/// <summary>Hp and MaxHp are from just before the hit; 0 when not recorded. Shield is a percentage of MaxHp. Buffs are the mits on this player, null in older recordings.</summary>
public sealed record PullHit(uint Id, int Damage, uint Hp = 0, uint MaxHp = 0, int Shield = 0, string[]? Buffs = null);
/// <summary>Place is where an attack aimed at the ground landed; null for others and in older recordings. Boss lists the mits on the boss.</summary>
public sealed record PullEffect(double T, uint Action, string Name, uint MainTarget, Vector2 Source, PullHit[] Hits, Dictionary<uint, Vector2> Positions, Vector2? Place = null, string[]? Boss = null, float? Angle = null, uint Caster = 0, float Radius = 0);
/// <summary>A raidwide mit somebody pressed. T is negative before the pull.</summary>
public sealed record PullUse(double T, uint Who, uint Action);
/// <summary>A few times per second: where everybody stood, HP in percent, tethers, enemies, and which way everybody faced. Older recordings only have the places.</summary>
public sealed record PullTrack(double T, Dictionary<uint, Vector2> At, Dictionary<uint, byte>? Hp = null, List<PullTether>? Tethers = null, Dictionary<uint, PullFoe>? Foes = null, Dictionary<uint, float>? Turn = null, Dictionary<uint, float>? Up = null);
/// <summary>Extra marks actors nobody can target, like the planets of the Endsinger.</summary>
public sealed record PullFoe(float X, float Z, float Turn, byte Hp, bool Extra = false, float Y = 0);
/// <summary>Any action by a player or an enemy, for the animations. Amount is its total damage.</summary>
public sealed record PullAct(double T, uint Who, uint Action, uint Target, int Amount);
/// <summary>At, Angle and Place are the game's own numbers for where it will land. Radius is the size of the caster.</summary>
public sealed record PullCast(double T, uint Who, uint Action, float Length, uint Target, Vector2? At = null, float Angle = 0, Vector2? Place = null, float Radius = 0);
/// <summary>How somebody looked. Players have a body, gear and weapons; enemies are found by their base and name.</summary>
public sealed record PullLook(uint Id, string Name, byte Job, byte[]? Body, ulong[]? Gear, ulong[]? Weapons, ushort Glasses, bool HatHidden, bool Visor, uint Base, uint NameId, float Radius = 0, uint Model = 0, double T = 0);
public sealed record PullTether(uint From, uint To, ushort Id = 0);
public sealed record PullNumbers(double T, Dictionary<uint, int> Of);
public sealed record PullDeath(double T, uint Id);
public sealed record PullRaise(double T, uint Id);

public sealed class Pull
{
    public DateTime Start { get; init; } = DateTime.Now;
    public uint Territory { get; init; }
    public uint Me { get; init; }
    public double Length { get; set; }
    public List<RaidPlayer> Players { get; init; } = [];
    public List<PullEffect> Effects { get; init; } = [];
    public List<PullNumbers> Numbers { get; init; } = [];
    public List<PullDeath> Deaths { get; init; } = [];
    public List<PullRaise> Raises { get; init; } = [];
    public List<PullTrack> Track { get; init; } = [];
    public List<PullUse> Uses { get; init; } = [];
    public int Level { get; init; } = 100;
    public List<PullAct> Acts { get; init; } = [];
    public List<PullCast> Casts { get; init; } = [];
    public List<PullLook> Looks { get; init; } = [];
    public float Height { get; init; }
    /// <summary>Practice in the Simulant plugin, not a real duty.</summary>
    public bool Sim { get; init; }
    /// <summary>P2 symbol tethers: far, or else mid. Null in older recordings.</summary>
    public bool? FarGlitch { get; set; }
    /// <summary>Loaded only for a full replay.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public PullScene? Scene { get; set; }
}

/// <summary>Sure: the game's own events show it. Likely: it follows from the strat, but someone else may have caused it.</summary>
public enum Sureness { Sure, Likely, Unsure }

/// <summary>Text is the full sentence, Brief the chat headline, Tip what the player at fault should do.</summary>
public sealed record Mistake(double T, Sureness Sure, uint[] Who, string Kind, string Text, string Brief, string Tip);
/// <summary>One slip by one player, for counting.</summary>
public sealed record Fault(string Name, string Kind);

/// <summary>Faults leaves out anything unsure and everything after the wipe had started, which is mostly fallout.</summary>
public sealed record WipeReport(string FirstDeath, Mistake? Cause, List<Mistake> Mistakes, List<string> Mine, List<string> Deaths, string? MyJob, string Headline, string Advice, bool MyFault, List<Fault> Faults, List<MitReport> Mits, double At);

/// <summary>Works out what went wrong in a pull. Knows nothing about the running game. Strat: LPDU, Omega Protocol phase 1 and the symbol tethers of phase 2.</summary>
public sealed class PullAnalyzer
{
    public const uint OmegaProtocol = 1122;
    public static readonly string[] Spots = ["M1", "M2", "MT", "OT", "R1", "R2", "H1", "H2"];
    private static readonly string[] Cardinals = ["north", "east", "south", "west"];
    private static readonly HashSet<uint> TowerSoak = [31492, 31493];
    private const uint TowerMissed = 31494;
    private static readonly HashSet<uint> Blaster = [31495, 31496, 31497, 31498, 31641, 32373, 32374];
    private static readonly HashSet<uint> FlameThrower = [31501, 32368];
    private const uint Puddle = 31500, Missile = 31502, LineStack = 31503, TankCone = 31504, SpreadLaser = 31505;
    private const uint SynergyCast = 31550, Flames = 31535, Spotlight = 31536, EyeLaser = 31521, OmegaMBase = 15713;
    private const ushort SymbolTether = 222;
    private static readonly int[] TetherNumber = [3, 4, 1, 2]; // who holds the tethers while number 1, 2, 3, 4 soak
    private static readonly Vector2 Center = new(100, 100);

    private readonly Pull pull;
    private readonly Dictionary<uint, RaidPlayer> players;
    private readonly Dictionary<uint, string> spots = [];
    private readonly HashSet<uint> guessed = [];
    private readonly List<Mistake> mistakes = [];
    private readonly string[] order;
    private readonly bool orderKnown;
    private readonly string[][] groups; // north and south in Pantokrator; the first in this order swaps
    private readonly List<double> loopRounds = [];
    private double pantoFrom = double.MaxValue, pantoStart = double.MaxValue;
    private double synergyFrom = double.MaxValue;
    private string? myJob;

    private PullAnalyzer(Pull pull, string mySpot, IReadOnlyDictionary<string, string> named, string priority, string pantoPriority)
    {
        this.pull = pull;
        orderKnown = IsOrder(priority);
        order = (orderKnown ? priority : "MTRH").ToUpperInvariant().SelectMany(r => Both(r)).ToArray();
        var swaps = (IsOrder(pantoPriority) ? pantoPriority : "TMRH").ToUpperInvariant();
        groups = [swaps.Select(r => Both(r)[0]).ToArray(), swaps.Select(r => Both(r)[1]).ToArray()];
        players = pull.Players.ToDictionary(p => p.Id);
        AssignSpots(mySpot, named);
    }

    /// <param name="named">Known spots by player name, for example "Some Name" => "MT".</param>
    /// <param name="priority">Program Loop order such as MTRH, or anything else for not confirmed.</param>
    /// <param name="pantoPriority">Who swaps groups first in Pantokrator.</param>
    public static WipeReport Analyze(Pull pull, string mySpot, IReadOnlyDictionary<string, string> named, string priority, string pantoPriority = "TMRH") => new PullAnalyzer(pull, mySpot, named, priority, pantoPriority).Run();

    /// <summary>Who plays which spot, and whether that is only a guess between two of the same role.</summary>
    public static List<(RaidPlayer Player, string Spot, bool Guessed)> Assign(IEnumerable<RaidPlayer> party, IReadOnlyDictionary<string, string> named)
    {
        var pull = new Pull();
        pull.Players.AddRange(party.DistinctBy(p => p.Id));
        var a = new PullAnalyzer(pull, "", named, "", "");
        return pull.Players.Select(p => (p, a.spots[p.Id], a.guessed.Contains(p.Id))).OrderBy(x => Array.IndexOf(Spots, x.Item2)).ToList();
    }

    /// <summary>The letters M, T, R and H, each once.</summary>
    public static bool IsOrder(string order) => order.ToUpperInvariant().Order().SequenceEqual("HMRT");

    private static string[] Both(char role) => role switch { 'T' => ["MT", "OT"], 'M' => ["M1", "M2"], 'R' => ["R1", "R2"], _ => ["H1", "H2"] };

    private WipeReport Run()
    {
        if (pull.Territory == OmegaProtocol)
        {
            var loop = pull.Numbers.OrderBy(n => n.T).FirstOrDefault(n => n.Of.Count == 8 && n.Of.Values.GroupBy(v => v).All(g => g.Count() == 2));
            // Dead players get no second number, so that set can be smaller.
            var panto = loop == null ? null : pull.Numbers.OrderBy(n => n.T).FirstOrDefault(n => n.T > loop.T + 30);
            if (panto != null) pantoFrom = panto.T;
            if (loop != null) ProgramLoop(loop.Of, loop.T, pantoFrom);
            if (panto != null) Pantokrator(panto.Of, panto.T);
            Synergy();
            Walls();
        }
        var sorted = mistakes.OrderBy(m => m.T).ToList(); // stable, unlike List.Sort
        var deaths = pull.Deaths.OrderBy(d => d.T).ToList();
        var first = WipeStart(deaths);
        var hit = first == null ? null : KillingHit(first);
        var at = hit?.T ?? first?.T ?? 0;
        // In the sim a mistake ends the try and nobody dies, so there the first mistake counts, one of your own if there is any.
        var cause = first != null ? Cause(first, hit, sorted, deaths) : !pull.Sim ? null
            : sorted.Where(m => m.Sure != Sureness.Unsure).OrderBy(m => m.Who.Contains(pull.Me) ? 0 : 1).ThenBy(m => m.T).FirstOrDefault();
        if (first == null && cause != null) at = cause.T;
        // Later mistakes are usually fallout and older ones were survived, so only those around the first death count.
        var mine = first == null && cause == null ? null : cause != null && cause.Who.Contains(pull.Me) ? cause
            : sorted.Where(m => m.T >= at - 6 && m.T <= at + 0.8 && m.Who.Contains(pull.Me)).OrderBy(m => m.Sure).FirstOrDefault();
        var headline = first == null && cause == null ? "Nobody died"
            : cause == null && Walled(first!) ? $"{Stage(at)} | {Nicks(deaths.Where(d => d.T >= first!.T && d.T < first.T + 10 && Walled(d)).Select(d => d.Id).Distinct())} walled it, no mistake seen before that"
            : cause == null ? $"{Stage(at)} | {Nick(first!.Id)} died to {Killer(first, false)}, cause unclear"
            : $"{Stage(cause.T)} | {cause.Sure switch { Sureness.Likely => "probably: ", Sureness.Unsure => "maybe: ", _ => "" }}{cause.Brief}";
        var advice = mine == null ? cause == null ? "No mistake from you that I could see" : cause.Kind == "hp" ? cause.Tip : "Not on you"
            : mine == cause ? $"FIX: {mine.Tip}"
            : $"{(mine.Sure == Sureness.Unsure ? "MAYBE YOU TOO" : "YOU TOO")}: {mine.Brief}. FIX: {mine.Tip}";
        var faults = new List<(double T, uint Who, string Kind)>();
        foreach (var m in sorted.Where(m => m.Sure != Sureness.Unsure && m.Kind is not ("tether-close" or "laser" or "glitch-pair" or "spread-close") && ( // those two name both players, not the one at fault
            first == null || m.T <= at + 0.8)).OrderBy(m => m == cause ? 0 : 1))
            foreach (var who in m.Who)
                if (!faults.Any(f => f.Who == who && Math.Abs(f.T - m.T) < 1)) faults.Add((m.T, who, m.Kind)); // one slip can break two rules at once
        return new(
            first == null ? "Nobody died." : $"{Clock(first.T)} {Who(first.Id)} died first, to {Killer(first)}",
            cause, sorted.DistinctBy(m => (Math.Round(m.T), m.Text)).ToList(),
            sorted.Where(m => m.Who.Contains(pull.Me)).Select(m => $"{Clock(m.T)} {m.Text}").ToList(),
            deaths.Select(d => $"{Clock(d.T)} {Who(d.Id)}: {Killer(d)}").ToList(), myJob, headline, advice, mine != null,
            faults.OrderBy(f => f.T).Select(f => new Fault(players[f.Who].Name, f.Kind)).ToList(), deaths.Select(MitsAt).OfType<MitReport>().ToList(), at);
    }

    /// <summary>The first death after everyone was last alive. Deaths that were raised in time did not start the wipe.</summary>
    private PullDeath? WipeStart(List<PullDeath> deaths)
    {
        var down = new HashSet<uint>();
        PullDeath? start = null;
        foreach (var (_, id, death) in deaths.Select(d => (d.T, d.Id, Death: (PullDeath?)d)).Concat(pull.Raises.Select(r => (r.T, r.Id, Death: (PullDeath?)null))).OrderBy(x => x.T))
        {
            if (death == null) { down.Remove(id); continue; }
            if (down.Count == 0) start = death;
            down.Add(id);
        }
        return start;
    }

    /// <summary>The mistake that fits the hit that killed first; older mistakes only as a guess.</summary>
    private Mistake? Cause(PullDeath first, PullEffect? hit, List<Mistake> sorted, List<PullDeath> deaths)
    {
        if (Walled(first))
        {
            var own = sorted.FirstOrDefault(m => m.Kind == "wall" && m.Who.Contains(first.Id) && Math.Abs(m.T - first.T) < 0.1);
            if (own is { Sure: not Sureness.Unsure }) return own;
            // A reset: the pull was lost to whatever went wrong before it.
            return sorted.LastOrDefault(m => m.Kind != "wall" && m.Sure != Sureness.Unsure && m.T <= first.T && m.T > first.T - 20) is { } lost ? lost with { Sure = Sureness.Likely } : own;
        }
        if (hit != null)
        {
            var kinds = hit.Action switch
            {
                _ when TowerSoak.Contains(hit.Action) || hit.Action == TowerMissed => new[] { "tower" },
                _ when Blaster.Contains(hit.Action) => ["tether"],
                _ when FlameThrower.Contains(hit.Action) => ["flame", "puddle-front"],
                Puddle => ["puddle"], Missile => ["missile"], LineStack => ["swap", "line", "puddle-front"], TankCone => ["cone", "invuln"], SpreadLaser => ["laser"], Flames => ["glitch", "spread"], Spotlight => ["glitch"], _ => [],
            };
            var fits = sorted.Where(m => Math.Abs(m.T - hit.T) <= 0.8).OrderBy(m => kinds.Any(k => m.Kind.StartsWith(k)) ? 0 : 1).ThenBy(m => m.Sure).FirstOrDefault();
            if (fits != null) return fits;
            if (LowHp(hit, deaths) is { } low) return low;
        }
        else if (sorted.LastOrDefault(m => m.T <= first.T + 0.3 && m.T > first.T - 20 && m.Who.Contains(first.Id)) is { } own) return own; // debuff from a failed job
        else if (sorted.Where(m => Math.Abs(m.T - first.T) <= 0.8).OrderBy(m => m.Sure).FirstOrDefault() is { } same) return same;
        var before = hit?.T ?? first.T;
        return sorted.LastOrDefault(m => m.T <= before && m.T > before - 12) is { } older ? older with { Sure = Sureness.Unsure } : null;
    }

    /// <summary>A correctly taken Pantokrator hit that still killed: nobody did the mechanic wrong, HP was too low.</summary>
    private Mistake? LowHp(PullEffect hit, List<PullDeath> deaths)
    {
        const int normal = 100_000; // hits on top of the vulnerability debuff do far more
        bool Correct(PullEffect e) => e.Action == LineStack && e.Hits.Length >= 3 || e.Action == Missile && e.Hits.Length == 1;
        var low = deaths.Where(d => Math.Abs(d.T - hit.T) < 2 && KillingHit(d) is { } k && Math.Abs(k.T - hit.T) < 0.8 && Correct(k) && k.Hits.First(h => h.Id == d.Id).Damage < normal).ToList();
        if (!Correct(hit) || low.Count == 0) return null;
        string Hp(PullDeath d) => KillingHit(d)!.Hits.First(h => h.Id == d.Id) is { MaxHp: > 0 } h ? $" ({100 * h.Hp / h.MaxHp}%)" : "";
        return new(hit.T, low.All(d => Hp(d) != "") ? Sureness.Sure : Sureness.Likely, [], "hp",
            $"{Names(low.Select(d => d.Id))} died to a hit that was taken correctly, so HP was too low",
            $"HP too low for a normal hit: {string.Join(" + ", low.Select(d => Nick(d.Id) + Hp(d)))}", "Mechanic was fine, needs more healing or mit");
    }

    /// <summary>Which part of the fight a time belongs to; plain time outside the known mechanics.</summary>
    private string Stage(double t)
    {
        if (t >= synergyFrom && t < synergyFrom + 36) return "P2 SYMBOLS";
        if (t >= pantoFrom)
        {
            var step = pantoStart == double.MaxValue || t <= pantoStart + 0.5 ? 1 : (int)Math.Ceiling((t - pantoStart - 0.5) / 6) + 1;
            return step <= 4 ? $"PANTO {step}/4" : "AFTER PANTO";
        }
        var round = loopRounds.FindIndex(r => t <= r + 1.5);
        return loopRounds.Count == 0 ? $"WIPE {Clock(t)}" : $"LOOP {(round < 0 ? loopRounds.Count : round + 1)}/4";
    }

    /// <summary>
    /// Party Synergy ties everybody to the player with the same symbol. Mid wants 20 to 26 yalms between the two, far more than 35.
    /// It counts twice: when the fire spread lands and when the stacks land. A pair at the wrong distance takes about ten times the damage.
    /// </summary>
    private void Synergy()
    {
        if (pull.Casts.Where(c => c.Action == SynergyCast).Select(c => (double?)c.T).Min() is { } cast) synergyFrom = cast;
        var fires = pull.Effects.Where(e => e.Action == Flames).OrderBy(e => e.T).ToList();
        if (fires.Count == 0) return;
        var pairs = SymbolPairs(fires[0].T);
        if (pairs.Count == 0) return;
        synergyFrom = Math.Min(synergyFrom, fires[0].T - 20);
        var apart = pairs.Where(p => fires[0].Positions.ContainsKey(p.A) && fires[0].Positions.ContainsKey(p.B)).Select(p => Vector2.Distance(fires[0].Positions[p.A], fires[0].Positions[p.B])).Order().ToList();
        var far = pull.FarGlitch ?? (apart.Count > 0 && apart[apart.Count / 2] > 31);
        SymbolTethers(fires, pairs, far, false);
        foreach (var e in fires.Where(e => e.Hits.Length > 1))
            Add(e.T, Sureness.Likely, [.. e.Hits.Select(h => h.Id)], "spread-close", $"{Names(e.Hits.Select(h => h.Id))} stood too close together for the fire spread", $"{Nicks(e.Hits.Select(h => h.Id))} too close for the fire spread", "keep 7y to everybody, one row per symbol");
        var stacks = pull.Effects.Where(e => e.Action == Spotlight && e.T > fires[0].T && e.T < fires[0].T + 16).OrderBy(e => e.T).ToList();
        if (stacks.Count > 0) SymbolTethers(stacks, pairs, far, true);
    }

    private List<(uint A, uint B)> SymbolPairs(double at)
    {
        var track = pull.Track.LastOrDefault(t => t.T <= at + 0.3 && t.T > at - 2 && t.Tethers?.Any(x => x.Id == SymbolTether) == true);
        return track?.Tethers!.Where(x => x.Id == SymbolTether && players.ContainsKey(x.From) && players.ContainsKey(x.To))
            .Select(x => (Math.Min(x.From, x.To), Math.Max(x.From, x.To))).Distinct().ToList() ?? [];
    }

    private void SymbolTethers(List<PullEffect> hits, List<(uint A, uint B)> pairs, bool far, bool stack)
    {
        const float min = 20, max = 26, farMin = 35;
        var (t, at) = (hits[0].T, hits[0].Positions);
        var when = stack ? "stacks" : "fire spread";
        // Spots of the strat, as distance from the middle; for mid at the spread from the line between the middle and the eye.
        var goal = far ? 18.5f : stack ? 16.5f : 11.5f;
        var eye = pull.Casts.Where(c => c.Action == EyeLaser && c.At != null && Math.Abs(c.T - t) < 5).Select(c => c.At).FirstOrDefault()
            ?? pull.Effects.Where(e => e.Action == EyeLaser && Math.Abs(e.T - t) < 5).Select(e => (Vector2?)e.Source).FirstOrDefault();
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
                if (distance < 10) { Both("you two stood in the same stack, one of you had to swap"); continue; }
            }
            else if (!far && eye is { } e)
            {
                var ahead = Vector2.Normalize(e - Center);
                var right = new Vector2(-ahead.Y, ahead.X);
                float Side(Vector2 p) => Vector2.Dot(p - Center, right);
                if (Side(pa) * Side(pb) > 0 && Math.Min(Math.Abs(Side(pa)), Math.Abs(Side(pb))) > 3) { Both("you two were on the same side of the eye line, one of you had to swap"); continue; }
                if (Math.Abs(Vector2.Dot(pa - pb, ahead)) > 5) { Both("stand level with each other, one row per symbol seen from the eye"); continue; }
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

    private void ProgramLoop(Dictionary<uint, int> number, double from, double to)
    {
        var events = pull.Effects.Where(e => e.T >= from && e.T < to).ToList();
        var rounds = Rounds(events.Where(e => TowerSoak.Contains(e.Action) || e.Action == TowerMissed || Blaster.Contains(e.Action) && e.Hits.Length > 0));
        var before = new HashSet<uint>();
        for (var i = 0; i < Math.Min(4, rounds.Count); i++)
        {
            loopRounds.Add(rounds[i][0].T);
            var towers = rounds[i].Where(e => TowerSoak.Contains(e.Action)).ToList();
            var tethers = rounds[i].Where(e => Blaster.Contains(e.Action)).ToList();
            var missed = rounds[i].Any(e => e.Action == TowerMissed);
            var at = rounds[i].Min(e => e.T);
            var sides = rounds[i].Where(e => TowerSoak.Contains(e.Action) || e.Action == TowerMissed && Vector2.Distance(e.Source, Center) > 5).Select(Side).Distinct().Order().ToList();
            Towers(number, i + 1, at, towers, missed, sides);
            Tethers(number, TetherNumber[i], tethers, sides, towers, i == 0 ? null : before);
            before = [.. tethers.Select(b => b.MainTarget)];
            Job(number, i, sides);
        }
        if (myJob != null) myJob = $"number {number[pull.Me]}{Partner(number)}: {myJob}";
    }

    private void Towers(Dictionary<uint, int> number, int turn, double at, List<PullEffect> towers, bool missed, List<int> sides)
    {
        var pair = Pair(number, turn);
        var soaked = towers.Where(t => t.Hits.Length > 0).ToList();
        var intruded = new HashSet<int>();
        foreach (var t in soaked)
            foreach (var h in t.Hits.Where(h => number.GetValueOrDefault(h.Id) is var n && n != 0 && n != turn))
            {
                intruded.Add(Side(t));
                Add(at, Sureness.Sure, [h.Id], "tower-number", $"{Who(h.Id)} had number {number[h.Id]} but stood in a number {turn} tower", $"{Nick(h.Id)} took a number {turn} tower, but had number {number[h.Id]}", "check your number before you soak");
            }

        foreach (var p in pair.Where(p => Alive(p, at) && !soaked.Any(t => t.Hits.Any(h => h.Id == p))))
        {
            var right = sides.Count == 2 && pair.Count == 2 ? sides[pair.IndexOf(p)] : -1;
            var partner = pair.FirstOrDefault(q => q != p);
            var taken = right >= 0 ? soaked.FirstOrDefault(t => Side(t) == right) : null;
            if (taken != null && taken.Hits.Any(h => h.Id == partner))
            {
                // The partner stood in this player's tower and left their own empty.
                var own = Cardinals[sides[pair.IndexOf(partner)]];
                Add(at, Guess(pair) ? Sureness.Unsure : Sureness.Likely, [partner], "tower-stolen", $"{Who(partner)} took {Whose(p)} {Cardinals[right]} tower and left the {own} one empty", $"{Nick(partner)} took {Own(p)} tower, belonged {own}", $"go {own}");
            }
            else if (!intruded.Contains(right)) Add(at, Sureness.Sure, [p], "tower-missed", $"{Who(p)} had number {turn} and did not soak a tower", $"{Nick(p)} missed a tower", right >= 0 ? $"soak {Cardinals[right]}" : "soak your tower");
        }
        foreach (var p in pair.Where(p => !Alive(p, at) && missed)) Add(at, Sureness.Sure, [], "tower-dead", $"a number {turn} tower was empty because {Who(p)} {Was(p)} already dead", $"empty tower, {Nick(p)} {Was(p)} dead", "");

        // Both in one tower: the one whose side it was not is the likely culprit, if the other tower's place is known.
        var shared = soaked.FirstOrDefault(t => pair.All(p => t.Hits.Any(h => h.Id == p)));
        if (shared == null) return;
        if (sides.Count == 2)
        {
            var wrong = pair[sides.IndexOf(Side(shared)) == 0 ? 1 : 0];
            var right = Cardinals[sides[pair.IndexOf(wrong)]];
            Add(at, Guess(pair) ? Sureness.Unsure : Sureness.Likely, [wrong], "tower-shared", $"{Names(pair)} both took the {Cardinals[Side(shared)]} tower; {Who(wrong)} should have been {right}", $"{Nicks(pair)} in the same tower, {Nick(wrong)} belonged {right}", $"go {right}");
        }
        else Add(at, Sureness.Unsure, [.. pair], "tower-shared", $"{Names(pair)} both took the {Cardinals[Side(shared)]} tower", $"{Nicks(pair)} in the same tower", "check your priority");
    }

    private string Partner(Dictionary<uint, int> number) => Pair(number, number[pull.Me]).Where(p => p != pull.Me).Select(p => $" with {Who(p)}").FirstOrDefault() ?? "";

    /// <summary>Notes where this player belonged: earlier in the priority takes the first spot clockwise from north.</summary>
    private void Job(Dictionary<uint, int> number, int round, List<int> sides)
    {
        if (sides.Count != 2 || !number.TryGetValue(pull.Me, out var mine)) return;
        var place = Pair(number, mine).IndexOf(pull.Me);
        var text = mine == round + 1 ? $"tower {round + 1} {Cardinals[sides[place]]}"
            : mine == TetherNumber[round] ? $"tether {round + 1} {Cardinals[Free(sides)[place]]}" : null;
        if (text != null) myJob = myJob == null ? text : $"{myJob}, {text}";
    }

    /// <summary>The cardinals without a tower, where the tethers go.</summary>
    private static List<int> Free(List<int> sides) => Enumerable.Range(0, 4).Except(sides).ToList();

    /// <param name="before">Who held the tethers last round; null in the first, where anyone can start with one.</param>
    private void Tethers(Dictionary<uint, int> number, int turn, List<PullEffect> blasts, List<int> sides, List<PullEffect> towers, HashSet<uint>? before)
    {
        var pair = Pair(number, turn);
        blasts = blasts.Where(b => players.ContainsKey(b.MainTarget)).ToList();
        var holders = blasts.Select(b => b.MainTarget).Distinct().ToList();
        // A tether that was never taken explains the rest of the round: that holder could not be in the right place.
        var stuck = holders.Where(h => !pair.Contains(h)).ToList();
        if (stuck.Count > 0)
        {
            var at = blasts[0].T;
            var missing = pair.Where(p => !holders.Contains(p)).ToList();
            var dead = missing.Where(p => !Alive(p, at)).ToList();
            var late = missing.Except(dead).ToList();
            // Someone who did not have it last round walked through it.
            var thieves = before == null ? [] : stuck.Where(h => !before.Contains(h)).ToList();
            var left = stuck.Except(thieves).ToList();
            foreach (var p in dead) Add(at, Sureness.Sure, [], "tether-dead", $"nobody took the tether from {Names(stuck)}, because {Who(p)} {Was(p)} already dead", $"nobody took {Own(stuck[0])} tether, {Nick(p)} {Was(p)} dead", "");
            if (late.Count > 0 && thieves.Count > 0)
                Add(at, Sureness.Likely, [.. thieves], "tether-grabbed", $"{Names(thieves)} ended up with a tether that belonged to {Names(late)}", $"{Nicks(thieves)} grabbed {Own(late[0])} tether", "stay out of the tether lines");
            if (late.Count > 0 && left.Count > 0)
                Add(at, thieves.Count > 0 ? Sureness.Unsure : Sureness.Sure, [.. late], "tether-missed", $"{Names(late)} should have taken the tether from {Names(left)} but didn't", $"{Nicks(late)} didn't take {Own(left[0])} tether", $"take the tether from {Nicks(left)}");
            return;
        }
        var spotOf = blasts.GroupBy(b => b.MainTarget).ToDictionary(g => g.Key, g => g.First().Positions.GetValueOrDefault(g.Key, Center));
        foreach (var b in blasts.DistinctBy(b => b.MainTarget))
        {
            var (holder, spot) = (b.MainTarget, spotOf[b.MainTarget]);
            if (sides.Count != 2 || Vector2.Distance(spot, Center) < 5) continue;
            // Two holders who simply traded sides do no harm.
            var (went, right) = (Side(spot), Free(sides)[pair.IndexOf(holder)]);
            var clash = sides.Contains(went) || spotOf.Any(x => x.Key != holder && Side(x.Value) == went);
            if (went != right && clash && Off(spot, right) > 60)
                Add(b.T, Guess(pair) ? Sureness.Unsure : Sureness.Likely, [holder], "tether-side", $"{Who(holder)} took the tether {Cardinals[went]}, should have been {Cardinals[right]}", $"{Own(holder)} tether went {Cardinals[went]}, belonged {Cardinals[right]}", $"take it {Cardinals[right]}");
        }
        foreach (var b in blasts)
        {
            var holder = b.MainTarget;
            var distance = Vector2.Distance(spotOf[holder], Center);
            var others = b.Hits.Where(h => h.Id != holder && players.ContainsKey(h.Id)).Select(h => h.Id).ToList();
            if (others.Count == 0) continue;
            if (others.Any(holders.Contains))
            {
                var near = holders.Where(h => blasts.Any(x => x.MainTarget == h && x.Positions.ContainsKey(h)) && Vector2.Distance(spotOf[h], Center) < 12).ToList();
                if (holder != holders.Min()) { } // report the pair once
                else if (near.Count == 1) Add(b.T, Sureness.Likely, [near[0]], "tether-short", $"the two tethers were too close together, because {Who(near[0])} {Was(near[0])} only {Vector2.Distance(spotOf[near[0]], Center):0}y out", $"{Own(near[0])} tether was only {Vector2.Distance(spotOf[near[0]], Center):0}y out", "run it out to 15y");
                else Add(b.T, Sureness.Likely, [.. holders], "tether-close", $"the two tethers were too close together ({Names(holders)})", $"tethers too close: {Nicks(holders)}", "get farther apart");
                others.RemoveAll(holders.Contains);
                if (others.Count == 0) continue;
            }
            // Whoever stands in their own tower is in the right place.
            var soaking = others.Where(o => towers.Any(t => t.Hits.Any(h => h.Id == o))).ToList();
            if (distance < 12) Add(b.T, Sureness.Likely, [holder], "tether-short", $"{Who(holder)} {Was(holder)} only {distance:0}y out with the tether and hit {Names(others)}", $"{Own(holder)} tether was only {distance:0}y out", "run it out to 15y");
            else if (soaking.Count == others.Count) Add(b.T, Sureness.Likely, [holder], "tether-short", $"{Whose(holder)} tether was too close to the tower and hit {Names(others)}", $"{Own(holder)} tether hit {Nicks(others)} in the tower", "run it farther from the tower");
            else Add(b.T, Sureness.Likely, [.. others.Except(soaking)], "tether-near", $"{Names(others.Except(soaking))} stood within 15y of {Whose(holder)} tether", $"{Nicks(others.Except(soaking))} too close to {Own(holder)} tether", "stay 15y away from tethers");
        }
    }

    /// <summary>Degrees between a place and a cardinal, seen from the middle.</summary>
    private static double Off(Vector2 at, int cardinal)
    {
        var angle = Math.Atan2(at.X - Center.X, Center.Y - at.Y) * 180 / Math.PI;
        return Math.Abs(((angle - 90 * cardinal) % 360 + 540) % 360 - 180);
    }

    private void Pantokrator(Dictionary<uint, int> number, double from)
    {
        var events = pull.Effects.Where(e => e.T >= from && e.T < from + 75 && e.Hits.Length > 0).ToList();
        var lines = events.Where(e => e.Action == LineStack).ToList();
        // When both stacks hit the same people, the groups stood together, and who shares a line says nothing about swaps.
        var doubled = lines.Where(l => lines.Any(o => Overlap(l, o))).ToList();
        var teams = Teams(number, lines.Except(doubled).ToList());
        foreach (var l in doubled) SameSide(teams, l);
        pantoStart = events.Where(e => e.Action is LineStack or Missile).Select(e => e.T).DefaultIfEmpty(double.MaxValue).First();
        foreach (var e in events)
        {
            var hit = e.Hits.Select(h => h.Id).Where(players.ContainsKey).ToList();
            if (hit.Count == 0) continue;
            if (FlameThrower.Contains(e.Action)) Add(e.T, Sureness.Sure, [.. hit], "flame", $"{Names(hit)} got hit by a Flame Thrower", $"Flame Thrower hit {Nicks(hit)}", "move with the rotation");
            else if (e.Action == Puddle) Add(e.T, Sureness.Sure, [.. hit], "puddle", $"{Names(hit)} got hit by a puddle", $"puddle hit {Nicks(hit)}", "keep moving until it lands");
            else if (e.Action == Missile && hit.Count > 1) MissileHit(events, lines, e, hit);
            else if (e.Action == LineStack && hit.Count < 3) Line(number, teams, lines, e, hit, (int)Math.Round((e.T - pantoStart) / 6) + 1);
            else if (e.Action == LineStack && e.Hits.Where(h => h.Damage > 100_000 && events.Any(m => m.Action == Missile && Math.Abs(m.T - e.T) < 0.5 && m.Hits.Length == 1 && m.Hits[0].Id == h.Id)).Select(h => h.Id).Where(players.ContainsKey).ToArray() is { Length: > 0 } both)
                Add(e.T, Sureness.Likely, both, "line-missile", $"{Names(both)} had a missile but stood in the laser stack's lane, so both hit", $"{Nicks(both)} had a missile but stood in the laser lane", "with a missile, spread away from both lasers");
            else if (e.Action == TankCone && hit.Where(p => Role(p) != 'T').ToList() is { Count: > 0 } eaten) Cone(e, eaten);
            else if (e.Action == SpreadLaser && hit.Count > 1 && hit.Any(p => Role(p) != 'T')) // tanks share them on purpose with invulnerability
                Add(e.T, Sureness.Likely, [.. hit], "laser", $"{Names(hit)} stood too close for the final lasers", $"{Nicks(hit)} too close for the lasers", "spread to your own spot");
        }
        foreach (var e in pull.Effects.Where(e => e.Action == Puddle && e.Place != null && e.T >= from && e.T < from + 75)) InFront(e);
        Invulns([.. pull.Effects.Where(e => e.Action == TankCone && e.T >= from && e.T < from + 75)]);
    }

    /// <summary>Tanks who share the cones do it with invulnerability, so a hit that hurts means it was not up. Says nothing when nobody does it that way.</summary>
    private void Invulns(List<PullEffect> cones)
    {
        const int hurts = 200_000; // the second of a pair does far more than the first
        if (!cones.Any(e => e.Hits.Any(h => h.Damage == 0 && Role(h.Id) == 'T'))) return;
        foreach (var e in cones)
            foreach (var h in e.Hits.Where(h => h.Damage > hurts && Role(h.Id) == 'T' && Alive(h.Id, e.T)))
            {
                if (mistakes.Any(m => m.Kind == "invuln" && m.Who.Contains(h.Id))) continue;
                var number = (int)Math.Round((e.T - cones[0].T) / 2.08) + 1;
                var early = cones.Any(c => c.T < e.T - 1 && c.Hits.Any(x => x.Id == h.Id && x.Damage == 0));
                Add(e.T, Sureness.Likely, [h.Id], "invuln",
                    early ? $"{Own(h.Id)} invuln ran out before tank cone {number} of 5" : $"{Who(h.Id)} had no invuln up for tank cone {number} of 5",
                    early ? $"{Own(h.Id)} invuln ran out before tank cone {number}/5" : $"{Nick(h.Id)} had no invuln for tank cone {number}/5",
                    early ? "press invuln a bit later" : "press invuln before the first cone");
            }
    }

    /// <summary>
    /// A puddle lands where someone stood when its cast began. Dropped ahead of a group that is walking around the boss, it blocks their way:
    /// they get hit, or dodge and miss the stack. Then it is on whoever dropped it.
    /// </summary>
    private void InFront(PullEffect puddle)
    {
        const double cast = 3, after = 3;
        const float radius = 5, reach = 9;
        var (place, drop) = (puddle.Place!.Value, puddle.T - cast);
        if (Where(drop) is not { } then || Where(puddle.T) is not { } now) return; // no tracks in older recordings
        var alive = then.Keys.Where(p => players.ContainsKey(p) && now.ContainsKey(p) && Alive(p, drop)).ToList();
        var near = alive.OrderBy(p => Vector2.Distance(then[p], place)).Take(2).ToList();
        if (near.Count < 2 || Vector2.Distance(then[near[0]], place) > 2.5f || Vector2.Distance(then[near[1]], place) < radius) return; // dropped inside a group, or unclear by whom
        var owner = near[0];

        var turning = alive.Where(p => p != owner).Select(p => Turn(then[p], now[p])).Order().ToList();
        var way = turning[turning.Count / 2]; // the median, so one stray player does not matter
        if (Math.Abs(way) < 8) return; // nobody is walking around the boss
        bool Ahead(uint p) => Turn(then[p], place) * Math.Sign(way) is > 10 and < 75 && Math.Abs(Vector2.Distance(then[p], Center) - Vector2.Distance(place, Center)) < radius + 3;
        var group = alive.Where(p => p != owner && Ahead(p)).ToList();
        group = group.Where(p => group.Count(q => Vector2.Distance(then[p], then[q]) < 7) >= 2).ToList(); // counts p itself
        if (group.Count == 0) return;

        for (var i = 0; i < mistakes.Count; i++)
        {
            var m = mistakes[i];
            var hit = m.Kind == "puddle" && Math.Abs(m.T - puddle.T) < 0.05 && puddle.Hits.Any(h => m.Who.Contains(h.Id));
            var missed = m.Kind is "line-missing" or "flame" && m.T > drop + 0.5 && m.T < puddle.T + after;
            if (!hit && !missed) continue;
            var blocked = m.Who.Where(p => group.Contains(p) && (hit || pull.Track.Any(t => t.T >= drop && t.T <= Math.Min(m.T, puddle.T + 0.5) && t.At.TryGetValue(p, out var at) && Vector2.Distance(at, place) < reach))).ToList();
            if (blocked.Count == 0) continue;
            if (blocked.Count == m.Who.Length) mistakes[i] = m with { Sure = Sureness.Unsure }; // not their fault, so not counted
            if (mistakes.Any(x => x.Kind == "puddle-front" && x.Who.Contains(owner) && Math.Abs(x.T - m.T) < 1)) continue;
            var result = hit ? "got hit by it" : m.Kind == "flame" ? "dodged into a Flame Thrower" : "missed the line stack";
            Add(m.T, Sureness.Likely, [owner], "puddle-front", $"{Who(owner)} dropped a puddle in front of the group; {Names(blocked)} {result}", $"{Nick(owner)} dropped a puddle in front of the group, {Nicks(blocked)} {result}", "don't run ahead, drop puddles inside your group");
        }
    }

    /// <summary>Everybody's place at a time, from the closest snapshot.</summary>
    private Dictionary<uint, Vector2>? Where(double t) => pull.Track.Count > 0 && pull.Track.MinBy(x => Math.Abs(x.T - t)) is { } best && Math.Abs(best.T - t) < 0.6 ? best.At : null;

    /// <summary>Degrees walked around the middle, clockwise positive.</summary>
    private static double Turn(Vector2 a, Vector2 b)
    {
        static double Angle(Vector2 p) => Math.Atan2(p.X - Center.X, Center.Y - p.Y) * 180 / Math.PI;
        return ((Angle(b) - Angle(a)) % 360 + 540) % 360 - 180;
    }

    /// <summary>The cones aim at the two players farthest from the boss, so a non-tank out there pulls one onto everybody near.</summary>
    private void Cone(PullEffect cone, List<uint> eaten)
    {
        var far = cone.Positions.Where(p => players.ContainsKey(p.Key) && Alive(p.Key, cone.T)).OrderByDescending(p => Vector2.Distance(p.Value, Center)).Take(2).Select(p => p.Key).ToList();
        var bait = far.Where(eaten.Contains).ToList();
        if (bait.Count > 0) Add(cone.T, Sureness.Likely, [.. bait], "cone-bait", $"{Names(bait)} stood farther out than a tank and pulled a tank cone onto {Names(eaten)}", $"{Nicks(bait)} stood too far out and pulled a tank cone", "stay closer to the boss than the tanks");
        else Add(cone.T, Sureness.Sure, [.. eaten], "cone", $"{Names(eaten)} stood in a tank cone", $"{Nicks(eaten)} stood in a tank cone", "leave those to the tanks");
    }

    private static bool Overlap(PullEffect a, PullEffect b) => a != b && Math.Abs(a.T - b.T) < 1 && a.Hits.Any(h => b.Hits.Any(o => o.Id == h.Id));

    /// <summary>Both line stacks went through one crowd: whoever is not from the group that mostly stood there was on the wrong side.</summary>
    private void SameSide(List<uint>[]? teams, PullEffect line)
    {
        if (mistakes.Any(m => m.Kind == "line-side" && Math.Abs(m.T - line.T) < 1)) return; // report the two stacks once
        var crowd = line.Hits.Select(h => h.Id).Where(players.ContainsKey).ToList();
        var here = teams?.Select(t => t.Where(crowd.Contains).ToList()).OrderBy(t => t.Count).ToArray();
        if (here != null && here[0].Count > 0 && here[0].Count < here[1].Count)
            Add(line.T, Sureness.Likely, [.. here[0]], "line-side", $"both line stacks hit the same {crowd.Count} people; {Names(here[0])} should have been with the other group", $"{Nicks(here[0])} stacked with the wrong group", "stack with your own group, on the opposite side");
        else Add(line.T, Sureness.Unsure, [], "line-side", $"both line stacks hit the same {crowd.Count} people ({Names(crowd)})", "both groups stacked on the same side", "");
    }

    private void MissileHit(List<PullEffect> events, List<PullEffect> lines, PullEffect e, List<uint> hit)
    {
        var owner = e.MainTarget;
        var others = hit.Where(p => p != owner).ToList();
        var carriers = events.Where(m => m.Action == Missile && Math.Abs(m.T - e.T) < 1).Select(m => m.MainTarget).ToHashSet();
        foreach (var other in others.Where(p => carriers.Contains(p)))
        {
            // Two missiles on the same side. The recording cannot tell whose side it was.
            uint[] both = [Math.Min(owner, other), Math.Max(owner, other)];
            if (!mistakes.Any(m => m.Kind == "missile-both" && Math.Abs(m.T - e.T) < 1))
                Add(e.T, Sureness.Unsure, both, "missile-both", $"{Names(both)} took their missiles to the same side", $"missiles on the same side: {Nicks(both)}", "go to the opposite side of your own group");
        }
        others.RemoveAll(carriers.Contains);
        // Everyone without a missile belongs in the line. Someone hit there means the missile came too close.
        var strays = others.Where(p => !lines.Any(l => Math.Abs(l.T - e.T) < 1 && l.Hits.Any(h => h.Id == p))).ToList();
        var grouped = others.Except(strays).ToList();
        if (strays.Count > 0) Add(e.T, Sureness.Likely, [.. strays], "missile-stood", $"{Names(strays)} got hit by {Whose(owner)} missile instead of being in the line stack", $"{Nicks(strays)} stood in {Own(owner)} missile", "stay in the line stack");
        if (grouped.Count == 0) return;
        if (Alive(owner, e.T)) Add(e.T, Sureness.Likely, [owner], "missile-group", $"{Whose(owner)} missile was too close to the group and hit {Names(grouped)}", $"{Own(owner)} missile hit the group", "run farther ahead of the group");
        else Add(e.T, Sureness.Sure, [], "missile-dead", $"{Who(owner)} {Was(owner)} already dead, and the missile there hit {Names(grouped)}", $"{Own(owner)} missile hit the group, {Nick(owner)} {Was(owner)} dead", "");
    }

    /// <summary>
    /// The two groups after swapping, or null while it is unclear who plays which spot.
    /// Two of one group with the same number may never share a line, so if they do, nobody swapped.
    /// </summary>
    private List<uint>[]? Teams(Dictionary<uint, int> number, List<PullEffect> lines)
    {
        if (players.Count != 8 || guessed.Count > 0 || number.Count != 8) return null;
        var home = groups.Select(g => players.Keys.Where(p => g.Contains(spots[p])).ToList()).ToArray();
        var teams = home.Select(t => t.ToList()).ToArray();
        for (var i = 0; i < 2; i++)
            foreach (var same in home[i].GroupBy(p => number[p]).Where(g => g.Count() == 2))
            {
                var pair = same.OrderBy(p => Array.IndexOf(groups[i], spots[p])).ToArray();
                var together = lines.FirstOrDefault(l => pair.All(p => l.Hits.Any(h => h.Id == p)));
                if (together != null) Add(together.T, Sureness.Likely, [pair[0]], "swap-missed", $"{Names(pair)} were both number {same.Key} in the same group; {Who(pair[0])} should have swapped", $"{Nick(pair[0])} should have swapped groups", "swap groups when you share a number");
                // The other one swapping instead works just as well.
                var other = home[1 - i].Where(p => !home[1 - i].Any(q => q != p && number[q] == number[p])).ToList();
                int Visits(uint p) => lines.Where(l => l.Hits.Any(h => h.Id == p)).Sum(l => l.Hits.Count(h => other.Contains(h.Id)));
                var swapper = Visits(pair[1]) > Visits(pair[0]) ? pair[1] : pair[0];
                teams[i].Remove(swapper);
                teams[1 - i].Add(swapper);
            }
        return teams;
    }

    /// <summary>Each round the players with that number carry missiles, the other three of a group share the line.</summary>
    private void Line(Dictionary<uint, int> number, List<uint>[]? teams, List<PullEffect> lines, PullEffect line, List<uint> hit, int round)
    {
        var target = teams == null || round is < 1 or > 4 ? null : teams.MaxBy(t => t.Count(hit.Contains));
        if (target == null)
        {
            Add(line.T, Sureness.Sure, [], "line-short", $"only {hit.Count} took the line stack ({Names(hit)}), it needs 3", $"only {hit.Count} in {Own(hit[0])} line stack", "");
            return;
        }
        var absent = target.Where(p => number.GetValueOrDefault(p) != round && !hit.Contains(p)).ToList();
        var missing = absent.Where(p => Alive(p, line.T)).ToList();
        var dead = absent.Except(missing).ToList();
        var astray = missing.Where(p => lines.Any(l => l != line && Math.Abs(l.T - line.T) < 1 && l.Hits.Any(h => h.Id == p))).ToList();
        var text = $"{Whose(hit[0])} line stack only had {hit.Count}";
        if (missing.Count > 0) text += $": {Names(missing)} should have been in it";
        if (astray.Count > 0) text += $" ({Names(astray)} went to the other one)";
        if (dead.Count > 0) text += $"{(missing.Count > 0 ? "," : ":")} {Names(dead)} already dead";
        Add(line.T, missing.Count > 0 ? Sureness.Likely : Sureness.Sure, [.. missing], missing.Count > 0 ? "line-missing" : "line-short", text,
            missing.Count > 0 ? $"{Nicks(missing)} missing from {Own(hit[0])} line stack" : dead.Count > 0 ? $"line stack too small, {Nicks(dead)} dead" : $"only {hit.Count} in {Own(hit[0])} line stack", "get into the line stack");
    }

    private void AssignSpots(string mySpot, IReadOnlyDictionary<string, string> named)
    {
        var open = Spots.ToList();
        void Give(uint id, string spot, bool guess)
        {
            spots[id] = spot;
            open.Remove(spot);
            if (guess) guessed.Add(id);
        }
        if (players.TryGetValue(pull.Me, out var me) && open.Contains(mySpot) && Fits(me.Id, mySpot)) Give(me.Id, mySpot, false); // not on another job
        foreach (var p in pull.Players)
            if (!spots.ContainsKey(p.Id) && named.TryGetValue(p.Name, out var s) && open.Contains(s)) Give(p.Id, s, false); // any job: a melee can play R1
        foreach (var role in "THMRC")
        {
            var left = pull.Players.Where(p => !spots.ContainsKey(p.Id) && Role(p.Id) == role).ToList();
            foreach (var p in left)
                if (open.Where(s => Fits(p.Id, s)).ToList() is { Count: > 0 } free) Give(p.Id, free[0], free.Count > 1 || left.Count > 1);
        }
        foreach (var p in pull.Players.Where(p => !spots.ContainsKey(p.Id))) Give(p.Id, open.FirstOrDefault() ?? "?", true); // unusual party
    }

    private bool Fits(uint id, string spot) => Fits(players[id].Job, spot);

    /// <summary>Whether a job usually plays a spot.</summary>
    public static bool Fits(string job, string spot) => Role(job) switch
    {
        'T' => spot is "MT" or "OT", 'H' => spot is "H1" or "H2", 'M' => spot is "M1" or "M2", 'R' => spot == "R1", 'C' => spot == "R2", _ => false,
    };

    private char Role(uint id) => Role(players[id].Job);

    private static char Role(string job) => job switch
    {
        "PLD" or "WAR" or "DRK" or "GNB" => 'T',
        "WHM" or "SCH" or "AST" or "SGE" => 'H',
        "MNK" or "DRG" or "NIN" or "SAM" or "RPR" or "VPR" => 'M',
        "BRD" or "MCH" or "DNC" => 'R',
        "BLM" or "SMN" or "RDM" or "PCT" => 'C',
        _ => '?',
    };

    /// <summary>Both players with a number, higher priority first.</summary>
    private List<uint> Pair(Dictionary<uint, int> number, int n) => number.Where(x => x.Value == n && players.ContainsKey(x.Key)).Select(x => x.Key).OrderBy(p => Array.IndexOf(order, spots[p])).ToList();

    /// <summary>
    /// Whether the order of a pair is uncertain. Guessed spots only matter between two of the same role,
    /// and an unconfirmed priority only between a tank and a melee.
    /// </summary>
    private bool Guess(List<uint> pair)
    {
        var roles = pair.Select(Role).Order().ToArray();
        return pair.Any(guessed.Contains) && roles.Distinct().Count() == 1 || !orderKnown && roles.SequenceEqual("MT") || roles.Contains('?');
    }

    private static List<List<PullEffect>> Rounds(IEnumerable<PullEffect> effects)
    {
        var rounds = new List<List<PullEffect>>();
        foreach (var e in effects.OrderBy(e => e.T))
            if (rounds.Count == 0 || e.T - rounds[^1][0].T > 4) rounds.Add([e]);
            else rounds[^1].Add(e);
        return rounds;
    }

    /// <summary>0 to 3, clockwise from north. Some hits come from the middle, then the soaker's place counts.</summary>
    private int Side(PullEffect tower)
    {
        var at = tower.Source;
        if (Vector2.Distance(at, Center) < 5 && tower.Hits.Length > 0) at = tower.Positions.GetValueOrDefault(tower.Hits[0].Id, at);
        return Side(at);
    }

    private static int Side(Vector2 at)
    {
        var angle = MathF.Atan2(at.X - Center.X, Center.Y - at.Y) / (MathF.PI / 2);
        return ((int)MathF.Round(angle) % 4 + 4) % 4;
    }

    private bool Alive(uint id, double at)
    {
        var died = pull.Deaths.Where(d => d.Id == id && d.T < at - 0.3).Select(d => d.T).DefaultIfEmpty(-1).Max();
        return died < 0 || pull.Raises.Any(r => r.Id == id && r.T > died && r.T <= at);
    }

    /// <summary>Ran out to the edge of the arena and died there without a hit that explains it. Needs tracks, so never true for older recordings.</summary>
    private bool Walled(PullDeath death)
    {
        const float edge = 19.8f;
        if (pull.Territory != OmegaProtocol || !pull.Track.Any(t => Math.Abs(t.T - death.T) < 0.7 && t.At.TryGetValue(death.Id, out var at) && Vector2.Distance(at, Center) >= edge)) return false;
        var hits = pull.Effects.Where(e => e.T <= death.T + 0.3 && e.T > death.T - 2).SelectMany(e => e.Hits.Where(h => h.Id == death.Id && h.Damage > 0)).ToList();
        return hits.Count == 0 || hits.Sum(h => (double)h.Damage) < hits[^1].Hp;
    }

    /// <summary>One person at the wall is an accident. Several around the same time, or after others are down, is a reset and nobody's mistake.</summary>
    private void Walls()
    {
        var walled = pull.Deaths.Where(Walled).ToList();
        foreach (var d in walled)
        {
            if (walled.Any(o => o.Id != d.Id && Math.Abs(o.T - d.T) < 10) || players.Keys.Count(p => p != d.Id && !Alive(p, d.T)) >= 2) continue;
            var lost = mistakes.Any(m => m.Kind != "wall" && m.Sure != Sureness.Unsure && m.T <= d.T && m.T > d.T - 12); // perhaps on purpose, because of that
            Add(d.T, lost ? Sureness.Unsure : Sureness.Sure, [d.Id], "wall", $"{Who(d.Id)} ran into the wall", $"{Nick(d.Id)} ran into the wall", "stay off the edge");
        }
    }

    private PullEffect? KillingHit(PullDeath death) => Walled(death) ? null : pull.Effects.LastOrDefault(e => e.T <= death.T + 0.3 && e.T > death.T - 4 && e.Hits.Any(h => h.Id == death.Id && h.Damage > 0));

    /// <summary>Null when the killing hit is unknown or the recording is from before mits were saved.</summary>
    private MitReport? MitsAt(PullDeath death)
    {
        if (KillingHit(death) is not { } e || e.Hits.First(h => h.Id == death.Id) is not { Buffs: { } buffs, Hp: > 0 } h) return null;
        var boss = e.Boss ?? [];
        var ready = Mits.Ready(pull, e.T, p => Alive(p, e.T), buffs.Concat(boss));
        // Hits that land together all show the HP from before the first one.
        var together = pull.Effects.Where(x => x.T <= e.T && x.T > e.T - 0.8).SelectMany(x => x.Hits.Where(y => y.Id == death.Id && y.Damage > 0 && y.Hp == h.Hp).Select(y => (x.Name, y.Damage))).ToList();
        var damage = together.Sum(x => (double)x.Damage);
        var what = together.Count > 1 ? $"{together.Count} hits at once: {string.Join(" + ", together.Select(x => x.Name).Distinct())}" : e.Name;
        var full = pull.Effects.SelectMany(x => x.Hits).Where(x => x.Id == death.Id).Max(x => x.MaxHp);
        var cut = h.MaxHp < full * 0.5;
        var tether = cut && pull.Effects.Any(x => Blaster.Contains(x.Action) && x.T < e.T - 5 && x.T > e.T - 13 && x.Hits.Any(y => y.Id == death.Id));
        var pool = h.Hp + h.MaxHp * h.Shield / 100.0;
        var needed = 1 - pool / damage; // how much smaller the damage had to be

        // Only one of the three that do not stack counts; nobody can use the same mit on the boss twice at once.
        var cuts = ready.Where(r => r.Mit.Cut > 0).Select(r => (r.Mit.Name, r.Who, Cut: r.Mit.Cut / 100.0, r.Mit.Needs)).OrderBy(r => r.Needs != "").ThenByDescending(r => r.Cut).ToList();
        var left = 1.0;
        var enough = new List<string>();
        foreach (var c in cuts)
        {
            if (1 - left > needed) break;
            left *= 1 - c.Cut;
            enough.Add($"{c.Name} ({Nicks(c.Who.Take(1))})");
        }
        var hopeless = cut || 1 - left <= needed;
        var name = Nick(death.Id);
        var verdict = cut ? $"{Own(death.Id)} max HP was down to {100.0 * h.MaxHp / full:0}%{(tether ? " from the tether the round before" : "")}, any hit kills"
            : needed <= 0 ? "" // the numbers do not add up
            : !hopeless ? $"{string.Join(" + ", enough)} would probably have saved {name}"
            : needed > 0.5 ? "One-shot, mits could not have saved this" : ready.Count == 0 ? $"Nothing left, {name} needed {needed:P0} less damage" : $"Not enough even with everything, {name} needed {needed:P0} less damage";
        return new(e.T, name, $"{what} ({damage:N0} on {h.Hp:N0} HP{(h.Shield > 0 ? $" + {h.Shield}% shield" : "")})", [.. buffs.Distinct()], [.. boss.Distinct()],
            ready.Select(r => $"{r.Mit.Name} ({Nicks(r.Who)}{(r.Mit.Needs != "" ? $", if {r.Mit.Needs}" : "")})").ToList(), verdict, hopeless);
    }

    private string Killer(PullDeath death, bool damage = true)
    {
        if (Walled(death)) return "the wall";
        var last = KillingHit(death);
        if (!damage) return last?.Name ?? "something I couldn't see";
        return last == null ? "something I couldn't see (a debuff, or a fall)" : $"{last.Name} ({last.Hits.First(h => h.Id == death.Id).Damage:N0})";
    }

    private void Add(double t, Sureness sure, uint[] who, string kind, string text, string brief, string tip) => mistakes.Add(new(t, sure, who, kind, text, brief, tip));
    private string Nick(uint id) => id == pull.Me ? "YOU" : players.TryGetValue(id, out var p) ? p.Name.Split(' ')[0] : "someone";
    private string Nicks(IEnumerable<uint> ids) => string.Join(" + ", ids.Select(Nick));
    private string Own(uint id) => id == pull.Me ? "YOUR" : $"{Nick(id)}'s";
    private string Who(uint id) => !players.TryGetValue(id, out var p) ? "someone" : id == pull.Me ? "you" : $"{p.Name.Split(' ')[0]} ({p.Job})";
    private string Whose(uint id) => id == pull.Me ? "your" : $"{Who(id)}'s";
    private string Was(uint id) => id == pull.Me ? "were" : "was";
    private string Names(IEnumerable<uint> ids) => string.Join(" and ", ids.Select(Who));
    private static string Clock(double t) => $"{(int)t / 60}:{(int)t % 60:00}";
}
