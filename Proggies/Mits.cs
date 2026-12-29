namespace Proggies;

/// <summary>A raidwide mitigation. Cut is the percentage against magic; 0 for shields, whose size varies.</summary>
public sealed record PartyMit(uint Action, string Name, string[] Jobs, int Level, double Recast, int Cut, string Status, bool OnBoss = false, string Needs = "");

/// <summary>What was up when somebody died, and what the party still had.</summary>
public sealed record MitReport(double T, string Who, string Hit, List<string> OnPlayer, List<string> OnBoss, List<string> Ready, string Verdict, bool Hopeless);

/// <summary>Cooldowns, levels and strengths from the game's own data. Knows nothing about the running game.</summary>
public static class Mits
{
    private static readonly string[] Tanks = ["PLD", "WAR", "DRK", "GNB"], Melee = ["MNK", "DRG", "NIN", "SAM", "RPR", "VPR"], Casters = ["BLM", "SMN", "RDM", "PCT"];

    public static readonly PartyMit[] Party =
    [
        new(7535, "Reprisal", Tanks, 22, 60, 10, "Reprisal", true),
        new(7549, "Feint", Melee, 22, 90, 5, "Feint", true),
        new(7560, "Addle", Casters, 8, 90, 10, "Addle", true),
        new(2887, "Dismantle", ["MCH"], 62, 120, 10, "Dismantled", true),
        new(3540, "Divine Veil", ["PLD"], 56, 90, 0, "Divine Veil"),
        new(7385, "Passage of Arms", ["PLD"], 70, 120, 15, "Passage of Arms", Needs: "standing still"),
        new(7388, "Shake It Off", ["WAR"], 68, 90, 0, "Shake It Off"),
        new(16471, "Dark Missionary", ["DRK"], 66, 90, 10, "Dark Missionary"),
        new(16160, "Heart of Light", ["GNB"], 64, 90, 10, "Heart of Light"),
        new(7405, "Troubadour", ["BRD"], 62, 120, 10, "Troubadour"),
        new(16889, "Tactician", ["MCH"], 56, 120, 10, "Tactician"),
        new(16012, "Shield Samba", ["DNC"], 56, 120, 10, "Shield Samba"),
        new(25857, "Magick Barrier", ["RDM"], 86, 120, 10, "Magick Barrier"),
        new(16536, "Temperance", ["WHM"], 80, 120, 10, "Temperance"),
        new(188, "Sacred Soil", ["SCH"], 50, 30, 10, "Sacred Soil", Needs: "Aetherflow"),
        new(16538, "Fey Illumination", ["SCH"], 40, 120, 5, "Fey Illumination"),
        new(25868, "Expedient", ["SCH"], 90, 120, 10, "Desperate Measures"),
        new(3613, "Collective Unconscious", ["AST"], 58, 60, 10, "Collective Unconscious"),
        new(16559, "Neutral Sect", ["AST"], 80, 120, 0, "Neutral Sect"),
        new(24298, "Kerachole", ["SGE"], 50, 30, 10, "Kerachole", Needs: "Addersgall"),
        new(24310, "Holos", ["SGE"], 76, 120, 10, "Holos"),
        new(24311, "Panhaima", ["SGE"], 80, 120, 0, "Panhaima"),
    ];

    private static readonly string[] Shared = ["Troubadour", "Tactician", "Shield Samba"]; // these three do not stack
    private static readonly HashSet<uint> Actions = [.. Party.Select(m => m.Action)];

    private static readonly HashSet<string> Shown =
    [
        .. Party.Where(m => !m.OnBoss).Select(m => m.Status),
        "Seraphic Veil", "Seraphic Illumination", "Tempera Grassa", "Holosakos", "Panhaimatinon", "Galvanize", "Catalyze", "Eukrasian Prognosis", "Eukrasian Diagnosis", "Differential Diagnosis",
        "Rampart", "Sentinel", "Guardian", "Vengeance", "Damnation", "Shadow Wall", "Shadowed Vigil", "Nebula", "Great Nebula", "Bulwark", "Holy Sheltron", "Knight's Resolve", "Bloodwhetting", "Stem the Flow", "Stem the Tide",
        "Blackest Night", "Heart of Corundum", "Clarity of Corundum", "Camouflage", "Dark Mind", "Oblation", "Thrill of Battle", "Riddle of Earth", "Radiant Aegis", "Manaward", "Shade Shift", "Crest of Time Borrowed",
        "Third Eye", "Tengentsu", "Aquaveil", "Divine Benison", "Exaltation", "Intersection", "Taurochole", "Haima", "Haimatinon", "Protraction", "Intervention", "Nascent Glint",
        "Hallowed Ground", "Holmgang", "Superbolide", "Living Dead", "Walking Dead",
    ];
    private static readonly HashSet<string> ShownOnBoss = [.. Party.Where(m => m.OnBoss).Select(m => m.Status)];

    public static bool IsPartyMit(uint action) => Actions.Contains(action);
    public static bool Shows(string status, bool boss) => (boss ? ShownOnBoss : Shown).Contains(status);

    /// <summary>Everyone's raidwide mits that were off cooldown and not already up.</summary>
    public static List<(PartyMit Mit, List<uint> Who)> Ready(Pull pull, double t, Func<uint, bool> alive, IEnumerable<string> up)
    {
        var active = up.ToHashSet();
        var ready = new List<(PartyMit, List<uint>)>();
        foreach (var mit in Party)
        {
            if (mit.Level > pull.Level || active.Contains(mit.Status) || Shared.Contains(mit.Name) && Shared.Any(active.Contains)) continue;
            var recast = Shared.Contains(mit.Name) && pull.Level >= 88 ? 90 : mit.Recast; // trait
            var who = pull.Players.Where(p => mit.Jobs.Contains(p.Job) && alive(p.Id) && !pull.Uses.Any(u => u.Who == p.Id && u.Action == mit.Action && u.T <= t && t - u.T < recast)).Select(p => p.Id).ToList();
            if (who.Count > 0) ready.Add((mit, who));
        }
        return ready;
    }
}
