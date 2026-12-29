using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility.Raii;

namespace Proggies;

/// <summary>The replay inside the window: a map from above, a time bar, and buttons that jump to the mistakes and deaths.</summary>
public sealed partial class MainWindow
{
    private const float Before = 8, JumpBefore = 4; // seconds shown ahead of the wipe and ahead of a chosen moment
    private static readonly float[] Speeds = [0.25f, 0.5f, 1f];

    private Replay? replay;
    private WipeReport? replayReport;
    private List<Moment> moments = [];
    private (Vector2 Center, float Radius) view;
    private double clock;
    private float speed = 1;
    private bool playing, staged;
    private Task<PullScene?>? loading;
    private Func<uint, AttackShape?> look = _ => null;
    private const double Hold = 1.5; // seconds a snapshot stays readable

    private void Watch(Pull pull)
    {
        staged = false;
        look = Fresh(pull, null);
        replay = new Replay(pull);
        loading = pull.Scene == null && File.Exists(PullRecorder.SceneOf(pull)) ? Task.Run(() => LoadScene(pull)) : null;
        replayReport = PullRecorder.Report(pull);
        moments = replay.Moments(replayReport);
        view = pull.Territory == PullAnalyzer.OmegaProtocol ? (new(100, 100), 22) : replay.Area();
        Jump(replayReport.At > 0 ? replayReport.At - Before : replay.Begin);
    }

    private static PullScene? LoadScene(Pull pull)
    {
        try { return PullScene.Read(PullRecorder.SceneOf(pull)); }
        catch (Exception e) { Plugin.Log.Warning(e, "no full recording"); return null; }
    }

    /// <summary>The big part of a recording comes a moment later.</summary>
    private void Loaded()
    {
        if (loading is not { IsCompleted: true } done) return;
        loading = null;
        if (done.Result is not { } scene) return;
        var pull = replay!.Pull;
        pull.Scene = scene;
        replay = new Replay(pull); // holds the scene from here on
        pull.Scene = null;
        look = Fresh(pull, scene);
    }

    private static Func<uint, AttackShape?> Fresh(Pull pull, PullScene? scene)
    {
        var known = new Dictionary<uint, AttackShape?>();
        return action => known.TryGetValue(action, out var shape) ? shape : known[action] = Look(action, pull, scene);
    }

    private void Jump(double t)
    {
        clock = Math.Clamp(t, replay!.Begin, replay.End);
        playing = true;
    }

    /// <summary>Size and shape of an attack from the game's data; null when it has none worth drawing.</summary>
    private static AttackShape? Look(uint action, Pull pull, PullScene? scene = null)
    {
        if (action is 31492 or 31493 or 31494) return new(ShapeKind.Circle, 3, Warn: 8); // towers, the last one was missed; they stand there well before they go off
        var sheet = Plugin.Data.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        if (sheet.GetRowOrDefault(action) is not { } a || a.EffectRange is 0 or >= 100) return null; // the whole arena
        var (warn, range, marker) = (a.Cast100ms / 10f, (float)a.EffectRange, a.Omen.ValueNullable?.Path.ExtractText());
        // A marker that was really on the ground there shortly before.
        string? Seen() => scene == null ? null : pull.Effects.Where(e => e.Action == action)
            .Select(e => scene.Effects.LastOrDefault(p => p.Path.StartsWith("vfx/omen/") && p.From < e.T && p.From > e.T - 12 && p.To > e.T - 2 && Vector2.Distance(new(p.At.X, p.At.Z), e.Source) < 1)?.Path).FirstOrDefault(p => p != null);
        AttackShape Cone(bool reach)
        {
            var (name, reachOf) = (a.Name.ExtractText(), a.EffectRange);
            var twins = name == "" ? [] : Enumerable.Range((int)action - 60, 121).Where(i => i > 0 && i != action).Select(i => sheet.GetRowOrDefault((uint)i))
                .Where(b => b is { CastType: 3 or 13 } && b.Value.EffectRange == reachOf && b.Value.Name.ExtractText() == name).Select(b => b!.Value.Omen.ValueNullable?.Path.ExtractText());
            var (fan, sure) = ShapeBook.Fan(action, marker, Seen(), twins, () => ShapeBook.Learn(action, PullRecorder.Pulls.Append(pull).Distinct()));
            return new(ShapeKind.Cone, range, Fan: fan, Warn: warn, Reach: reach, Exact: sure);
        }
        AttackShape Donut()
        {
            var (hole, sure) = ShapeBook.Hole(action, marker, Seen(), range);
            return new(ShapeKind.Donut, range, Warn: warn, Ground: a.TargetArea, Inner: hole, Exact: sure);
        }
        return a.CastType switch
        {
            2 or 6 or 7 => new(ShapeKind.Circle, range, Warn: warn, Ground: a.TargetArea, Exact: a.CastType != 6),
            5 => new(ShapeKind.Circle, range, Warn: warn, Ground: a.TargetArea, Reach: true),
            3 => Cone(true),
            13 => Cone(false),
            4 => new(ShapeKind.Line, range, a.XAxisModifier, Warn: warn, Reach: true),
            12 => new(ShapeKind.Line, range, a.XAxisModifier, Warn: warn),
            8 => new(ShapeKind.Line, range, a.XAxisModifier, Warn: warn, Charge: true),
            10 => Donut(),
            11 => new(ShapeKind.Cross, range, a.XAxisModifier, Warn: warn),
            _ => null,
        };
    }

