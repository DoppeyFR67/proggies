using System.Numerics;
using Proggies;

/// <summary>Made-up pulls of phase 6. Everybody stands where LPDU wants them, then one thing goes wrong.</summary>
static class Phase6Tests
{
    const uint MT = 1, OT = 2, M1 = 3, M2 = 4, R1 = 5, R2 = 6, H1 = 7, H2 = 8;

    public static void Run(Action<string, bool, WipeReport> check)
    {
        void Only(string name, WipeReport r, string kind, Sureness sure, params uint[] who) =>
            check("P6 " + name, r.Mistakes.Count == 1 && r.Mistakes[0] is var m && m.Kind == kind && m.Sure == sure && m.Who.Order().SequenceEqual(who.Order()), r);
        void Quiet(string name, WipeReport r) => check("P6 " + name, r.Mistakes.Count == 0, r);

        foreach (var inside in new[] { true, false }) Quiet($"clean run, arrows {(inside ? "inside" : "outside")} first", new Fight(inside).Report());

        // Arrows, exaflares, puddles.
        { var f = new Fight(true); f.Arrow(1, 3).Hit(H2); f.Kill(H2, f.Arrow(1, 3).T); var r = f.Report(); Only("arrow hit", r, "p6-arrow", Sureness.Sure, H2); check("P6 arrow headline and tip", r.Headline == "P6 ARROWS | arrow 4 hit YOU" && r.Advice.StartsWith("FIX: go OUT (in, wait, out"), r); }
        { var f = new Fight(false); f.Arrow(1, 3).Hit(M1); var r = f.Report(); check("P6 the same step is in when the outside is first", r.Mistakes.Single().Tip.StartsWith("go IN (out, wait"), r); }
        { var f = new Fight(true); f.Of(31662).Hit(M2); Only("exaflare hit", f.Report(), "p6-exa", Sureness.Sure, M2); }
        { var f = new Fight(true); f.Of(31663).Hit(R1); Only("slow in the puddles", f.Report(), "p6-puddle", Sureness.Sure, R1); }
        {
            var f = new Fight(true); var hit = f.Of(31663); hit.Source = new(112, 88); hit.Hit(H1);
            f.Stand(hit.T - 3, (R2, new(112, 88)));
            Only("puddle dropped away from the group", f.Report(), "p6-puddle-drop", Sureness.Likely, R2);
        }

        // Cosmo Dive.
        { var f = new Fight(true); f.Of(31655).Target(M1).At(M1, new(103, 103)); Only("DPS too close for the dive", f.Report(), "p6-dive-near", Sureness.Likely, M1); }
        { var f = new Fight(true); f.Of(31655).Target(M1).At(MT, new(88, 88)); Only("tank too far out for the dive", f.Report(), "p6-dive-far", Sureness.Likely, MT); }
        { var f = new Fight(true); f.Of(31655).Target(M1).At(M1, new(103, 103)); f.Kill(OT, f.Of(31655).T - 5); Quiet("a dead tank is not blamed for the dive", f.Report()); }
        { var f = new Fight(true); f.Of(31655).At(OT, new(98, 94)).Hit(OT); Only("tanks next to each other", f.Report(), "p6-dive-tanks", Sureness.Sure, MT, OT); }
        { var f = new Fight(true); f.Of(31656).Miss(H2).At(H2, new(92, 108)); Only("missing from the dive stack", f.Report(), "p6-dive-stack", Sureness.Likely, H2); }
        { var f = new Fight(true); var e = f.Of(31656); e.Hits.Clear(); e.Target(R2).Hit(R2).At(R2, new(85, 115)); Only("the furthest player was far from the stack", f.Report(), "p6-dive-stack", Sureness.Likely, R2); }

        { var f = new Fight(true); f.Of(31655).Target(M1).At(M1, new(107, 107)).At(MT, new(92.8f, 92.8f)); f.Same(31655, OT, new(107.5f, 92.5f)); Quiet("a group at the ring of the second dive is not too close", f.Report()); }
        { var f = new Fight(true); f.Of(31655).Target(M1).At(M1, new(107, 107)).At(MT, new(88, 88)); Only("the tank is the one too far out, not the group", f.Report(), "p6-dive-far", Sureness.Likely, MT); }
        { var f = new Fight(true); f.Of(31656).Target(MT).At(MT, new(94, 94)); Quiet("a tank in the right place that got the stack", f.Report()); }

        // Auto-attacks.
        { var f = new Fight(true); f.Autos[1].Target(MT); f.Same(32223, MT, new(100, 84)); f.Same(32223, OT, new(115, 100)); Quiet("OT stood right, MT walked out", f.Report()); }
        { var f = new Fight(true); f.Autos[1].Target(MT); f.Same(32223, MT, new(100, 84)); f.Same(32223, OT, new(108, 100)); Only("OT inside, both autos on MT", f.Report(), "p6-auto-tank", Sureness.Likely, OT); }
        { var f = new Fight(true); f.Autos[1].Target(R2); f.Same(32223, R2, new(100, 118)); Only("DPS further out than the OT", f.Report(), "p6-auto-far", Sureness.Likely, R2); }
        { var f = new Fight(true); f.Autos[1].Target(R2); f.Same(32223, R2, new(100, 112.5f)); f.Same(32223, OT, new(108, 108)); Only("OT not far enough out", f.Report(), "p6-auto-tank", Sureness.Likely, OT); }

        // Wave Cannon.
        { var f = new Fight(true); f.Beam(1, M1).Hit(H2).At(M1, new(98, 110)); Only("wrong spot in the first Wave Cannon", f.Report(), "p6-cannon-spot", Sureness.Likely, M1); }
        { var f = new Fight(true); f.Beam(2, H1).Hit(H2).At(H1, new(102, 108)); var r = f.Report(); Only("wrong side in the second Wave Cannon", r, "p6-cannon-spot", Sureness.Likely, H1); check("P6 it says which side", r.Mistakes[0].Tip.Contains("west side of the line"), r); }
        { var f = new Fight(true); f.Beam(2, H1).Hit(H2); Only("both on their spot but too close", f.Report(), "p6-cannon-close", Sureness.Likely, H1, H2); }
        { var f = new Fight(true) { Named = false }; f.Beam(1, M1).Hit(M2).At(M1, new(100, 110)); Only("guessed spots are not blamed", f.Report(), "p6-cannon-close", Sureness.Unsure, M1, M2); }
        { var f = new Fight(true); f.Of(31658).Miss(R1).At(R1, new(93, 97)); Only("missing from the line stack", f.Report(), "p6-line-missing", Sureness.Likely, R1); }
        { var f = new Fight(true); f.Of(31658).At(M2, new(100, 104)); Only("DPS in front of the tanks", f.Report(), "p6-line-front", Sureness.Likely, M2); }
        { var f = new Fight(true); f.Of(31658).At(OT, new(100, 113)); Only("tank behind the group", f.Report(), "p6-line-tank", Sureness.Likely, OT); }
        { var f = new Fight(true); f.Of(31658).At(M2, new(100, 105.7f)); Quiet("a DPS level with the tanks is too close to call", f.Report()); }
        { var f = new Fight(true); f.Of(31658).Miss(OT).At(M2, new(100, 104)); f.Kill(OT, f.Of(31658).T - 20); Quiet("nobody is blamed for standing in for a dead tank", f.Report()); }

        // Cosmo Meteor.
        { var f = new Fight(true); f.Of(31666).Hit(H2); Only("slow out of the meteor puddles", f.Report(), "p6-puddle", Sureness.Sure, H2); }
        { var f = new Fight(true); f.Meteor(OT).Hit(M2).At(M2, new(102, 112)); Only("wrong meteor spot", f.Report(), "p6-meteor-spot", Sureness.Likely, M2); }
        { var f = new Fight(true); f.Meteor(H1).At(H1, new(100, 100)).At(H2, new(101, 101)).Hit(H2); Only("both healers in the middle", f.Report(), "p6-meteor-close", Sureness.Likely, H1, H2); }
        { var f = new Fight(true); f.Of(31667).Miss(M2).At(M2, new(110, 110)); f.Same(31668, M2, new(110, 110)); Only("missing from the meteor stack", f.Report(), "p6-meteor-stack", Sureness.Likely, M2); }
        { var f = new Fight(true); foreach (var e in f.All(31668)) e.At(M1, new(97, 90)); Only("flare next to the stack", f.Report(), "p6-flare", Sureness.Likely, M1); }
        { var f = new Fight(true); f.Acts.RemoveAll(a => a.Action == 205); f.Add(f.MeteorAt + 20.5, 31669, 0); Only("no caster LB3", f.Report(), "p6-comets", Sureness.Likely, R2); }
        { var f = new Fight(true); f.Add(f.MeteorAt + 20.5, 31669, 0); Quiet("the caster LB3 was used but did not kill them all", f.Report()); }

        { var f = new Fight(true); foreach (var a in new uint[] { 31667, 31668 }) f.Same(a, M2, new(90, 95)); f.Same(31668, M1, new(85.5f, 100)); f.Of(31667).Miss(M2); Only("lost between stack and flare", f.Report(), "p6-meteor-stack", Sureness.Likely, M2); }
        { var f = new Fight(true); f.Acts.RemoveAll(a => a.Action == 205); f.Acts.Add(new(f.MeteorAt + 4, M2, 7861, 99, 0)); f.Add(f.MeteorAt + 20.5, 31669, 0); Quiet("late melee LB3 emptied the gauge, the caster is not blamed", f.Report()); }
        { var f = new Fight(true); f.Acts.RemoveAll(a => a.Action == 205); f.Kill(R2, f.MeteorAt - 20); f.Raise(R2, f.MeteorAt - 10); f.Add(f.MeteorAt + 20.5, 31669, 0); Quiet("a raised caster has no free LB3 left", f.Report()); }
        { var f = new Fight(true); f.Acts.RemoveAll(a => a.Action == 4244); f.Add(f.MeteorAt + 30.5, 31669, 0); Only("no ranged LB3", f.Report(), "p6-comets", Sureness.Likely, R1); }

        // Limit breaks.
        { var f = new Fight(true); var t = f.Of(31670).T; f.Acts.RemoveAll(a => a.T > t - 8); f.Kill(M1, t); Quiet("the recording of actions stopped early, no verdict about LB3", f.Report()); }
        { var f = new Fight(true); var t = f.Of(31670).T; f.Acts.RemoveAll(a => a.Action == 4240 && a.T > f.MeteorAt); f.Kill(MT, t - 10); f.Kill(M1, t); Quiet("MT was dead, OT is not blamed for the missing LB3", f.Report()); }
        { var f = new Fight(true); f.Acts.RemoveAll(a => a.Action == 208); f.Kill(H1, f.DoomAt - 10); f.Kill(R1, f.DoomAt + 6, false); Quiet("H1 was dead, H2 is not blamed for the missing LB3", f.Report()); }
        { var f = new Fight(true); f.Acts.RemoveAll(a => a.Action == 4240 && a.T > f.MeteorAt); f.Kill(M1, f.Of(31670).T); var r = f.Report(); Only("no tank LB3", r, "p6-tank-lb", Sureness.Sure, MT, OT); check("P6 no tank LB3 counts for nobody", r.Faults.Count == 0 && r.Headline == "P6 MAGIC NUMBER | no tank LB3 for Magic Number 1", r); }
        { var f = new Fight(true); f.Acts.Clear(); f.Kill(M1, f.Of(31670).T); Quiet("no recorded actions, no verdict about LB3", f.Report()); }
        { var f = new Fight(true); f.Acts.RemoveAll(a => a.Action == 208); f.Kill(R1, f.DoomAt + 6, false); f.Kill(M1, f.DoomAt + 6, false); Only("no healer LB3", f.Report(), "p6-healer-lb", Sureness.Sure, H1, H2); }
        { var f = new Fight(true); f.Acts.RemoveAll(a => a.Action == 208); f.Acts.Add(new(f.DoomAt - 1.5, H1, 208, H1, 0)); f.Kill(R1, f.DoomAt + 6, false); Only("healer LB3 too early", f.Report(), "p6-healer-lb-early", Sureness.Likely, H1); }
        { var f = new Fight(true); f.Add(f.MeteorAt + 82, 31648, 0).Hit(MT, OT, H1, H2, M1, M2, R1, R2); f.Kill(H2, f.MeteorAt + 82); var r = f.Report(); Only("enrage", r, "p6-enrage", Sureness.Sure); check("P6 enrage is on nobody", r.Advice == "Not on you", r); }
    }

