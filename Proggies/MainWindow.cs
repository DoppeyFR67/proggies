using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using ClassJob = Lumina.Excel.Sheets.ClassJob;

namespace Proggies;

/// <summary>The /proggies window: last wipe on top, then scoreboard, spots, recent pulls and settings.</summary>
public sealed partial class MainWindow : Window, IDisposable
{
    private static readonly string[] Orders = ["MTRH", "TMRH", "HTMR", "THMR"];
    private static readonly (string Name, float Scale)[] TextSizes = [("Small", 0.85f), ("Normal", 1f), ("Big", 1.25f), ("Huge", 1.5f)];

    private static readonly Vector4
        Red = Rgb(0xFF6B6B), Orange = Rgb(0xFFB347), Green = Rgb(0x6BD98A), Blue = Rgb(0x6FA8FF), White = Rgb(0xF2F2F5), Grey = Rgb(0xA3A7B5),
        Back = Rgb(0x16181F), CardBack = Rgb(0x232631), PillBack = Rgb(0x363A49), Track = Rgb(0x15171D), Dark = Rgb(0x16181F), Accent = Rgb(0x5B6EE1);

    /// <summary>The game's framed job icons start at 62100, in the order of the job list.</summary>
    private static readonly Dictionary<string, uint> JobIcons = Plugin.Data.GetExcelSheet<ClassJob>().Where(j => j.RowId > 0)
        .Select(j => (Job: j.Abbreviation.ExtractText(), Icon: 62100 + j.RowId)).Where(j => j.Job != "").DistinctBy(j => j.Job).ToDictionary(j => j.Job, j => j.Icon);

    private IFontHandle text = null!, title = null!;
    private bool ever;
    private uint dragged;

    private readonly Stage stage;