    private void DrawReplay()
    {
        if (Plugin.Condition[ConditionFlag.InCombat]) { (replay, loading) = (null, null); return; } // the next pull started
        Loaded();
        if (playing)
        {
            clock += Math.Min(ImGui.GetIO().DeltaTime, 0.1f) * speed;
            if (clock >= replay!.End) (clock, playing) = (replay.End, false);
        }

        if (ImGui.Button("Back")) { (replay, loading) = (null, null); return; }
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        var headline = replayReport!.Headline;
        var cut = headline.IndexOf(" | ", StringComparison.Ordinal);
        using (ImRaii.TextWrapPos(0)) Wrapped($"{replay!.Pull.Start:HH:mm}  {(cut > 0 ? headline[(cut + 3)..] : headline)}", White);

        if (!stage.Running) staged = false;
        if (staged)
        {
            DrawControls();
            DrawLabels();
            using var jumps = ImRaii.Child("jumps", Vector2.Zero);
            if (jumps) DrawMoments();
            return;
        }

        var room = ImGui.GetContentRegionAvail();
        var controls = ImGui.GetFrameHeightWithSpacing() * 3 + Px(6);
        var side = Math.Max(Px(170), room.X * 0.3f);
        var map = Math.Max(Px(160), Math.Min(room.X - side - Px(10), room.Y - controls));
        DrawMap(map);
        ImGui.SameLine(0, Px(10));
        using (var list = ImRaii.Child("moments", new Vector2(0, map)))
            if (list) DrawMoments();
        DrawControls();
    }

    private void DrawControls()
    {
        if (ImGui.Button(playing ? "Pause##play" : "Play##play", new Vector2(Px(80), 0)))
        {
            if (!playing && clock >= replay!.End) clock = replay.Begin;
            playing = !playing;
        }
        ImGui.SameLine();
        if (ImGui.Button("-5s")) clock = Math.Max(replay!.Begin, clock - 5);
        ImGui.SameLine();
        if (ImGui.Button("+5s")) clock = Math.Min(replay!.End, clock + 5);
        foreach (var s in Speeds)
        {
            ImGui.SameLine();
            if (Choice(s.ToString("0.##", CultureInfo.InvariantCulture) + "x", speed == s)) speed = s;
        }
        if (Plugin.Config.FullReplay)
        {
            ImGui.SameLine();
            if (Choice("Full replay", staged)) { staged = !staged; if (staged) stage.Start(replay!, view.Center, view.Radius); }
            if (staged)
            {
                ImGui.SameLine();
                if (Choice("From above", stage.FromAbove)) stage.FromAbove = !stage.FromAbove;
                ImGui.SameLine();
                if (Choice("Hide boss", stage.HideBoss)) stage.HideBoss = !stage.HideBoss;
            }
            if (loading != null) { ImGui.SameLine(); ImGui.TextColored(Grey, "loading the arena..."); }
            if (stage.Problem != "") Wrapped(stage.Problem, Orange);
        }
        var (boxes, ghosts) = (Plugin.Config.Hitboxes, Plugin.Config.Snapshots);
        if (Choice("Hitboxes", boxes)) { Plugin.Config.Hitboxes = !boxes; Plugin.Config.Save(); }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Exact areas of attacks and the ring of the boss. A dashed edge means the angle is a guess.");
        ImGui.SameLine();
        if (Choice("Snapshots", ghosts)) { Plugin.Config.Snapshots = !ghosts; Plugin.Config.Save(); }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Where everybody stood when an attack counted. Red was hit, green was safe.");
        ImGui.SetNextItemWidth(-1);
        var t = (float)clock;
        if (ImGui.SliderFloat("##time", ref t, (float)replay!.Begin, (float)replay.End, $"{Clock(clock)} / {Clock(replay.End)}")) (clock, playing) = (t, false);
    }

