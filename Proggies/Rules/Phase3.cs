using System.Numerics;

namespace Proggies;

/// <summary>The Omega Protocol, phase 3: transition, Hello World and monitors. Nobody has recorded a real one yet, so every rule stays silent when something it needs is missing.</summary>
public sealed partial class PullAnalyzer
{
    internal static readonly Dictionary<string, string> Phase3Labels = new()
    {
        ["p3-sniper-spot"] = "P3 transition, wrong spot", ["p3-sniper-stack"] = "P3 transition, missed the stack", ["p3-sniper-close"] = "P3 transition, too close", ["p3-sniper-apart"] = "P3 transition, stack too far apart",
        ["p3-fist"] = "P3 fist explosion", ["p3-ring"] = "P3 ring",
        ["p3-tower-wrong"] = "Hello World tower without a rot", ["p3-tower-colour"] = "Hello World tower of the wrong colour", ["p3-tower-missed"] = "Hello World tower missed", ["p3-tower-shared"] = "Hello World, two in one tower",
        ["p3-defam-hit"] = "hit by a defam", ["p3-defam-in"] = "defam not at the outer edge", ["p3-defam-close"] = "too close to a defam", ["p3-defam-missed"] = "didn't take the defam", ["p3-defam-shared"] = "both green tethers at one defam",
        ["p3-stack-missed"] = "Hello World stack missed", ["p3-stack-shared"] = "Hello World, both at one stack", ["p3-stack-out"] = "Hello World stack player out of place", ["p3-stack-apart"] = "Hello World stack too far apart", ["p3-stack-extra"] = "in a Hello World stack without a job there",
        ["p3-rot-hit"] = "walked into a rot explosion", ["p3-rot-stay"] = "stayed at the tower with the old rot", ["p3-rot-close"] = "too close when a rot exploded", ["p3-rot-missed"] = "didn't pick up the rot", ["p3-rot-kept"] = "left before the rot was handed over", ["p3-rot-unclear"] = "rot not handed over", ["p3-rot-mixed"] = "red and blue rot touched",
        ["p3-tether-late"] = "Hello World tether not broken", ["p3-tether-fast"] = "two tethers broken at once", ["p3-tether-early"] = "tether broken too early",
        ["p3-latent"] = "Hello World debuff ran out", ["p3-critical"] = "no immunity at Critical Error",
        ["p3-monitor-side"] = "monitor pointed the wrong way", ["p3-monitor-spot"] = "wrong monitor spot", ["p3-monitor-close"] = "too close at the monitors", ["p3-monitor-twice"] = "hit twice at the monitors",
    };

    private const uint P3Fist = 31566, P3Middle = 31567, P3Spread = 31571, P3Pair = 31572, P3HelloWorld = 31573, P3Stack = 31574, P3Defam = 31575,
        P3NoStack = 31576, P3NoDefam = 31577, P3RedRot = 31578, P3BlueRot = 31579, P3BothRots = 31580, P3RedLeft = 31581, P3BlueLeft = 31582, P3RedTower = 31583, P3BlueTower = 31584,
        P3RedMissed = 31585, P3BlueMissed = 31586, P3Patch = 31587, P3PatchLate = 32505, P3CriticalError = 31588, P3BossRight = 31595, P3BossLeft = 31596, P3MonitorHit = 31597;
    private const uint P3SpreadDebuff = 3425, P3PairDebuff = 3426, P3RedRotDebuff = 3526, P3BlueRotDebuff = 3429, P3RedSmell = 3438, P3BlueSmell = 3439,
        P3NearSmell = 3503, P3FarSmell = 3441, P3NearPatch = 3529, P3FarPatch = 3530, P3OverflowBug = 3525, P3RightMonitor = 3452, P3LeftMonitor = 3453;
    private static readonly string[] P3TransitionOrder = ["R1", "M1", "MT", "H1", "H2", "OT", "M2", "R2"], P3MonitorOrder = ["H1", "H2", "MT", "OT", "M1", "M2", "R1", "R2"];
    private static readonly string[] P3Ordinals = ["1st", "2nd", "3rd", "4th", "5th"];

    /// <summary>What a pair does in a set. Everybody goes one further in each set.</summary>
    private enum P3Job { Defam, Blue, Stack, Green }

    private void Phase3()
    {
        void Explain(string kind, params uint[] actions) { foreach (var a in actions) explains[a] = [.. explains.GetValueOrDefault(a, []), kind]; } // P5 has some of the same attacks
        Explain("p3-sniper", P3Spread, P3Pair);
        Explain("p3-fist", P3Fist);
        Explain("p3-ring", P3Middle, P3Middle + 1, P3Middle + 2, P3Middle + 3);
        Explain("p3-tower", P3RedTower, P3BlueTower, P3RedMissed, P3BlueMissed);
        Explain("p3-defam", P3Defam);
        Explain("p3-stack", P3Stack);
        Explain("p3-rot", P3RedRot, P3BlueRot, P3BothRots, P3RedLeft, P3BlueLeft);
        Explain("p3-latent", P3NoStack, P3NoDefam);
        Explain("p3-tether", P3Patch, P3PatchLate);
        Explain("p3-critical", P3CriticalError);
        Explain("p3-monitor", P3MonitorHit);
        nobodysFault.UnionWith(["p3-sniper-close", "p3-sniper-apart", "p3-defam-close", "p3-stack-apart", "p3-rot-unclear", "p3-tower-shared", "p3-defam-shared", "p3-stack-shared", "p3-rot-close", "p3-rot-mixed", "p3-tether-late", "p3-tether-fast", "p3-tether-early", "p3-latent", "p3-critical", "p3-monitor-close", "p3-monitor-twice"]);
        P3Transition();
        P3Hello();
        P3Monitors();
    }

    private List<PullEffect> P3Effects(double from, double to, params uint[] actions) => pull.Effects.Where(e => e.T >= from && e.T <= to && actions.Contains(e.Action)).OrderBy(e => e.T).ToList();

    private List<uint> P3Hits(PullEffect e) => e.Hits.Select(h => h.Id).Where(players.ContainsKey).Distinct().ToList();

    /// <summary>The player an attack was on, 0 when unclear.</summary>
    private uint P3Holder(PullEffect e) => players.ContainsKey(e.MainTarget) && e.Hits.Any(h => h.Id == e.MainTarget) ? e.MainTarget : 0;