    sealed class Hit6(double t, uint action, uint target, Vector2 source, Dictionary<uint, Vector2> at)
    {
        public double T = t;
        public uint Action = action, Main = target;
        public Vector2 Source = source;
        public float? Angle;
        public List<uint> Hits = target == 0 ? [] : [target];
        public Dictionary<uint, Vector2> Places = new(at);
        public Hit6 Hit(params uint[] who) { Hits.AddRange(who.Except(Hits)); return this; }
        public Hit6 Miss(uint who) { Hits.Remove(who); return this; }
        public Hit6 Target(uint who) { Hits.Remove(Main); Main = who; return Hit(who); }
        public Hit6 At(uint who, Vector2 place) { Places[who] = place; return this; }
    }

    sealed class Fight
    {
        public readonly List<Hit6> Effects = [];
        public readonly List<PullAct> Acts = [];
        public List<Hit6> Autos => All(32223);
        public double MeteorAt = 180, DoomAt;
        public bool Named = true;
        readonly List<PullDeath> deaths = [];
        readonly List<PullRaise> raises = [];
        readonly List<PullCast> casts = [];
        readonly List<PullStatus> statuses = [];
        readonly List<PullTrack> track = [];
        readonly Dictionary<int, double> arrows = [];

        static readonly (string Name, string Job, string Spot)[] Party = [("Max", "WAR", "MT"), ("Ola", "PLD", "OT"), ("Mia", "NIN", "M1"), ("Moe", "SAM", "M2"), ("Rin", "BRD", "R1"), ("Rex", "BLM", "R2"), ("Heidi", "WHM", "H1"), ("Hal", "SCH", "H2")];
        static Vector2 Turn(float bearing, float r) => new(100 + r * MathF.Sin(bearing * MathF.PI / 180), 100 - r * MathF.Cos(bearing * MathF.PI / 180));
        static Dictionary<uint, Vector2> All(Func<uint, Vector2> place) => Enumerable.Range(1, 8).ToDictionary(i => (uint)i, i => place((uint)i));
        static Dictionary<uint, Vector2> Spots(float r, params float[] bearings) => All(i => Turn(bearings[i - 1], r));