    public MainWindow(Stage stage) : base("Proggies###proggies", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        Size = new(720, 680);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new(420, 340), MaximumSize = new(float.MaxValue) };
        MakeFonts();
        this.stage = stage;
        stage.Time = () => IsOpen && replay != null && staged ? (clock, playing ? speed : 0) : null;
    }

    public void Dispose()
    {
        text.Dispose();
        title.Dispose();
    }

    /// <summary>Real fonts instead of scaled text, which would look blurry.</summary>
    private void MakeFonts()
    {
        var size = 19f * Plugin.Config.TextSize;
        var atlas = Plugin.PluginInterface.UiBuilder.FontAtlas;
        text = atlas.NewDelegateFontHandle(e => e.OnPreBuild(t => t.AddDalamudDefaultFont(size)));
        title = atlas.NewDelegateFontHandle(e => e.OnPreBuild(t => t.AddDalamudDefaultFont(size * 1.35f)));
    }

    private static float Px(float size) => size * ImGuiHelpers.GlobalScale * Math.Max(1f, Plugin.Config.TextSize);

    public override void PreDraw()
    {
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Back);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(Px(14), Px(12)));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, Px(8));
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar(2);
        ImGui.PopStyleColor();
    }

    public override void Draw()
    {
        using var font = text.Push();
        using var vars = ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(Px(12), Px(6))).Push(ImGuiStyleVar.FrameRounding, Px(6)).Push(ImGuiStyleVar.TabRounding, Px(6))
            .Push(ImGuiStyleVar.ItemSpacing, new Vector2(Px(8), Px(7))).Push(ImGuiStyleVar.ScrollbarRounding, Px(6)).Push(ImGuiStyleVar.PopupRounding, Px(6));
        using var colors = ImRaii.PushColor(ImGuiCol.Text, White).Push(ImGuiCol.Tab, CardBack).Push(ImGuiCol.TabHovered, Accent).Push(ImGuiCol.TabActive, Accent)
            .Push(ImGuiCol.FrameBg, PillBack).Push(ImGuiCol.FrameBgHovered, Accent).Push(ImGuiCol.Button, PillBack).Push(ImGuiCol.ButtonHovered, Accent)
            .Push(ImGuiCol.HeaderHovered, Accent).Push(ImGuiCol.PopupBg, CardBack).Push(ImGuiCol.CheckMark, Green);

        if (!Plugin.Recording) Card(Red, () => ImGui.TextWrapped("Recording is off, the plugin needs an update."));
        if (replay != null) { DrawReplay(); return; }
        if (PullRecorder.Recent.Count > 0) Verdict(PullRecorder.Recent[0], true);

        using var tabs = ImRaii.TabBar("tabs");
        if (!tabs) return;
        Tab("Fails", DrawFails);
        Tab("Spots", DrawSpots);
        Tab("Pulls", DrawPulls);
        Tab("Settings", DrawSettings);
    }

    private static void Tab(string name, Action draw)
    {
        using var tab = ImRaii.TabItem(name);
        if (!tab) return;
        ImGui.Spacing();
        using var scroll = ImRaii.Child(name, Vector2.Zero); // each tab scrolls on its own, the last wipe stays in view
        if (scroll) draw();
    }

    private void DrawFails()
    {
        if (Choice("Tonight", !ever)) ever = false;
        ImGui.SameLine();
        if (Choice("All time", ever)) ever = true;
        var board = ever ? Plugin.Config.FailsEver : Plugin.Config.FailsTonight;
        ImGui.SameLine(0, Px(14));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Grey, board.Pulls == 1 ? "1 pull" : $"{board.Pulls} pulls");
        ImGui.Spacing();

        var rows = board.Rows();
        if (rows.Count == 0) { ImGui.TextColored(Grey, "No mistakes yet."); return; }
        var me = Plugin.Objects.LocalPlayer?.Name.TextValue;
        var most = rows[0].Total;
        foreach (var (name, total, kinds) in rows)
        {
            var share = (float)total / most;
            var color = share > 0.66f ? Red : share > 0.33f ? Orange : Green;
            Card(color, () =>
            {
                var (left, width) = (ImGui.GetCursorPosX(), Inner());
                using (title.Push()) ImGui.TextColored(name == me ? Blue : White, name == me ? "You" : name.Split(' ')[0]);
                var count = total == 1 ? "1 mistake" : $"{total} mistakes";
                ImGui.SameLine();
                ImGui.SetCursorPosX(left + width - Pills.Width(count)); // SameLine(x) would add the card's indent twice
                new Pills(width).Add(count, color, Dark);
                Bar(share, width, color);
                var pills = new Pills(width);
                foreach (var (label, times) in kinds)
                    if (times > 1) pills.Add($"{times}x {label}", Orange, Dark);
                    else pills.Add(label, PillBack, White);
            });
        }
    }

    /// <summary>Eight slots to drag players between. Whoever was not placed by hand fills the rest by job.</summary>
    private void DrawSpots()
    {
        var party = Plugin.Party();
        var assigned = PullAnalyzer.Assign(party, Plugin.Config.SpotsFor(party));
        Wrapped("Drag someone onto their spot, the rest fills in by itself.", Grey);
        ImGui.Spacing();

        var gap = ImGui.GetStyle().ItemSpacing.X;
        var wide = ImGui.GetContentRegionAvail().X >= Px(440);
        var columns = wide ? 4 : 2;
        string[] slots = wide ? ["MT", "M1", "R1", "H1", "OT", "M2", "R2", "H2"] : ["MT", "OT", "M1", "M2", "R1", "R2", "H1", "H2"];
        var size = new Vector2((ImGui.GetContentRegionAvail().X - gap * (columns - 1)) / columns, Px(46) + ImGui.GetTextLineHeight() * 3 + Px(22));
        for (var i = 0; i < slots.Length; i++)
        {
            if (i % columns != 0) ImGui.SameLine(0, gap);
            Slot(slots[i], assigned, party, size);
        }

        ImGui.Spacing();
        if (ImGui.Button("Reset to auto"))
        {
            foreach (var p in party) Plugin.Config.SetSpot(p, null, party);
            PullRecorder.Refresh();
        }
        if (assigned.Any(a => a.Guessed)) Wrapped("Slots marked \"guess\" may be wrong. Drag to fix them, or click to confirm.", Orange);
        Wrapped("Right-click a slot to set it back to auto.", Grey);
    }

    private void Slot(string spot, List<(RaidPlayer Player, string Spot, bool Guessed)> assigned, List<RaidPlayer> party, Vector2 size)
    {
        var (player, _, guessed) = assigned.FirstOrDefault(a => a.Spot == spot);
        var set = player != null && Plugin.Config.SpotsFor([player]).ContainsKey(player.Name);
        var color = spot is "MT" or "OT" ? Blue : spot is "H1" or "H2" ? Green : Red;
        var at = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton($"slot{spot}", size);
        var hovered = ImGui.IsItemHovered();

        if (player != null)
        {
            if (clicked && !set) Place(player, spot, assigned, party);
            if (set && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { Plugin.Config.SetSpot(player, null, party); PullRecorder.Refresh(); }
            using var source = ImRaii.DragDropSource();
            if (source)
            {
                ImGui.SetDragDropPayload("proggies spot", [1], ImGuiCond.None); // who it is stays in this field
                dragged = player.Id;
                Icon(player.Job, ImGui.GetCursorScreenPos(), Px(46), ImGui.GetWindowDrawList());
                ImGui.Dummy(new(Px(46)));
                ImGui.Text(player.Name.Split(' ')[0]);
            }
        }
        var over = false;
        using (var target = ImRaii.DragDropTarget())
            if (target)
            {
                over = true;
                if (!ImGui.AcceptDragDropPayload("proggies spot", ImGuiDragDropFlags.AcceptNoDrawDefaultRect).IsNull && party.FirstOrDefault(p => p.Id == dragged) is { } dropped) Place(dropped, spot, assigned, party);
            }

        var (draw, end) = (ImGui.GetWindowDrawList(), at + size);
        draw.AddRectFilled(at, end, ImGui.GetColorU32(over ? Accent : hovered ? PillBack : CardBack), Px(8));
        draw.PushClipRect(at, end, true);
        var line = ImGui.GetTextLineHeight();
        draw.AddText(at + new Vector2(Px(10), Px(6)), ImGui.GetColorU32(color), spot);
        var state = player == null ? "" : guessed ? "guess" : set ? "set" : "auto";
        draw.AddText(new(end.X - Px(10) - ImGui.CalcTextSize(state).X, at.Y + Px(6)), ImGui.GetColorU32(guessed ? Orange : Grey), state);
        if (player != null)
        {
            Icon(player.Job, new(at.X + (size.X - Px(46)) / 2, at.Y + Px(10) + line), Px(46), draw);
            Centered(draw, player.Name.Split(' ')[0], at, size.X, at.Y + Px(14) + line + Px(46), White);
            Centered(draw, player.Job, at, size.X, at.Y + Px(14) + line * 2 + Px(46), Grey);
        }
        else Centered(draw, "empty", at, size.X, at.Y + size.Y / 2, Grey);
        draw.PopClipRect();
    }

    private static void Place(RaidPlayer player, string spot, List<(RaidPlayer Player, string Spot, bool Guessed)> assigned, List<RaidPlayer> party)
    {
        Plugin.Config.Move(player, spot, assigned, party);
        PullRecorder.Refresh();
    }

    private static void Centered(ImDrawListPtr draw, string words, Vector2 at, float width, float y, Vector4 color) =>
        draw.AddText(new(at.X + Math.Max(Px(4), (width - ImGui.CalcTextSize(words).X) / 2), y), ImGui.GetColorU32(color), words);

    private static void Icon(string job, Vector2 at, float size, ImDrawListPtr draw)
    {
        if (!JobIcons.TryGetValue(job, out var icon)) return;
        draw.AddImage(Plugin.Textures.GetFromGameIcon(new GameIconLookup(icon)).GetWrapOrEmpty().Handle, at, at + new Vector2(size));
    }

    private void DrawPulls()
    {
        if (PullRecorder.Recent.Count == 0) { ImGui.TextColored(Grey, "No pulls yet."); return; }
        foreach (var pull in PullRecorder.Recent) Verdict(pull, false);
    }

    private void DrawSettings()
    {
        var config = Plugin.Config;
        var explain = config.Explain;
        if (ImGui.Checkbox("Explain wipes in chat (only you see it)", ref explain)) { config.Explain = explain; config.Save(); }
        ImGui.Spacing();

        var full = config.FullReplay;
        if (ImGui.Checkbox("Full replay with real characters (new, can crash the game, try it outside of raids first)", ref full)) { config.FullReplay = full; config.Save(); }
        ImGui.Spacing();

        ImGui.TextColored(Grey, "Text size");
        foreach (var (name, scale) in TextSizes)
        {
            if (Choice(name, Math.Abs(config.TextSize - scale) < 0.01f) && Math.Abs(config.TextSize - scale) > 0.01f)
            {
                config.TextSize = scale;
                config.Save();
                Plugin.Framework.RunOnTick(() => { Dispose(); MakeFonts(); }); // not while the fonts are in use
            }
            ImGui.SameLine();
        }
        ImGui.NewLine();
        ImGui.Spacing();

        ImGui.TextColored(Grey, "Priority (M melee, T tank, R ranged, H healer)");
        if (Order("Looper", config.LoopOrder) is { } loop) { config.LoopOrder = loop; config.Save(); PullRecorder.Refresh(); }
        if (Order("Panto swaps", config.PantoOrder) is { } panto) { config.PantoOrder = panto; config.Save(); PullRecorder.Refresh(); }
    }

    private static string? Order(string label, string current)
    {
        string? picked = null;
        ImGui.SetNextItemWidth(Px(130));
        using var combo = ImRaii.Combo(label, current);
        if (!combo) return null;
        foreach (var o in Orders.Append(current).Distinct())
            if (ImGui.Selectable(o, o == current)) picked = o;
        return picked;
    }

    /// <summary>One pull: where it went wrong, what happened, and what it means for you.</summary>
    private void Verdict((string Time, string Headline, string Advice, bool Mine, MitReport? Mits, Pull Pull) pull, bool large)
    {
        var (time, headline, advice, mine, mits, recorded) = pull;
        var cut = headline.IndexOf(" | ", StringComparison.Ordinal);
        Card(mine ? Orange : Green, () =>
        {
            var pills = new Pills(Inner());
            if (large) pills.Add("Last pull", PillBack, Grey);
            pills.Add(time, PillBack, Grey);
            if (cut > 0) pills.Add(headline[..cut], Red, Dark);
            using (large ? title.Push() : null) Wrapped(cut > 0 ? headline[(cut + 3)..] : headline, White);
            Wrapped(advice, mine ? Orange : Green);
            if (Replay.Playable(recorded) && ImGui.Button($"Watch replay##{recorded.Start.Ticks}{large}")) Watch(recorded);
            if (mits == null) return;
            ImGui.Spacing();
            Wrapped($"{mits.Who} died to {mits.Hit}", Grey);
            MitRow("On them", mits.OnPlayer);
            MitRow("On boss", mits.OnBoss);
            MitRow("Still ready", mits.Ready);
            if (mits.Verdict != "") Wrapped(mits.Verdict, mits.Hopeless ? Grey : Orange);
        });
    }

    private static void MitRow(string label, List<string> names) => Wrapped($"{label}: {(names.Count == 0 ? "nothing" : string.Join(", ", names))}", names.Count == 0 ? Grey : White);

    private static void Wrapped(string words, Vector4 color)
    {
        using var c = ImRaii.PushColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(words);
    }

    private static bool Choice(string label, bool active)
    {
        using var color = ImRaii.PushColor(ImGuiCol.Button, active ? Accent : PillBack);
        return ImGui.Button(label);
    }

    private static float Inner() => ImGui.GetContentRegionAvail().X - Px(14);

    /// <summary>A rounded box with a colored edge around whatever is drawn. The box goes behind once its height is known.</summary>
    private static void Card(Vector4 edge, Action content)
    {
        var draw = ImGui.GetWindowDrawList();
        var (at, width, pad) = (ImGui.GetCursorScreenPos(), ImGui.GetContentRegionAvail().X, Px(14));
        draw.ChannelsSplit(2);
        try
        {
            draw.ChannelsSetCurrent(1);
            ImGui.SetCursorScreenPos(at + new Vector2(pad + Px(4), Px(10)));
            using (ImRaii.Group())
            using (ImRaii.TextWrapPos(ImGui.GetCursorPosX() + Inner()))
                content();
            var end = new Vector2(at.X + width, ImGui.GetItemRectMax().Y + Px(10));
            draw.ChannelsSetCurrent(0);
            draw.AddRectFilled(at, end, ImGui.GetColorU32(edge), Px(8));
            draw.AddRectFilled(at + new Vector2(Px(5), 0), end, ImGui.GetColorU32(CardBack), Px(8));
            ImGui.SetCursorScreenPos(new(at.X, end.Y));
            ImGui.Dummy(new(width, Px(2)));
        }
        finally { draw.ChannelsMerge(); }
    }

    private static void Bar(float share, float width, Vector4 color)
    {
        var (draw, at, height) = (ImGui.GetWindowDrawList(), ImGui.GetCursorScreenPos(), Px(8));
        draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(Track), height / 2);
        draw.AddRectFilled(at, at + new Vector2(Math.Max(height, width * share), height), ImGui.GetColorU32(color), height / 2);
        ImGui.Dummy(new(width, height));
    }

    private static Vector4 Rgb(uint hex, float alpha = 1f) => new((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, alpha);

    /// <summary>Small rounded labels that wrap onto the next line.</summary>
    private sealed class Pills(float width)
    {
        private readonly float right = ImGui.GetCursorScreenPos().X + width;
        private bool any;

        public static float Width(string label) => ImGui.CalcTextSize(label).X + Px(9) * 2;

        public void Add(string label, Vector4 back, Vector4 front)
        {
            var pad = new Vector2(Px(9), Px(3));
            var size = ImGui.CalcTextSize(label) + pad * 2;
            if (any && ImGui.GetItemRectMax().X + Px(6) + size.X <= right) ImGui.SameLine(0, Px(6));
            any = true;
            var (draw, at) = (ImGui.GetWindowDrawList(), ImGui.GetCursorScreenPos());
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(back), size.Y / 2);
            draw.AddText(at + pad, ImGui.GetColorU32(front), label);
            ImGui.Dummy(size);
        }
    }
}