    /// <summary>Degrees clockwise from north.</summary>
    private static double P3Angle(Vector2 at) => (Math.Atan2(at.X - Center.X, Center.Y - at.Y) * 180 / Math.PI + 360) % 360;

    #region Transition

    /// <summary>
    /// Line-up from west to east. Stacks and players without a debuff go north, the western ones of each to the west side.
    /// Spreads take west, south-west, south-east and east.
    /// </summary>
    private void P3Transition()
    {
        var given = pull.Statuses.Where(s => s.Id is P3SpreadDebuff or P3PairDebuff && !s.Gone && players.ContainsKey(s.Who)).OrderBy(s => s.T).ToList();
        var shots = pull.Effects.Where(e => e.Action is P3Spread or P3Pair).OrderBy(e => e.T).ToList();
        if (given.Count == 0 && shots.Count == 0) return;
        var end = shots.Count > 0 ? shots[0].T : given[0].T + 19;
        stages.Add((end - 28, end + 6, "P3 TRANSITION"));

        foreach (var e in P3Effects(end - 16, end + 2, P3Fist, P3Middle, P3Middle + 1, P3Middle + 2, P3Middle + 3))
        {
            var hit = P3Hits(e).Where(p => Alive(p, e.T)).ToList();
            if (hit.Count == 0) continue;
            if (e.Action == P3Fist)
                Add(e.T, Sureness.Sure, [.. hit], "p3-fist", $"{Names(hit)} stood in a fist explosion", $"fist explosion hit {Nicks(hit)}",
                    e.T < end - 0.5 ? "stay at the wall, on the side away from the first three fists" : "run to where the first three fists blew up, away from the other three");
            else Add(e.T, Sureness.Sure, [.. hit], "p3-ring", $"{Names(hit)} got hit by {(e.Action == P3Middle ? "the explosion in the middle" : "a ring")}", $"{(e.Action == P3Middle ? "middle explosion" : "ring")} hit {Nicks(hit)}",
                e.Action == P3Middle ? "stay 7y or more away from the middle" : "wait at the wall and step in after the third ring");
        }

        var spreads = given.Where(s => s.Id == P3SpreadDebuff).Select(s => s.Who).Concat(shots.Where(e => e.Action == P3Spread).Select(P3Holder)).Where(p => p != 0).Distinct().ToList();
        var stacks = given.Where(s => s.Id == P3PairDebuff).Select(s => s.Who).Concat(shots.Where(e => e.Action == P3Pair).Select(P3Holder)).Where(p => p != 0).Distinct().ToList();
        var goal = new Dictionary<uint, int>();
        var partner = new Dictionary<uint, uint>();
        if (players.Count == 8 && spreads.Count == 4 && stacks.Count == 2 && !spreads.Intersect(stacks).Any())
        {
            List<uint> Line(IEnumerable<uint> who) => who.OrderBy(p => Array.IndexOf(P3TransitionOrder, spots[p])).ToList();
            var (purple, white, none) = (Line(spreads), Line(stacks), Line(players.Keys.Except(spreads).Except(stacks)));
            for (var i = 0; i < 4; i++) goal[purple[i]] = 270 - 60 * i;
            for (var i = 0; i < 2; i++) { goal[white[i]] = goal[none[i]] = i == 0 ? 330 : 30; partner[white[i]] = none[i]; }
        }
        var sure = guessed.Count > 0 ? Sureness.Unsure : Sureness.Likely;
        // Dodging the fists moves everybody up to 14 degrees around the wall; the next spot is 60 away.
        bool Astray(uint p, PullEffect e) => goal.TryGetValue(p, out var right) && e.Positions.TryGetValue(p, out var at) && Vector2.Distance(at, Center) > 5
            && Math.Abs((P3Angle(at) - right + 540) % 360 - 180) > 35;
        void Wrong(uint p, PullEffect e, string result) => Add(e.T, sure, [p], "p3-sniper-spot", $"{Who(p)} stood {P3Way(P3Angle(e.Positions[p]))} and should have been {P3Way(goal[p])}, so {result}",
            $"{Nick(p)} went {P3Way(P3Angle(e.Positions[p]))}, belonged {P3Way(goal[p])}", $"go to the {P3Way(goal[p])} wall: {(partner.ContainsKey(p) ? "you had the stack" : spreads.Contains(p) ? "you had a spread" : "no debuff, follow your stack")}");

        // Shortly before the shots everybody crosses to where the nearest of the first three fists blew up, 14 degrees further around the wall.
        var firstFists = pull.Effects.Where(e => e.Action == P3Fist && e.T > end - 4 && e.T < end - 0.5).Select(e => P3Angle(e.Source)).ToList();
        float Off(uint p, PullEffect e)
        {
            double Turn(double from, double to) => (to - from + 540) % 360 - 180;
            var turns = firstFists.Count == 3 ? [Math.Sign(firstFists.Select(f => Turn(goal[p], f)).MinBy(Math.Abs)) * 14.0] : new[] { -14.0, 14.0 };
            return turns.Min(t => { var (sin, cos) = Math.SinCos((goal[p] + t) * Math.PI / 180); return Vector2.Distance(e.Positions[p], Center + 17 * new Vector2((float)sin, -(float)cos)); });
        }

        var told = new HashSet<uint>();
        foreach (var e in shots)
        {
            var owner = P3Holder(e);
            var hit = P3Hits(e);
            if (owner == 0 || !Alive(owner, e.T)) continue;
            if (e.Action == P3Spread && hit.Count > 1 || e.Action == P3Pair && hit.Any(spreads.Contains))
            {
                var off = hit.Where(p => Astray(p, e)).ToList();
                foreach (var p in off.Where(told.Add)) Wrong(p, e, "two shots overlapped");
                if (off.Count == 0 && !hit.All(told.Contains))
                    Add(e.T, Sureness.Likely, [.. hit], "p3-sniper-close", $"{Names(hit)} stood too close together, the shots reach 6y", $"{Nicks(hit)} too close for the P3 spreads", "stay at your own spot on the wall, 6y from everybody");
                told.UnionWith(hit);
            }
            if (e.Action != P3Pair || hit.Count > 1 || !partner.TryGetValue(owner, out var mate) || !Alive(mate, e.T) || !e.Positions.ContainsKey(mate)) continue;
            if (Astray(owner, e)) { if (told.Add(owner)) Wrong(owner, e, "nobody shared the stack"); }
            else if (Astray(mate, e)) { if (told.Add(mate)) Wrong(mate, e, $"{Who(owner)} took the stack alone"); }
            else
            {
                // Both went to the right side. The one farther from the safe spot there is the one who was off.
                var (mine, theirs, gap) = (Off(owner, e), Off(mate, e), $"{Vector2.Distance(e.Positions[owner], e.Positions[mate]):0}y");
                if (Math.Abs(mine - theirs) < 2)
                    Add(e.T, sure, [owner, mate], "p3-sniper-apart", $"{Names([owner, mate])} were {gap} apart, the stack reaches 6y", $"{Nicks([owner, mate])} too far apart for the stack", "stay right next to each other, where the first three fists blew up");
                else if (theirs > mine)
                    Add(e.T, sure, [mate], "p3-sniper-stack", $"{Who(mate)} {Was(mate)} {gap} away from {Whose(owner)} stack, it reaches 6y", $"{Nick(mate)} missed {Own(owner)} stack", "no debuff means stack: stay right next to the stack player on your side");
                else Add(e.T, sure, [owner], "p3-sniper-stack", $"{Who(owner)} had the stack and stood {gap} away from {Who(mate)}, it reaches 6y", $"{Nick(owner)} took the stack away from {Nick(mate)}", "with the stack run to where the first three fists blew up, right next to your partner");
                told.UnionWith([owner, mate]);
            }
        }
    }