        // Order: MT OT M1 M2 R1 R2 H1 H2.
        static readonly Dictionary<uint, Vector2> Middle = All(_ => new(100, 100)),
            AutoSpots = All(i => i == MT ? new(100, 94) : i == OT ? new(111.3f, 111.3f) : new(100, 109)),
            DiveSpots = All(i => i == MT ? new(94, 94) : i == OT ? new(106, 94) : new(108.5f, 108.5f)),
            Clock = Spots(10, 0, 90, 225, 135, 315, 45, 270, 180),
            Pairs = Spots(8.5f, 336, 24, 246, 114, 294, 66, 204, 156),
            South = All(i => new(i == MT ? 99 : i == OT ? 101 : 100, i < 3 ? 106 : 110.5f)),
            MeteorSpots = Spots(14, 315, 180, 225, 135, 0, 45, 270, 90),
            FlareSpots = All(i => i switch { OT => new(100, 118.5f), M1 => new(81.5f, 100), H2 => new(118.5f, 100), _ => new(100, 86) });

        public Fight(bool inside)
        {
            Cast(6, 31649);
            Press(8, MT, 4240);
            Add(12, 31649, 0, Middle).Hit(1, 2, 3, 4, 5, 6, 7, 8);
            Auto(17);
            ArrowSet(1, 22, inside);
            Cast(37, 31654);
            Add(45.2, 31655, MT, DiveSpots); Add(45.2, 31655, OT, DiveSpots); Add(45.2, 31656, M1, DiveSpots).Hit(M2, R1, R2, H1, H2);
            Exaflares(56);
            Cast(79.1, 31657);
            Beams(82.1, Clock);
            Add(90.3, 31658, H2, South).Hit(1, 2, 3, 4, 5, 6, 7, 8).Angle = 0;
            ArrowSet(2, 100, inside);
            Cast(114, 31657);
            Beams(117, Pairs);

            var t = MeteorAt;
            Cast(t, 31664);
            Stand(t + 5, Middle);
            for (var i = 0; i < 8; i++) Add(t + 9, 31666, 0, MeteorSpots);
            Press(t + 8, R2, 205);
            foreach (var at in new[] { 10.2, 16.2 })
                for (uint i = 1; i <= 8; i++)
                {
                    var e = Add(t + at + (i > 4 ? 1 : 0), 32699, i, MeteorSpots);
                    if (at > 12) e.At(H1, new(100, 100));
                }
            Press(t + 20.7, R1, 4244);
            foreach (var i in new[] { OT, M1, H2 }) Add(t + 28.2, 31668, i, FlareSpots);
            Add(t + 28.2, 31667, R1, FlareSpots).Hit(MT, M2, R2, H1);
            for (var n = 0; n < 2; n++)
            {
                var hit = t + 40.5 + 16 * n;
                Cast(hit - 5, 31670);
                Press(hit - 4, n == 0 ? MT : OT, n == 0 ? 4240u : 199);
                Add(hit, 31670, 0, Middle).Hit(1, 2, 3, 4, 5, 6, 7, 8);
                for (uint i = 1; i <= 8; i++) statuses.Add(new(hit + 1.9, i, 3532, 6));
                Press(hit + 4, n == 0 ? H1 : H2, n == 0 ? 208u : 4247);
                if (n == 0) DoomAt = hit + 1.9;
            }
            for (var x = 0; x < 270; x += 5) for (uint i = 1; i <= 8; i++) Acts.Add(new(x, i, 7, 99, 1000));
        }