    /// <summary>Names, HP, damage and attack areas on top of the game world.</summary>
    private void DrawLabels()
    {
        var draw = ImGui.GetBackgroundDrawList();
        uint Color(Vector4 c, float alpha = 1) => ImGui.GetColorU32(c with { W = alpha });
        bool Spot(Vector2 p, float up, out Vector2 at) => Plugin.GameGui.WorldToScreen(new Vector3(p.X, up, p.Y) + stage.Shift, out at, out _); // beside the screen is fine, behind the camera is not
        Vector2? Ground(Vector2 p) => Spot(p, 0.05f, out var at) ? at : null;
        void Label(Vector2 p, string name, byte? hp, bool dead, bool me)
        {
            if (!Spot(p, 2.2f, out var at)) return;
            draw.AddText(at - new Vector2(ImGui.CalcTextSize(name).X / 2, Px(26)), Color(dead ? Grey : me ? Blue : White), name);
            if (hp is not { } h || dead) return;
            var (from, width) = (at - new Vector2(Px(28), Px(5)), Px(56));
            draw.AddRectFilled(from, from + new Vector2(width, Px(6)), Color(Dark));
            draw.AddRectFilled(from, from + new Vector2(width * h / 100, Px(6)), Color(h > 50 ? Green : h > 20 ? Orange : Red));
        }

        DrawAreas(draw, Ground, true);
        if (!replay!.RealTethers) foreach (var t in replay.Tethers(clock))
            if (Spot(t.From, 1, out var a) && Spot(t.To, 1, out var b)) draw.AddLine(a, b, Color(Orange), Px(3));
        var foes = replay!.Foes(clock);
        foreach (var f in foes.Where(f => !f.Extra)) Label(f.At, replay.Pull.Looks.FirstOrDefault(l => l.Id == f.Id)?.Name ?? "Boss", f.Hp, false, false);
        foreach (var p in replay.Players(clock))
        {
            var me = p.Player.Id == replay.Pull.Me;
            Label(p.At, (me ? "You" : p.Player.Name.Split(' ')[0]) + (p.Dead ? " (dead)" : ""), p.Hp is { } hp ? (byte)(hp * 100) : null, p.Dead, me);
        }
        var stack = new Dictionary<uint, int>();
        foreach (var (who, amount, ago) in replay.Damage(clock))
        {
            var foe = foes.FirstOrDefault(f => f.Id == who);
            if ((foe?.At ?? replay.Where(who, clock)) is not { } p || !Spot(p, 1.5f, out var at)) continue;
            var row = stack[who] = stack.GetValueOrDefault(who) + 1;
            draw.AddText(at + new Vector2(Px(24), -row * ImGui.GetTextLineHeight() - ago * Px(20)), Color(foe == null ? Red : White, 1 - ago / 1.2f), $"{amount:N0}");
        }
    }

