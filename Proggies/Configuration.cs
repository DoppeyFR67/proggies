using Dalamud.Configuration;

namespace Proggies;

/// <summary>A spot someone was given, and the job they had then. It holds for that job and for any job that usually plays the spot.</summary>
public sealed class SavedSpot
{
    public string Spot { get; set; } = "";
    public string Job { get; set; } = "";
}

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>Print two lines after a wipe. Only this player sees them.</summary>
    public bool Explain { get; set; } = true;

    /// <summary>Who takes the first spot in Program Loop, and who swaps groups in Pantokrator.</summary>
    public string LoopOrder { get; set; } = "MTRH";
    public string PantoOrder { get; set; } = "TMRH";

    /// <summary>Allow the replay with real characters in the game world.</summary>
    public bool FullReplay { get; set; }

    /// <summary>Lights and sky of the arena in the full replay. Switched off by itself when the game ended while they were being tried.</summary>
    public bool ArenaLight { get; set; } = true;
    public bool TryingLight { get; set; }

    /// <summary>Record with fewer than four players too, for testing.</summary>
    public bool RecordSolo { get; set; }

    /// <summary>Drawings in the replays: the exact areas of attacks, and where everybody stood when they counted.</summary>
    public bool Hitboxes { get; set; } = true;
    public bool Snapshots { get; set; } = true;

    /// <summary>Text size in the window, 1 is normal.</summary>
    public float TextSize { get; set; } = 1f;

    public Dictionary<string, SavedSpot> Spots { get; set; } = [];
    public FailBoard FailsTonight { get; set; } = new();
    public FailBoard FailsEver { get; set; } = new();
    public DateTime LastPull { get; set; }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);

    /// <summary>The saved spots that apply to these players right now.</summary>
    public Dictionary<string, string> SpotsFor(IEnumerable<RaidPlayer> players)
    {
        var spots = new Dictionary<string, string>();
        foreach (var p in players)
            if (Spots.TryGetValue(p.Name, out var s) && (s.Job == p.Job || PullAnalyzer.Fits(p.Job, s.Spot))) spots[p.Name] = s.Spot;
        return spots;
    }

    /// <summary>Gives a player a spot, or none for automatic. Whoever in this party had it before loses it.</summary>
    public void SetSpot(RaidPlayer player, string? spot, IEnumerable<RaidPlayer> party)
    {
        foreach (var p in party.Where(p => p.Name != player.Name && Spots.GetValueOrDefault(p.Name)?.Spot == spot)) Spots.Remove(p.Name);
        if (spot == null) Spots.Remove(player.Name);
        else Spots[player.Name] = new() { Spot = spot, Job = player.Job };
        Save();
    }

    /// <summary>Puts a player on a spot. Someone placed there by hand takes the old spot in return; anyone else goes back to automatic.</summary>
    public void Move(RaidPlayer player, string spot, List<(RaidPlayer Player, string Spot, bool Guessed)> assigned, List<RaidPlayer> party)
    {
        var from = assigned.FirstOrDefault(a => a.Player.Id == player.Id).Spot;
        var other = assigned.FirstOrDefault(a => a.Spot == spot).Player;
        var swap = other != null && other.Id != player.Id && from != null && SpotsFor([other]).ContainsKey(other.Name);
        SetSpot(player, spot, party);
        if (swap) SetSpot(other!, from, party);
    }
}