        void Cast(double t, uint action) => casts.Add(new(t, 99, action, 5, 0));
        void Press(double t, uint who, uint action) => Acts.Add(new(t, who, action, who, 0));
        void Auto(double t) { Add(t, 32223, MT, AutoSpots); Add(t, 32223, OT, AutoSpots); }
        void Beams(double t, Dictionary<uint, Vector2> places) { for (uint i = 1; i <= 8; i++) Add(t + (i > 4 ? 2 : 0), 31659, i, places); }
        void ArrowSet(int number, double t, bool inside)
        {
            Cast(t, 31650);
            arrows[number] = t + 8.08;
            foreach (var late in new[] { 0, 1 })
                foreach (var source in inside == (late == 0) ? new Vector2[] { new(80, 100), new(100, 80) } : [new(120, 85), new(80, 115), new(85, 80), new(115, 120)])
                    Add(t + 8.08 + late * 2.005, 31651, 0, Middle).Source = source;
            for (var wave = 1; wave < (inside ? 8 : 7); wave++) Add(t + 8.08 + wave * 2.005, 31652, 0, Middle).Source = new(80, 107.5f);
        }
        void Exaflares(double t)
        {
            Cast(t, 31660);
            Add(t + 12.1, 31661, 0, Middle);
            Add(t + 14.1, 31662, 0, Middle);
            Stand(t + 12, All(_ => new(106, 94)));
            Stand(t + 14, All(_ => new(112, 88)));
            for (var i = 0; i < 8; i++) Add(t + 15, 31663, 0, All(_ => new(112, 88))).Source = new(106, 94);
        }