    /// <summary>Attack areas, the rings of the enemies, and the ghosts of the last snapshot. The same for the map and the game world.</summary>
    private void DrawAreas(ImDrawListPtr draw, Func<Vector2, Vector2?> spot, bool world)
    {
        uint Color(Vector4 c, float alpha) => ImGui.GetColorU32(c with { W = alpha });
        List<Vector2>? On(Vector2[] points)
        {
            var on = new List<Vector2>();
            foreach (var p in points) if (spot(p) is { } at) on.Add(at); else return null;
            return on;
        }
        void Loop(Vector2[] points, uint color, float width, bool dashed = false)
        {
            if (On(points) is not { } on) return;
            for (var i = 0; i < on.Count; i++)
            {
                var (a, b) = (on[i], on[(i + 1) % on.Count]);
                if (!dashed) { draw.AddLine(a, b, color, width); continue; }
                var steps = Math.Clamp((int)(Vector2.Distance(a, b) / Px(8)), 1, 200);
                for (var k = i % 2; k < Math.Max(steps, 2); k += 2) if (k < steps) draw.AddLine(Vector2.Lerp(a, b, k / (float)steps), Vector2.Lerp(a, b, (k + 1) / (float)steps), color, width);
            }
        }

        if (Plugin.Config.Hitboxes)
        {
            var smooth = draw.Flags;
            foreach (var s in replay!.Shapes(clock, look, Plugin.Config.Snapshots ? Hold : 0.8))
            {
                var (fill, edge) = s.Landed ? (Color(Red, 0.35f * s.Strength), Color(Red, s.Strength)) : (Color(Orange, 0.12f), Color(Orange, 0.7f));
                // In the world the far end of a long attack can be behind the camera.
                var (pieces, edges) = (world ? s with { Range = Math.Min(s.Range, 45) } : s).Outline();
                draw.Flags = smooth & ~ImDrawListFlags.AntiAliasedFill; // no seams between the pieces
                foreach (var piece in pieces)
                {
                    if (On(piece) is not { } on) continue;
                    foreach (var at in on) draw.PathLineTo(at);
                    draw.PathFillConvex(fill);
                }
                draw.Flags = smooth;
                foreach (var line in edges) Loop(line, edge, Px(2), !s.Exact);
            }
            foreach (var foe in replay.Foes(clock).Where(f => !f.Extra))
                if (replay.LookOf(foe.Id, clock) is { Radius: > 0 } big) Loop(new MapShape(ShapeKind.Circle, foe.At, big.Radius, 0, 0, 0, true, 1).Outline().Edge[0], Color(Red, 0.6f), Px(1.5f));
            if (world) foreach (var p in replay.Players(clock).Where(p => !p.Dead)) if (spot(p.At) is { } dot) draw.AddCircleFilled(dot, Px(3), Color(p.Player.Id == replay.Pull.Me ? Blue : White, 1)); // only this point counts, not the body
        }
        if (!Plugin.Config.Snapshots) return;
        foreach (var g in replay!.Ghosts(clock, look, Hold))
        {
            if (spot(g.At) is not { } at) continue;
            draw.AddCircleFilled(at, Px(5), Color(g.Hit ? Red : Green, g.Strength));
            draw.AddCircle(at, Px(8), Color(White, g.Strength), 20, Px(1.5f));
        }
    }

    private static string Clock(double t) => $"{(int)Math.Max(0, t) / 60}:{(int)Math.Max(0, t) % 60:00}";