    private static string P3Way(double degrees) => new[] { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" }[(int)Math.Round(((degrees % 360) + 360) % 360 / 45) % 8];

    #endregion

    #region Hello World

    private void P3Hello()
    {
        var start = pull.Casts.Where(c => c.Action == P3HelloWorld).Select(c => (double?)c.T).Min() ?? pull.Effects.Where(e => e.Action == P3HelloWorld).Select(e => (double?)e.T - 5).Min();
        if (start is not { } from) return;
        stages.Add((from, from + 19, "P3 HELLO WORLD"));
        for (var i = 0; i < 4; i++) stages.Add((from + 19 + 21 * i, i == 3 ? from + 105 : from + 40 + 21 * i, $"P3 HELLO WORLD {i + 1}/4"));
        stages.Add((from + 105, from + 118, "P3 CRITICAL ERROR"));

        foreach (var e in P3Effects(from, from + 120, P3NoStack, P3NoDefam))
            if (P3Hits(e) is { Count: > 0 } late)
                Add(e.T, Sureness.Sure, [.. late], "p3-latent", e.Action == P3NoStack ? $"{Names(late)} never shared a stack in the first three sets" : $"{Names(late)} had to be hit by a defam in the first set and {(late.Count > 1 ? "were" : Was(late[0]))} not",
                    e.Action == P3NoStack ? $"{Nicks(late)} never took a stack" : $"{Nicks(late)} didn't take the first defam", e.Action == P3NoStack ? "share one stack when you have the blue tether" : "green tether first: stand beside a defam tower");
        foreach (var e in P3Effects(from, from + 125, P3CriticalError))
            if (P3Hits(e).Where(p => pull.Statuses.Any(s => s.Who == p && s.Id == P3OverflowBug && !s.Gone && s.T >= e.T - 0.3 && s.T < e.T + 1.5)).ToList() is { Count: > 0 } bare)
                Add(e.T, Sureness.Sure, [.. bare], "p3-critical", $"{Names(bare)} had no defam immunity left at Critical Error", $"{Nicks(bare)} had no defam immunity for Critical Error", "take a defam exactly once: with the green tether, then explode with it");

        foreach (var e in P3Effects(from, from + 115, P3BothRots))
            if (P3Holder(e) is not 0 and var both && !mistakes.Any(m => m.Kind == "p3-rot-mixed" && Math.Abs(m.T - e.T) < 1))
                Add(e.T, Sureness.Likely, [both], "p3-rot-mixed", $"{Who(both)} ended up with the red and the blue rot", $"{Nick(both)} got both rots", "never touch somebody with the other colour, red and blue rot kill everyone");

        if (P3Pairs(from) is not { } first) return;
        List<uint> Members(int set, P3Job job) => first[((int)job - set + 4) % 4];
        var redDefam = P3DefamIsRed(from, Members(0, P3Job.Defam));
        for (var set = 0; set < 4; set++)
        {
            var near = from + 29.1 + 21 * set;
            // The hits of one set land together; the towers decide when.
            var towers = P3Effects(near - 3, near + 3, P3RedTower, P3BlueTower);
            var bursts = P3Effects(near - 3, near + 3, P3Defam, P3Stack);
            if (towers.Count == 0 && bursts.Count == 0) continue;
            var at = towers.Concat(bursts).Min(e => e.T);
            var current = set;
            List<uint> Of(P3Job job) => Members(current, job);
            if (redDefam is { } red) P3Towers(at, towers, red, Of(P3Job.Defam), Of(P3Job.Stack));
            P3Defams(at, bursts.Where(e => e.Action == P3Defam).ToList(), set, Of, redDefam is { } colour ? P3North(at, colour) : null);
            P3Stacks(at, bursts.Where(e => e.Action == P3Stack).ToList(), set, Of, redDefam is { } known ? P3North(at, known) : null);
            P3Rots(from, at, set, towers, Of, redDefam);
            P3Tethers(at, set, Of(P3Job.Green), Of(P3Job.Blue));
        }
    }

    /// <summary>The four pairs in the order of their first job, from how long the two tether debuffs last: 23 seconds for the first set, 21 more for each after.</summary>
    private List<uint>[]? P3Pairs(double from)
    {
        Dictionary<uint, int> Sets(uint smell) => pull.Statuses.Where(s => s.Id == smell && !s.Gone && s.T > from && s.T < from + 12 && players.ContainsKey(s.Who) && s.Seconds > 0)
            .GroupBy(s => s.Who).ToDictionary(g => g.Key, g => (int)Math.Round((g.First().Seconds + (g.First().T - from - 5) - 23) / 21));
        var (near, far) = (Sets(P3NearSmell), Sets(P3FarSmell));
        if (near.Count != 8 || far.Count != 8) return null;
        var pairs = new List<uint>[] { [], [], [], [] };
        foreach (var (p, green) in near)
        {
            if (green is < 0 or > 3 || !far.TryGetValue(p, out var blue) || (4 + (int)P3Job.Blue - blue) % 4 != (int)P3Job.Green - green) return null;
            pairs[(int)P3Job.Green - green].Add(p);
        }
        return pairs.All(p => p.Count == 2) ? pairs : null;
    }

    /// <summary>Unit vector to the middle of the two defam towers of a set. Null when the towers are not on record.</summary>
    private Vector2? P3North(double at, bool redDefam)
    {
        List<Vector2> Of(uint action) => pull.Effects.Where(e => e.Action == action && Math.Abs(e.T - at) < 1).Select(e => e.Source)
            .Concat(pull.Casts.Where(c => c.Action == action && c.At != null && c.T > at - 12 && c.T < at - 8).Select(c => c.At!.Value)).Where(p => Vector2.Distance(p, Center) is > 8 and < 20).ToList();
        Vector2 Way(List<Vector2> places) => Vector2.Normalize(places.Aggregate(Vector2.Zero, (sum, p) => sum + p - Center));
        var (defam, stack) = (Of(redDefam ? P3RedTower : P3BlueTower), Of(redDefam ? P3BlueTower : P3RedTower));
        if (defam.Any(p => defam.Any(q => Vector2.Distance(p, q) > 12))) return Way(defam);
        return stack.Any(p => stack.Any(q => Vector2.Distance(p, q) > 12)) ? -Way(stack) : null;
    }

    /// <summary>How many yalms somebody stood outside the area of their job when the towers went off. Null when the towers are not on record.</summary>
    private float? P3Off(Vector2 at, P3Job job, int set, Vector2? north)
    {
        if (north is not { } n) return null;
        var place = at - Center;
        var (side, up) = (Math.Abs(place.X * n.Y - place.Y * n.X), Vector2.Dot(place, n));
        var spot = job switch { P3Job.Defam => new(11.4f, 10), P3Job.Stack => new(5.2f, -11.5f), P3Job.Green when set < 3 => new(13.5f, 3.8f), _ => new Vector2(2.4f, -10.3f) };
        return Math.Max(0, Vector2.Distance(new(side, up), spot) - 2.5f);
    }

    private bool? P3DefamIsRed(double from, List<uint> defams)
    {
        var colours = pull.Statuses.Where(s => defams.Contains(s.Who) && !s.Gone && s.T > from && s.T < from + 15 && s.Id is P3RedSmell or P3BlueSmell or P3RedRotDebuff or P3BlueRotDebuff)
            .Select(s => s.Id is P3RedSmell or P3RedRotDebuff).Distinct().ToList();
        return colours.Count == 1 ? colours[0] : null;
    }

    private void P3Towers(double at, List<PullEffect> towers, bool redDefam, List<uint> defams, List<uint> stacks)
    {
        var soaked = new HashSet<uint>();
        foreach (var t in towers)
        {
            var red = t.Action == P3RedTower;
            var (own, other) = red == redDefam ? (defams, stacks) : (stacks, defams);
            var colour = red ? "red" : "blue";
            var inside = P3Hits(t);
            soaked.UnionWith(inside);
            foreach (var p in inside.Where(p => !own.Contains(p)))
                if (other.Contains(p)) Add(at, Sureness.Sure, [p], "p3-tower-colour", $"{Who(p)} had the {(red ? "blue" : "red")} rot but stood in a {colour} tower", $"{Nick(p)} took a {colour} tower with the {(red ? "blue" : "red")} rot", $"your tower has the colour of your rot, go {(red ? "blue" : "red")}");
                else Add(at, Sureness.Sure, [p], "p3-tower-wrong", $"{Who(p)} stood in a {colour} tower without a rot", $"{Nick(p)} stood in a tower without a rot", "with a tether stay outside the towers");
            if (own.All(inside.Contains))
                Add(at, Sureness.Likely, [.. own], "p3-tower-shared", $"{Names(own)} both took the same {colour} tower, the other one was empty", $"{Nicks(own)} in the same {colour} tower", "one each: take the tower closer to you and look where the other one goes");
        }
        if (towers.Count < 4) return; // in the sim the try ends with the first mistake, so the rest never landed
        foreach (var (pair, red) in new[] { (defams, redDefam), (stacks, !redDefam) })
            foreach (var p in pair.Where(p => !soaked.Contains(p)))
                if (Alive(p, at)) Add(at, Sureness.Sure, [p], "p3-tower-missed", $"{Who(p)} had the {(red ? "red" : "blue")} rot and did not soak a tower", $"{Nick(p)} missed {(p == pull.Me ? "your" : "their")} {(red ? "red" : "blue")} tower", $"soak a {(red ? "red" : "blue")} tower, it takes 10 seconds to go off");
                else Add(at, Sureness.Sure, [], "p3-tower-dead", $"a {(red ? "red" : "blue")} tower was empty because {Who(p)} {Was(p)} already dead", $"empty {(red ? "red" : "blue")} tower, {Nick(p)} {Was(p)} dead", "");
    }

    /// <summary>Already known to be in the wrong place for the towers of this set, so whatever else hit or missed them follows from that.</summary>
    private bool P3Lost(uint p, double at) => mistakes.Any(m => m.T == at && m.Kind.StartsWith("p3-tower-") && m.Who.Contains(p));

    private void P3Defams(double at, List<PullEffect> hits, int set, Func<P3Job, List<uint>> of, Vector2? north)
    {
        var (defams, stacks, greens) = (of(P3Job.Defam), of(P3Job.Stack), of(P3Job.Green));
        P3Job JobOf(uint p) => Enum.GetValues<P3Job>().FirstOrDefault(j => of(j).Contains(p));
        var told = new HashSet<uint>();
        void TooFarIn(uint p, float far, string names, string nicks)
        {
            if (told.Add(p)) Add(at, Sureness.Likely, [p], "p3-defam-in", $"{Who(p)} {Was(p)} only {far:0}y from the middle with the defam, too close to {names}", $"{Own(p)} defam was too far in and hit {nicks}", $"stand {15 - far:0}y further out, at max melee in the tower");
        }
        foreach (var e in hits)
        {
            var holder = P3Holder(e);
            if (holder == 0 || P3Lost(holder, at) || !e.Positions.TryGetValue(holder, out var spot)) continue;
            // One green tether belongs in it, except in the last set. With both in it the other defam has none.
            var inside = P3Hits(e).Where(p => p != holder && Alive(p, at)).ToList();
            var taken = set == 3 ? [] : inside.Where(p => greens.Contains(p) && hits.Where(o => o.Hits.Any(h => h.Id == p)).MinBy(o => Vector2.Distance(o.Positions.GetValueOrDefault(P3Holder(o), Center), o.Positions.GetValueOrDefault(p, Center))) == e).ToList();
            var extra = inside.Except(taken).Where(p => !P3Lost(p, at)).ToList();
            var far = Vector2.Distance(spot, Center);
            foreach (var p in extra.Where(e.Positions.ContainsKey))
            {
                var mine = Vector2.Distance(e.Positions[p], Center);
                // Whoever was farther from their own place caused it.
                var lead = defams.Contains(holder) ? P3Off(spot, P3Job.Defam, set, north) - P3Off(e.Positions[p], JobOf(p), set, north) : null;
                if (defams.Contains(p) && mine < 12.5f && far >= 12.5f) TooFarIn(p, mine, Who(holder), Nick(holder));
                else if (defams.Contains(holder) && far < 12.5f && lead is null or > 1)
                {
                    var blamed = extra.Where(q => !defams.Contains(q) || Vector2.Distance(e.Positions.GetValueOrDefault(q, Center), Center) >= 12.5f).ToList();
                    TooFarIn(holder, far, Names(blamed), Nicks(blamed));
                }
                else if (lead > 1) { if (told.Add(holder)) Add(at, Sureness.Likely, [holder], "p3-defam-in", $"{Whose(holder)} defam was {P3Off(spot, P3Job.Defam, set, north):0}y off its place and hit {Who(p)}", $"{Own(holder)} defam was in the wrong place and hit {Nick(p)}", "with the defam stand at the outer edge of your own tower, away from the other defam"); }
                else if (lead is >= -1) { if (told.Add(p)) Add(at, Sureness.Likely, [holder, p], "p3-defam-close", $"{Names([holder, p])} were {Vector2.Distance(e.Positions[p], spot):0}y apart, the defam reaches 20y", $"{Nicks([holder, p])} too close for the defam", "defam at max melee at the outer edge of the tower, everybody else on the far side"); }
                else if (told.Add(p))
                    Add(at, Sureness.Likely, [p], "p3-defam-hit", $"{Who(p)} {Was(p)} {Vector2.Distance(e.Positions[p], spot):0}y from {Whose(holder)} defam, it reaches 20y", $"{Nick(p)} too close to {Own(holder)} defam",
                        stacks.Contains(p) ? "take your tower on its inner edge, facing the other stack tower" : defams.Contains(p) ? "stay at max melee in your own tower" : greens.Contains(p) && set < 3 ? "green tether: stand outside the hitbox, away from the other defam" : "stand on the far side, between the two stack towers");
            }
        }
        if (set == 3 || hits.Count < 2 || greens.Any(p => !Alive(p, at)) || defams.Any(p => !Alive(p, at) || P3Lost(p, at))) return;
        var both = hits.FirstOrDefault(e => greens.All(p => e.Hits.Any(h => h.Id == p)));
        var none = greens.Where(p => !hits.Any(e => e.Hits.Any(h => h.Id == p))).ToList();
        if (both != null && hits.Any(e => !greens.Any(p => e.Hits.Any(h => h.Id == p))))
            Add(at, Sureness.Likely, [.. greens], "p3-defam-shared", $"{Names(greens)} both took the same defam, the other one had nobody", $"{Nicks(greens)} took the same defam", "one each: stand beside the defam tower closer to you, away from the other one");
        foreach (var p in none)
            Add(at, Sureness.Sure, [p], "p3-defam-missed", $"{Who(p)} had the green tether and {Was(p)} not hit by a defam", $"{Nick(p)} didn't take the defam", "with the green tether stand beside a defam tower, outside the hitbox");
    }

    private void P3Stacks(double at, List<PullEffect> hits, int set, Func<P3Job, List<uint>> of, Vector2? north)
    {
        var (stacks, blues, greens) = (of(P3Job.Stack), of(P3Job.Blue), of(P3Job.Green));
        var needed = set == 3 ? blues.Concat(greens).ToList() : blues;
        foreach (var e in hits)
        {
            var holder = P3Holder(e);
            var extra = P3Hits(e).Where(p => p != holder && !needed.Contains(p) && Alive(p, at) && !P3Lost(p, at)).ToList();
            if (holder == 0 || P3Lost(holder, at) || extra.Count == 0) continue;
            Add(at, Sureness.Likely, [.. extra], "p3-stack-extra", $"{Names(extra)} stood in {Whose(holder)} stack without a job there", $"{Nicks(extra)} stood in {Own(holder)} stack", stacks.Contains(extra[0]) ? "one stack per tower, stay in your own" : "stay 5y away from the stacks");
        }
        if (hits.Count < 2 || stacks.Any(p => !Alive(p, at) || P3Lost(p, at))) return;
        foreach (var pair in set == 3 ? new[] { blues, greens } : [blues])
        {
            if (pair.Any(p => !Alive(p, at))) continue;
            if (hits.Any(e => pair.All(p => e.Hits.Any(h => h.Id == p))) && hits.Any(e => !pair.Any(p => e.Hits.Any(h => h.Id == p))))
                Add(at, Sureness.Likely, [.. pair], "p3-stack-shared", $"{Names(pair)} both went to the same stack, the other one was short", $"{Nicks(pair)} went to the same stack", "one each: take the stack closer to you");
            foreach (var p in pair.Where(p => !hits.Any(e => e.Hits.Any(h => h.Id == p))))
            {
                // The stack player can also have been the one out of place.
                var alone = hits.Where(e => stacks.Contains(P3Holder(e)) && !pair.Any(q => e.Hits.Any(h => h.Id == q)) && e.Positions.ContainsKey(P3Holder(e)) && e.Positions.ContainsKey(p)).MinBy(e => Vector2.Distance(e.Positions[P3Holder(e)], e.Positions[p]));
                var lead = alone == null ? null : P3Off(alone.Positions[P3Holder(alone)], P3Job.Stack, set, north) - P3Off(alone.Positions[p], pair == blues ? P3Job.Blue : P3Job.Green, set, north);
                if (alone != null && lead >= -1)
                {
                    var (owner, gap) = (P3Holder(alone), $"{Vector2.Distance(alone.Positions[P3Holder(alone)], alone.Positions[p]):0}y");
                    if (lead <= 1) Add(at, Sureness.Likely, [owner, p], "p3-stack-apart", $"{Names([owner, p])} were {gap} apart, the stack reaches 5y", $"{Nicks([owner, p])} too far apart for the stack", "meet between the two stack towers, the stack player on the inner edge of the tower");
                    else if (!mistakes.Any(m => m.T == at && m.Kind == "p3-stack-out" && m.Who.Contains(owner)))
                        Add(at, Sureness.Likely, [owner], "p3-stack-out", $"{Who(owner)} had the stack and {Was(owner)} {gap} away from {Who(p)}, it reaches 5y", $"{Nick(owner)} took the stack out of reach of {Nick(p)}", "with the stack stand on the inner edge of your tower, facing the other stack tower");
                    continue;
                }
                Add(at, Sureness.Sure, [p], "p3-stack-missed", $"{Who(p)} had the {(pair == blues ? "blue" : "green")} tether and did not share a stack", $"{Nick(p)} missed the Hello World stack", "stand between the two stack towers, within 5y of one of the stack players");
            }
        }
    }

    private void P3Rots(double from, double at, int set, List<PullEffect> towers, Func<P3Job, List<uint>> of, bool? redDefam)
    {
        var places = towers.FirstOrDefault()?.Positions;
        foreach (var e in P3Effects(at + 4, at + 12, P3RedRot, P3BlueRot))
        {
            var owner = P3Holder(e);
            var caught = P3Hits(e).Where(p => p != owner && Alive(p, e.T)).ToList();
            if (owner == 0 || caught.Count == 0 || !e.Positions.ContainsKey(owner)) continue;
            // Whoever walked since the towers walked into the other. The stack players are the ones who have to leave.
            bool Moved(uint p) => places != null && places.TryGetValue(p, out var was) && e.Positions.TryGetValue(p, out var now) && Vector2.Distance(was, now) > 4;
            var colour = e.Action == P3RedRot ? "red" : "blue";
            foreach (var p in caught)
            {
                uint[] both = [owner, p];
                // Everybody else may be anywhere else by then, but the stack players have to leave the towers.
                if (places != null && both.Where(q => of(P3Job.Stack).Contains(q) && !Moved(q)).ToList() is [var stayed] && !of(P3Job.Stack).Contains(both.First(q => q != stayed)))
                {
                    var other = both.First(q => q != stayed);
                    if (!mistakes.Any(m => m.Kind == "p3-rot-stay" && m.Who.Contains(stayed) && Math.Abs(m.T - e.T) < 3))
                        Add(e.T, Sureness.Likely, [stayed], "p3-rot-stay", $"{Who(stayed)} stayed at the tower after the stack, so {Who(other)} {Was(other)} within 5y when {Whose(owner)} {colour} rot exploded", $"{Nick(stayed)} stayed at the tower with the old rot", "after your stack walk out to the side, towards the defam tower next to you, until your rot has exploded");
                    continue;
                }
                if (places == null || Moved(owner) == Moved(p))
                    Add(e.T, Sureness.Likely, both, "p3-rot-close", $"{Names(both)} were within 5y when {Whose(owner)} {colour} rot exploded", $"{Nicks(both)} too close when the rot exploded", "after the towers the stack players walk away, blue tethers go to the wall, defams stay at the marker");
                else
                {
                    var (walker, still) = Moved(owner) ? (owner, p) : (p, owner);
                    Add(e.T, Sureness.Likely, [walker], "p3-rot-hit", $"{Who(walker)} walked up to {Who(still)} before {(walker == owner ? $"{(owner == pull.Me ? "your" : "the")} own {colour} rot" : $"{Whose(owner)} {colour} rot")} exploded", $"{Nick(walker)} walked up to {Nick(still)} during a rot explosion", "keep 5y to everybody until the rots have exploded, 6 to 9 seconds after the towers");
                }
            }
        }
        // The debuff of a tower only goes away in a rot explosion of the same colour, normally the soaker's own.
        foreach (var e in P3Effects(at + 9.5, at + 12, P3RedLeft, P3BlueLeft))
        {
            if (set == 0 || redDefam is not { } red) break; // the first rots come from Omega
            var defamColour = (e.Action == P3RedLeft) == red;
            var pair = of(defamColour ? P3Job.Defam : P3Job.Stack);
            var rot = e.Action == P3RedLeft ? P3RedRotDebuff : P3BlueRotDebuff;
            bool Took(uint p) => pull.Statuses.Any(s => s.Who == p && s.Id == rot && !s.Gone && s.T > from && s.T < at);
            var soaked = towers.Where(t => t.Action == (e.Action == P3RedLeft ? P3RedTower : P3BlueTower)).SelectMany(P3Hits).ToHashSet();
            var bare = pair.Where(p => soaked.Contains(p) && Alive(p, e.T) && !Took(p)).ToList();
            // At least one hand-over must be on record, or else they are not recorded at all.
            if (bare.Count == 0 || !of(P3Job.Defam).Concat(of(P3Job.Stack)).Except(bare).Any(p => pull.Statuses.Any(s => s.Who == p && s.Id is P3RedRotDebuff or P3BlueRotDebuff && !s.Gone && s.T > at - 21 && s.T < at))) continue;
            if (mistakes.Any(m => m.Kind == "p3-rot-missed" && Math.Abs(m.T - e.T) < 1)) continue;
            foreach (var p in bare)
            {
                var name = e.Action == P3RedLeft ? "red" : "blue";
                // The jobs move on by one: who has the blue tether now had the defam before, and the green tether had the stack.
                var (carrier, fault) = P3HandOver(p, pair.FirstOrDefault(q => q != p), of(defamColour ? P3Job.Blue : P3Job.Green), defamColour, at - 21, e.Action == P3RedLeft ? P3RedTower : P3BlueTower, rot, set, red);
                if (carrier != 0 && !Alive(carrier, at - 18)) Add(e.T, Sureness.Sure, [], "p3-rot-dead", $"{Who(p)} got no {name} rot after set {set} because {Who(carrier)} {Was(carrier)} dead", $"no {name} rot for {Nick(p)}, {Nick(carrier)} {Was(carrier)} dead", "");
                else if (fault == p) Add(e.T, Sureness.Likely, [p], "p3-rot-missed", $"{Who(p)} did not pick up the {name} rot after set {set}, so the tower debuff stayed", $"{Nick(p)} didn't pick up the {name} rot", defamColour ? "after your defam run onto the defam player at the marker" : "after your stack run onto the stack player");
                else if (fault != 0) Add(e.T, Sureness.Likely, [fault], "p3-rot-kept", $"{Who(fault)} left before {Who(p)} could take the {name} rot after set {set}, so the tower debuff stayed", $"{Nick(fault)} left before {Nick(p)} had the {name} rot", defamColour ? "after your defam wait at the marker until somebody took your rot" : "after your stack stand still for 2 seconds until somebody took your rot");
                else Add(e.T, Sureness.Unsure, carrier == 0 ? [p] : [p, carrier], "p3-rot-unclear", $"{Who(p)} did not get the {name} rot after set {set}, so the tower debuff stayed", $"{Nick(p)} didn't get the {name} rot", defamColour ? "defam and green tether meet at the marker after each set" : "blue tether and stack player touch right after the stack");
            }
        }
    }

    /// <summary>Who had the rot that somebody should have taken after a set, and whose fault it was: whoever was not at the place to meet. 0 when unclear.</summary>
    private (uint Carrier, uint Fault) P3HandOver(uint taker, uint partner, List<uint> carriers, bool defam, double before, uint tower, uint rot, int set, bool redDefam)
    {
        var towers = pull.Effects.Where(e => e.Action == tower && Math.Abs(e.T - before) < 3).ToList();
        if (towers.Count == 0 || !towers[0].Positions.TryGetValue(taker, out var from)) return (0, 0);
        // One taker for each carrier, so the shorter way for both pairs counts.
        if (carriers.Count != 2 || !carriers.All(towers[0].Positions.ContainsKey) || !towers[0].Positions.TryGetValue(partner, out var beside)) return (0, 0);
        float Way(uint mine, uint theirs) => Vector2.Distance(towers[0].Positions[mine], from) + Vector2.Distance(towers[0].Positions[theirs], beside);
        var carrier = Way(carriers[0], carriers[1]) <= Way(carriers[1], carriers[0]) ? carriers[0] : carriers[1];
        // A rot that was passed on too early also explodes too early. Then neither of these two did anything wrong now.
        if (!pull.Statuses.Any(s => s.Who == carrier && s.Id == rot && !s.Gone && s.T < before + 1) || pull.Statuses.Any(s => s.Who == carrier && s.Id == rot && s.Gone && s.T > before - 8 && s.T < before + 3)) return (carrier, 0);
        var meet = towers[0].Positions[carrier];
        if (!defam && P3Off(meet, P3Job.Stack, set - 1, P3North(before, redDefam)) > P3Off(from, P3Job.Blue, set - 1, P3North(before, redDefam)) + 1) return (carrier, carrier);
        if (defam && towers.Select(t => t.Source).MinBy(s => Vector2.Distance(s, meet)) is var middle && Vector2.Distance(middle, Center) > 8) meet = Center + 13 * Vector2.Normalize(middle - Center);
        var track = pull.Track.Where(t => t.T > before + 1.2 && t.T < before + 4 && t.At.ContainsKey(taker) && t.At.ContainsKey(carrier)).ToList();
        if (track.Count < 4) return (carrier, 0);
        // Defams wait at the marker. The stack players may go once the rot is taken, a good second after the stack.
        var strayed = track.Where(t => t.T < before + (defam ? 2.7 : 2)).Select(t => Vector2.Distance(t.At[carrier], meet)).DefaultIfEmpty(99).Max();
        var closest = track.Min(t => Vector2.Distance(t.At[taker], meet));
        if (strayed > 4) return (carrier, closest < 4 ? carrier : 0);
        return (carrier, closest > strayed + 1 ? taker : 0);
    }

    /// <summary>Blue breaks first by moving 9y apart, green a second later by moving closer than 9y. In the last set green goes first.</summary>
    private void P3Tethers(double at, int set, List<uint> greens, List<uint> blues)
    {
        double? Broke(List<uint> pair, uint debuff) => pull.Statuses.Where(s => s.Gone && s.Id == debuff && pair.Contains(s.Who) && s.T > at - 2 && s.T < at + 10).Select(s => (double?)s.T).Min();
        foreach (var e in P3Effects(at + 7, at + 10.5, P3PatchLate).DistinctBy(e => Math.Round(e.T)))
        {
            foreach (var (pair, debuff, green) in new[] { (greens, P3NearPatch, true), (blues, P3FarPatch, false) })
            {
                // Only the pair that still had its debuff, and only when that was recorded.
                if (!pull.Statuses.Any(s => pair.Contains(s.Who) && s.Id == debuff && !s.Gone && s.T > at - 3) || Broke(pair, debuff) < e.T - 0.5 || pair.Any(p => !Alive(p, e.T))) continue;
                var apart = pair.All(e.Positions.ContainsKey) ? $", they were {Vector2.Distance(e.Positions[pair[0]], e.Positions[pair[1]]):0}y apart" : "";
                Add(e.T, Sureness.Sure, [.. pair], "p3-tether-late", $"{Names(pair)} did not break their {(green ? "green" : "blue")} tether in time{apart}", $"{Nicks(pair)} didn't break the {(green ? "green" : "blue")} tether", green ? "green: get closer than 9y to each other" : "blue: get 9y or more apart from each other");
            }
        }
        if (Broke(greens, P3NearPatch) is not { } near || Broke(blues, P3FarPatch) is not { } far) return;
        // Both numbers are read ten times a second. Only with the explosion on record.
        bool Seen(double t) => pull.Effects.Any(e => e.Action == P3Patch && Math.Abs(e.T - t) < 0.4);
        if (Seen(near) && Seen(far) && Math.Abs(near - far) < 0.8)
        {
            var late = near > far ? greens : blues;
            Add(Math.Max(near, far), Sureness.Likely, [.. late], "p3-tether-fast", $"the two tethers broke {Math.Abs(near - far):0.0}s apart, {Names(late)} had to wait", $"{Nicks(late)} broke the {(late == greens ? "green" : "blue")} tether too early", "wait a second after the other tether, until its debuff is gone");
        }
        foreach (var (pair, t, green) in new[] { (greens, near, true), (blues, far, false) })
            if (Seen(t) && t > at + 0.15 && t < at + 0.8)
                Add(t, Sureness.Likely, [.. pair], "p3-tether-early", $"{Names(pair)} broke the {(green ? "green" : "blue")} tether {t - at:0.0}s after the towers, on top of the vulnerability", $"{Nicks(pair)} broke the {(green ? "green" : "blue")} tether too early", "wait a second after the towers, then break it");
    }

    #endregion

    #region Monitors

    /// <summary>
    /// Omega scans one side, three players scan with their own monitor. Each scan has to find exactly two players and nobody may be hit twice.
    /// Places are written for Omega scanning west and mirrored for east.
    /// </summary>
    private void P3Monitors()
    {
        foreach (var cast in pull.Casts.Where(c => c.Action is P3BossRight or P3BossLeft)) stages.Add((cast.T - 8, cast.T + 16, "P3 MONITORS"));
        foreach (var boss in pull.Effects.Where(e => e.Action is P3BossRight or P3BossLeft).ToList())
        {
            stages.Add((boss.T - 18, boss.T + 6, "P3 MONITORS"));
            var hits = P3Effects(boss.T - 0.5, boss.T + 1.5, P3MonitorHit);
            var held = players.Keys.ToDictionary(p => p, p => pull.Statuses.LastOrDefault(s => s.Who == p && s.Id is P3RightMonitor or P3LeftMonitor && !s.Gone && s.T > boss.T - 14 && s.T < boss.T)?.Id ?? 0);
            var line = players.Keys.OrderBy(p => Array.IndexOf(P3MonitorOrder, spots[p])).ToList();
            var (screens, idle) = (line.Where(p => held[p] != 0).ToList(), line.Where(p => held[p] == 0).ToList());
            if (hits.Count == 0 || players.Count != 8 || screens.Count != 3 || players.Keys.Any(p => !Alive(p, boss.T))) continue; // with somebody dead the count is off anyway
            var at = hits[0].Positions;
            if (!players.Keys.All(at.ContainsKey)) continue;

            var times = players.Keys.ToDictionary(p => p, p => hits.Count(e => e.Hits.Any(h => h.Id == p)));
            var twice = times.Where(x => x.Value > 1).Select(x => x.Key).ToList();
            if (twice.Count == 0 && (hits.Count < 8 || times.Values.All(n => n == 1))) continue;

            // Omega stands facing north, so its right is east.
            var safe = boss.Action == P3BossRight ? -1 : 1;
            var side = safe > 0 ? "east" : "west";
            Vector2 Spot(float x, float z) => Center + new Vector2(x * safe, z);
            Vector2[] ways = [new(safe, 0), new(0, -1), new(0, 1)];
            string[] wayNames = [side, "north", "south"];
            Vector2[] goals = [Spot(9.2f, -11.6f), Spot(-9.2f, -8.4f), Spot(-9.2f, 8.4f)];
            var sure = guessed.Count > 0 ? Sureness.Unsure : Sureness.Likely;
            var t = hits[0].T;
            var blamed = new HashSet<uint>();

            for (var i = 0; i < 3; i++)
            {
                var p = screens[i];
                if (P3Turned(p, t) is not { } turn) continue;
                var right = new Vector2(-MathF.Cos(turn), MathF.Sin(turn));
                var way = held[p] == P3RightMonitor ? right : -right;
                if (Vector2.Dot(way, ways[i]) > 0.5f) continue;
                blamed.Add(p);
                var went = P3Way(P3Angle(Center + way));
                Add(t, sure, [p], "p3-monitor-side", $"{Whose(p)} monitor pointed {went}, but as the {P3Ordinals[i]} with a monitor it had to point {wayNames[i]}", $"{Own(p)} monitor pointed {went}, needed {wayNames[i]}",
                    $"{P3Ordinals[i]} with a {(held[p] == P3RightMonitor ? "right" : "left")} monitor: face {P3Way(P3Angle(Center + P3Face(ways[i], held[p] == P3RightMonitor)))}, so it points {wayNames[i]}");
            }

            (Vector2[] Places, string Where)[] jobs =
            [
                ([Spot(1.9f, -16.6f)], $"north, just {side} of the middle"),
                ([Spot(13.3f, -4.5f), Spot(13.4f, 4.8f)], $"{side}, at max melee"),
                ([Spot(13.3f, -4.5f), Spot(13.4f, 4.8f)], $"{side}, at max melee"),
                ([Spot(6, 10.9f), Spot(2.1f, 17.9f)], $"south, just {side} of the middle"),
                ([Spot(6, 10.9f), Spot(2.1f, 17.9f)], $"south, just {side} of the middle"),
            ];
            for (var i = 0; i < 8; i++)
            {
                var screen = i < 3;
                var p = screen ? screens[i] : idle[i - 3];
                var places = screen ? [goals[i]] : jobs[i - 3].Places;
                var off = places.Min(x => Vector2.Distance(x, at[p]));
                if (off < 7 || !blamed.Add(p)) continue; // no strat is that exact
                var where = screen ? $"{wayNames[i == 2 ? 2 : 1]}-{(i == 0 ? side : safe > 0 ? "west" : "east")} marker" : jobs[i - 3].Where;
                Add(t, sure, [p], "p3-monitor-spot", $"{Who(p)} {Was(p)} the {P3Ordinals[screen ? i : i - 3]} {(screen ? "with" : "without")} a monitor and stood {off:0}y away from that spot ({where})", $"{Nick(p)} stood in the wrong monitor spot", $"{P3Ordinals[screen ? i : i - 3]} {(screen ? "with" : "without")} a monitor: go {(screen ? "to the " : "")}{where}");
            }
            if (blamed.Count > 0) continue;

            foreach (var p in twice)
            {
                var close = players.Keys.Where(q => q != p && Vector2.Distance(at[p], at[q]) < 7 && hits.Any(e => e.MainTarget == q)).ToList();
                if (close.Count == 0) Add(t, Sureness.Unsure, [], "p3-monitor-twice", $"{Who(p)} {Was(p)} hit twice at the monitors", $"{Nick(p)} {Was(p)} hit twice at the monitors", "");
                else if (!close.Any(q => q < p && twice.Contains(q))) // report the two once
                    Add(t, Sureness.Likely, [p, .. close], "p3-monitor-close", $"{Names([p, .. close])} stood within 7y of each other", $"{Nicks([p, .. close])} too close at the monitors", "keep 7y to everybody, the hits splash");
            }
        }
    }

    /// <summary>Which way somebody has to look for a monitor on the right or left to point a given way.</summary>
    private static Vector2 P3Face(Vector2 way, bool right) => right ? new(way.Y, -way.X) : new(-way.Y, way.X);

    /// <summary>Which way somebody faced, 0 is south and a quarter turn is east. Null when they were still turning or it was not recorded.</summary>
    private float? P3Turned(uint p, double at)
    {
        var last = pull.Track.Where(t => t.T <= at + 0.1 && t.T > at - 0.7 && t.Turn?.ContainsKey(p) == true).OrderBy(t => t.T).TakeLast(2).Select(t => t.Turn![p]).ToList();
        return last.Count == 2 && MathF.Cos(last[0] - last[1]) > 0.8f ? last[1] : null;
    }

    #endregion
}