        public Hit6 Add(double t, uint action, uint target, Dictionary<uint, Vector2>? at = null) { var e = new Hit6(t, action, target, new(100, 100), at ?? MeteorSpots); Effects.Add(e); return e; }
        public List<Hit6> All(uint action) => Effects.Where(e => e.Action == action).ToList();
        public Hit6 Of(uint action) => Effects.First(e => e.Action == action);
        public Hit6 Arrow(int set, int wave) => Effects.First(e => e.Action is 31651 or 31652 && Math.Abs(e.T - arrows[set] - wave * 2.005) < 0.1);
        public Hit6 Beam(int set, uint who) => All(31659).Where(e => e.Main == who).ElementAt(set - 1);
        public Hit6 Meteor(uint who) => All(32699).First(e => e.Main == who);
        public void Same(uint action, uint who, Vector2 place) { foreach (var e in All(action)) e.At(who, place); }
        public void Stand(double t, Dictionary<uint, Vector2> at) => track.Add(new(t, new(at)));
        public void Stand(double t, params (uint Who, Vector2 Place)[] moved) { var at = track.MinBy(x => Math.Abs(x.T - t))!.At; foreach (var (who, place) in moved) at[who] = place; }
        /// <summary>Dies, by default to the attack at that moment.</summary>
        public void Kill(uint who, double t, bool byHit = true)
        {
            deaths.Add(new(t + 0.1, who));
            foreach (var e in Effects.Where(e => e.T > t + 1)) e.Hits.Remove(who);
        }

        public void Raise(uint who, double t) => raises.Add(new(t, who));

        public WipeReport Report()
        {
            var pull = new Pull { Territory = 1122, Me = H2 };
            foreach (var (p, i) in Party.Select((p, i) => (p, i))) pull.Players.Add(new((uint)i + 1, p.Name + " Test", p.Job));
            foreach (var e in Effects.OrderBy(e => e.T)) pull.Effects.Add(new(e.T, e.Action, "Attack", e.Main, e.Source, [.. e.Hits.Select(h => new PullHit(h, 90_000))], e.Places, Angle: e.Angle));
            pull.Deaths.AddRange(deaths);
            pull.Raises.AddRange(raises);
            pull.Casts.AddRange(casts);
            pull.Statuses.AddRange(statuses);
            pull.Acts.AddRange(Acts);
            pull.Track.AddRange(track.OrderBy(x => x.T));
            return PullAnalyzer.Analyze(pull, "H2", Named ? Party.ToDictionary(p => p.Name + " Test", p => p.Spot) : [], "");
        }
    }
}