    private void DrawMoments()
    {
        ImGui.TextColored(Grey, "Jump to");
        for (var i = 0; i < moments.Count; i++)
        {
            var m = moments[i];
            using var color = ImRaii.PushColor(ImGuiCol.Text, m.Death ? Red : Orange);
            using var wrap = ImRaii.TextWrapPos(0);
            var at = ImGui.GetCursorPos();
            ImGui.TextWrapped($"{Clock(m.T)}  {(m.Death ? m.Label + " died" : m.Label)}");
            var size = new Vector2(ImGui.GetContentRegionAvail().X, ImGui.GetItemRectSize().Y);
            var after = ImGui.GetCursorPos();
            ImGui.SetCursorPos(at);
            if (ImGui.InvisibleButton($"moment{i}", Vector2.Max(size, Vector2.One))) Jump(m.T - JumpBefore);
            if (ImGui.IsItemHovered()) ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), ImGui.GetColorU32(Accent), Px(4));
            ImGui.SetCursorPos(after);
        }
        ImGui.Spacing();
        ImGui.TextColored(Grey, "Last hits");
        using (ImRaii.TextWrapPos(0))
            foreach (var line in replay!.Log(clock).Take(12)) Wrapped(line, line.EndsWith(" died") ? Red : White);
    }

    private void DrawMap(float size)
    {
        var draw = ImGui.GetWindowDrawList();
        var corner = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new(size));
        var scale = size / 2 / view.Radius;
        Vector2 Spot(Vector2 p) => corner + new Vector2(size / 2) + (p - view.Center) * scale; // north is up, like on the game's map
        uint Color(Vector4 c, float alpha = 1) => ImGui.GetColorU32(c with { W = alpha });

        draw.PushClipRect(corner, corner + new Vector2(size), true);
        draw.AddRectFilled(corner, corner + new Vector2(size), Color(Track), Px(8));
        if (replay!.Pull.Territory == PullAnalyzer.OmegaProtocol)
        {
            draw.AddCircleFilled(Spot(view.Center), 20 * scale, Color(CardBack), 64);
            draw.AddCircle(Spot(view.Center), 20 * scale, Color(Red, 0.7f), 64, Px(2)); // the wall
        }
        draw.AddText(corner + new Vector2(size / 2 - ImGui.CalcTextSize("N").X / 2, Px(2)), Color(Grey), "N");

        DrawAreas(draw, p => Spot(p), false);
        foreach (var t in replay.Tethers(clock)) draw.AddLine(Spot(t.From), Spot(t.To), Color(Orange), Px(3));
        foreach (var boss in replay.Foes(clock))
        {
            var at = Spot(boss.At);
            draw.AddCircleFilled(at, Px(boss.Extra ? 6 : 9), Color(boss.Extra ? Grey : Red));
            if (!boss.Extra) draw.AddLine(at, at + new Vector2(MathF.Sin(boss.Angle), MathF.Cos(boss.Angle)) * Px(22), Color(Red), Px(3));
        }

        var icon = Math.Clamp(size * 0.06f, Px(16), Px(34));
        foreach (var p in replay.Players(clock).OrderBy(p => p.Dead ? 0 : p.Player.Id == replay.Pull.Me ? 2 : 1)) // the dead below, yourself on top
        {
            var me = p.Player.Id == replay.Pull.Me;
            var at = Spot(p.At);
            for (var i = 1; i < p.Trail.Count && !p.Dead; i++)
                if (Vector2.Distance(p.Trail[i - 1], p.Trail[i]) < 12) draw.AddLine(Spot(p.Trail[i - 1]), Spot(p.Trail[i]), Color(me ? Blue : Grey, 0.6f), Px(2));
            if (p.HitAgo < 0.8f && !p.Dead) draw.AddCircle(at, icon * (0.7f + p.HitAgo * 0.5f), Color(Red, 1 - p.HitAgo / 0.8f), 24, Px(3));
            if (JobIcons.TryGetValue(p.Player.Job, out var id))
                draw.AddImage(Plugin.Textures.GetFromGameIcon(new GameIconLookup(id)).GetWrapOrEmpty().Handle, at - new Vector2(icon / 2), at + new Vector2(icon / 2),
                    Vector2.Zero, Vector2.One, Color(White, p.Dead ? 0.3f : 1));
            if (me) draw.AddCircle(at, icon * 0.62f, Color(Blue), 24, Px(2));
            if (p.Dead)
            {
                var arm = icon * 0.4f;
                draw.AddLine(at - new Vector2(arm), at + new Vector2(arm), Color(Red), Px(3));
                draw.AddLine(at + new Vector2(-arm, arm), at + new Vector2(arm, -arm), Color(Red), Px(3));
            }
            else if (p.Hp is { } hp)
            {
                var (from, width) = (at + new Vector2(-icon / 2, icon * 0.6f), icon);
                draw.AddRectFilled(from, from + new Vector2(width, Px(4)), Color(Dark));
                draw.AddRectFilled(from, from + new Vector2(width * hp, Px(4)), Color(hp > 0.5f ? Green : hp > 0.2f ? Orange : Red));
            }
            var name = me ? "You" : p.Player.Name.Split(' ')[0];
            draw.AddText(at + new Vector2(-ImGui.CalcTextSize(name).X / 2, icon * 0.6f + Px(5)), Color(p.Dead ? Grey : me ? Blue : White), name);
        }
        draw.PopClipRect();
    }
}
