namespace Proggies;

/// <summary>Counts mistakes: player name, then kind of mistake, then how often.</summary>
public sealed class FailBoard
{
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["tower-number"] = "tower out of turn", ["tower-stolen"] = "took partner's tower", ["tower-missed"] = "missed tower", ["tower-shared"] = "wrong tower",
        ["tether-grabbed"] = "grabbed someone's tether", ["tether-missed"] = "didn't take tether", ["tether-side"] = "tether on wrong side", ["tether-close"] = "tethers too close",
        ["tether-short"] = "tether not far enough out", ["tether-near"] = "stood near a tether", ["flame"] = "Flame Thrower", ["puddle"] = "puddle", ["puddle-front"] = "puddle in front of group", ["invuln"] = "invuln timing", ["wall"] = "ran into the wall", ["line-missile"] = "missile in laser lane",
        ["missile-stood"] = "stood in a missile", ["missile-group"] = "missile into the group", ["line-missing"] = "missing from stack", ["line-side"] = "stacked with wrong group",
        ["swap-missed"] = "didn't swap groups", ["cone"] = "tank cone", ["cone-bait"] = "pulled a tank cone", ["cone-tank"] = "tank too close for the cones", ["laser"] = "lasers too close", ["laser-spot"] = "off the laser spot",
    };

    public int Pulls { get; set; }
    public Dictionary<string, Dictionary<string, int>> Counts { get; set; } = [];

    public static string Label(string kind) => new[] { Labels, PullAnalyzer.Phase2Labels, PullAnalyzer.Phase3Labels, PullAnalyzer.Phase4Labels, PullAnalyzer.Phase5Labels, PullAnalyzer.Phase6Labels }
        .Select(l => l.GetValueOrDefault(kind)).FirstOrDefault(l => l != null) ?? kind;

    public void Add(IEnumerable<Fault> faults)
    {
        Pulls++;
        foreach (var f in faults)
        {
            if (!Counts.TryGetValue(f.Name, out var kinds)) Counts[f.Name] = kinds = [];
            kinds[f.Kind] = kinds.GetValueOrDefault(f.Kind) + 1;
        }
    }

    public int Times(string name, string kind) => Counts.GetValueOrDefault(name)?.GetValueOrDefault(kind) ?? 0;

    /// <summary>Most mistakes first, each with the most repeated kind first.</summary>
    public List<(string Name, int Total, List<(string Label, int Times)> Kinds)> Rows() => Counts
        .Select(p => (p.Key, p.Value.Values.Sum(), p.Value.OrderByDescending(k => k.Value).ThenBy(k => k.Key).Select(k => (Label(k.Key), k.Value)).ToList()))
        .OrderByDescending(r => r.Item2).ThenBy(r => r.Key).ToList();

    /// <summary>"3x tonight" for one player, "Max 3x, Mia 2x tonight" for several; empty when nobody repeated it.</summary>
    public string Repeats(string kind, IReadOnlyList<string> names)
    {
        var again = names.Select(n => (Name: n, Times: Times(n, kind))).Where(x => x.Times > 1).ToList();
        if (again.Count == 0) return "";
        return names.Count == 1 ? $" ({again[0].Times}x tonight)" : $" ({string.Join(", ", again.Select(a => $"{a.Name.Split(' ')[0]} {a.Times}x"))} tonight)";
    }
}
