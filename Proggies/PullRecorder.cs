using System.Numerics;
using System.Runtime.CompilerServices;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using Lumina.Excel.Sheets;

namespace Proggies;

/// <summary>Watches pulls inside duties and explains wipes. Only reads; the report is printed locally and never sent.</summary>
public sealed unsafe class PullRecorder : IDisposable
{
    private const int KeepPulls = 20, KeepFiles = 200, KeepScenes = 60, MaxEffects = 6000, MaxTracks = 6000, MaxTargets = 32, MaxActs = 12000, MaxFine = 12000;
    private const int FirstLocalObject = 200; // from here on the object table holds things only this client knows, like the copies of a replay
    private const float Interval = 0.1f, EndAfter = 2f, TrackEvery = 0.25f, FineEvery = 0.1f, CheckSeconds = 12;
    private static readonly Dictionary<uint, int> InLine = new() { [3004] = 1, [3005] = 2, [3006] = 3, [3451] = 4 };

    private const uint MidGlitch = 3427, FarGlitch = 3428;

    internal static readonly List<Pull> Pulls = [];

    /// <summary>What the window shows, newest first.</summary>
    internal static List<(string Time, string Headline, string Advice, bool Mine, MitReport? Mits, Pull Pull)> Recent { get; private set; } = [];

    private readonly Hook<ActionEffectHandler.Delegates.Receive> hook;
    private readonly Dictionary<uint, bool> alive = [];
    private readonly Dictionary<uint, (uint Action, double Since)> casting = [];
    private HashSet<uint> numbered = [];
    private Dictionary<(uint Who, uint Id), (float Left, int Stacks)> debuffs = [];
    private Pull? pull;
    private SceneRecorder? scene;
    private DateTime lastPoll, lastActive;
    private readonly List<(DateTime At, uint Who, uint Action)> uses = [];

    public PullRecorder()
    {
        LoadPulls();
        hook = Plugin.Interop.HookFromAddress<ActionEffectHandler.Delegates.Receive>((nint)ActionEffectHandler.MemberFunctionPointers.Receive, OnEffect);
        hook.Enable();
        Plugin.Framework.Update += OnUpdate;
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnUpdate;
        hook.Dispose();
    }

    private static IEnumerable<IPlayerCharacter> Party() => Plugin.Objects.OfType<IPlayerCharacter>().Where(p => p.ObjectIndex < FirstLocalObject).Take(8);

    private double Now => (DateTime.UtcNow - pull!.Start.ToUniversalTime()).TotalSeconds;

    private void OnUpdate(IFramework _)
    {
        var now = DateTime.UtcNow;
        try { Film(); FilmCheck(); }
        catch (Exception e) { Plugin.Log.Error(e, "scene recorder"); scene = null; check = null; }
        if ((now - lastPoll).TotalSeconds < Interval) return;
        lastPoll = now;
        try { Poll(now); }
        catch (Exception e) { Plugin.Log.Error(e, "pull recorder"); pull = null; }
    }

    /// <summary>Films a few seconds of wherever the player is, to see that recording works and what it costs. The result is in the log.</summary>
    internal static void StartCheck() => check = (new PullScene { Game = GameVersion }, DateTime.UtcNow);
    private static (PullScene Scene, DateTime Since)? check;
    private static SceneRecorder? checker;

    private static void FilmCheck()
    {
        if (check is not { } now) return;
        checker ??= new(now.Scene);
        var t = (DateTime.UtcNow - now.Since).TotalSeconds;
        checker.Look(t, Party().Cast<IBattleChara>().Concat(Actors()).ToList());
        if (t < CheckSeconds) return;
        Plugin.Log.Information("check: {Summary}", checker.Summary);
        (check, checker) = (null, null);
        var file = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "check.scene.gz");
        Task.Run(() => { try { now.Scene.Write(file); } catch (Exception e) { Plugin.Log.Error(e, "check"); } });
    }

    /// <summary>Every frame while a pull runs, because many effects last only a moment.</summary>
    private void Film()
    {
        if (scene == null || pull?.Scene is not { } film) return;
        var party = Party().ToList();
        scene.Look(Now, party.Cast<IBattleChara>().Concat(Actors()).ToList());
        if (film.Track.Count < MaxFine && (film.Track.Count == 0 || Now - film.Track[^1].T >= FineEvery)) film.Track.Add(Snapshot(party));
    }

    internal static string GameVersion => Plugin.Data.GameData.Repositories.TryGetValue("ffxiv", out var game) ? game.Version : "";

    /// <summary>Simulant loads the arena of a duty, but the game itself does not think you are in one.</summary>
    private static bool InSim => !Plugin.Condition[ConditionFlag.BoundByDuty] && !Plugin.Condition[ConditionFlag.BoundByDuty56]
        && Plugin.Data.GetExcelSheet<TerritoryType>().GetRowOrDefault(Plugin.ClientState.TerritoryType)?.ContentFinderCondition.RowId > 0;

    private void Poll(DateTime now)
    {
        var sim = InSim;
        if (!Plugin.Condition[ConditionFlag.BoundByDuty56] && !sim || Plugin.Objects.LocalPlayer is not { } me) { pull = null; return; }
        var party = Party().ToList();
        // The own combat flag drops on death, so ask everybody.
        if (party.Any(p => p.StatusFlags.HasFlag(StatusFlags.InCombat))) lastActive = now;
        var active = (now - lastActive).TotalSeconds < EndAfter;
        if (pull == null)
        {
            if (!active || party.Count < (Plugin.Config.RecordSolo ? 1 : 4)) return;
            pull = new Pull { Territory = Plugin.ClientState.TerritoryType, Me = me.EntityId, Level = me.Level, Height = me.Position.Y, Sim = sim };
            uses.RemoveAll(u => (now - u.At).TotalMinutes > 3); // longer than any cooldown
            foreach (var u in uses) pull.Uses.Add(new((u.At - now).TotalSeconds, u.Who, u.Action));
            alive.Clear();
            casting.Clear();
            if (Plugin.Config.FullReplay)
            {
                pull.Scene = new() { Game = GameVersion };
                scene = new(pull.Scene);
            }
            numbered = [];
            debuffs = [];
        }
        else if (!active) { Finish(); return; }

        if (pull.Track.Count < MaxTracks && (pull.Track.Count == 0 || Now - pull.Track[^1].T >= TrackEvery))
            pull.Track.Add(Snapshot(party));
        foreach (var who in party.Cast<IBattleChara>().Concat(Actors())) Watch(who);
        foreach (var helper in Plugin.Objects.OfType<IBattleNpc>().Where(b => b.ObjectIndex < FirstLocalObject && b.EntityId is not (0 or 0xE0000000) && b.IsCasting && b.OwnerId is 0 or 0xE0000000)) NoteCast(helper);
        var withNumber = new Dictionary<uint, int>();
        foreach (var p in party)
        {
            if (pull.Players.All(q => q.Id != p.EntityId)) pull.Players.Add(new(p.EntityId, p.Name.TextValue, p.ClassJob.Value.Abbreviation.ExtractText()));
            if (alive.GetValueOrDefault(p.EntityId, true) && p.IsDead) pull.Deaths.Add(new(Now, p.EntityId));
            if (!alive.GetValueOrDefault(p.EntityId, true) && !p.IsDead) pull.Raises.Add(new(Now, p.EntityId));
            alive[p.EntityId] = !p.IsDead;
            foreach (var s in p.StatusList)
            {
                if (InLine.TryGetValue(s.StatusId, out var n)) withNumber[p.EntityId] = n;
                if (s.StatusId is MidGlitch or FarGlitch) pull.FarGlitch ??= s.StatusId == FarGlitch; // the first one is P2, Sigma has it again
            }
        }
        NoteDebuffs(party);
        while (Plugin.Effects.Marks.TryDequeue(out var mark))
            if (mark.At > pull.Start.ToUniversalTime() && pull.Marks.Count < MaxActs && party.Any(p => p.EntityId == mark.Target)) pull.Marks.Add(new((mark.At - pull.Start.ToUniversalTime()).TotalSeconds, mark.Target, mark.Path));
        var fresh = withNumber.Where(x => !numbered.Contains(x.Key)).ToList();
        if (fresh.Count > 0)
        {
            if (pull.Numbers.Count == 0 || Now - pull.Numbers[^1].T > 3) pull.Numbers.Add(new(Now, []));
            foreach (var (id, n) in fresh) pull.Numbers[^1].Of[id] = n;
        }
        numbered = [.. withNumber.Keys];
    }

    /// <summary>All debuffs, and everything else an enemy put on somebody. Buffs players give each other are left out, there would be hundreds.</summary>
    private void NoteDebuffs(List<IPlayerCharacter> party)
    {
        var now = new Dictionary<(uint, uint), (float Left, int Stacks)>();
        foreach (var p in party)
            foreach (var s in p.StatusList)
            {
                // A debuff somebody passed on, like the rots of Hello World, can carry that player as its source.
                if (s.StatusId == 0 || party.Any(x => x.EntityId == s.SourceId) && s.GameData.ValueNullable?.StatusCategory != 2) continue;
                var key = (p.EntityId, (uint)s.StatusId);
                now[key] = (s.RemainingTime, s.Param);
                if (debuffs.TryGetValue(key, out var before) && before.Stacks == s.Param && s.RemainingTime <= before.Left + 1) continue;
                if (pull!.Statuses.Count < MaxActs) pull.Statuses.Add(new(Now, p.EntityId, s.StatusId, MathF.Round(s.RemainingTime, 1), s.Param));
            }
        foreach (var gone in debuffs.Keys.Where(k => !now.ContainsKey(k)))
            if (pull!.Statuses.Count < MaxActs) pull.Statuses.Add(new(Now, gone.Who, gone.Id, 0, 0, true));
        debuffs = now;
    }

    private PullTrack Snapshot(List<IPlayerCharacter> party)
    {
        var actors = Actors().ToList();
        var tethers = new List<PullTether>();
        // Clones nobody can target have tethers too.
        foreach (var who in party.Cast<IBattleChara>().Concat(actors))
            foreach (ref var t in ((Character*)who.Address)->Vfx.Tethers)
                if (t.Id != 0 && t.TargetId.ObjectId is not (0 or 0xE0000000)) tethers.Add(new(who.EntityId, t.TargetId.ObjectId, t.Id));
        return new(Now, party.ToDictionary(p => p.EntityId, p => new Vector2(MathF.Round(p.Position.X, 1), MathF.Round(p.Position.Z, 1))),
            party.ToDictionary(p => p.EntityId, Health), tethers.Count > 0 ? tethers : null,
            actors.ToDictionary(f => f.EntityId, f => new PullFoe(MathF.Round(f.Position.X, 1), MathF.Round(f.Position.Z, 1), MathF.Round(f.Rotation, 2), Health(f), !f.IsTargetable, MathF.Round(f.Position.Y, 1))),
            party.ToDictionary(p => p.EntityId, p => MathF.Round(p.Rotation, 2)),
            party.Any(p => Math.Abs(p.Position.Y - pull!.Height) > 0.05f) ? party.ToDictionary(p => p.EntityId, p => MathF.Round(p.Position.Y, 2)) : null);
    }

    private static byte Health(IBattleChara who) => (byte)(who.MaxHp == 0 ? 0 : Math.Ceiling(100.0 * who.CurrentHp / who.MaxHp));

    private static IEnumerable<IBattleNpc> Foes() => Plugin.Objects.OfType<IBattleNpc>().Where(b => b.ObjectIndex < FirstLocalObject && b.EntityId is not (0 or 0xE0000000) && b.IsTargetable && b.BattleNpcKind == Dalamud.Game.ClientState.Objects.Enums.BattleNpcSubKind.Combatant).DistinctBy(b => b.EntityId);

    /// <summary>Everything of the fight that is visible, also what nobody can target. Leaves out pets and the unseen helpers.</summary>
    private static IEnumerable<IBattleNpc> Actors() => Foes().Concat(Plugin.Objects.OfType<IBattleNpc>().Where(b => b.ObjectIndex < FirstLocalObject && b.EntityId is not (0 or 0xE0000000) && Visible(b))).DistinctBy(b => b.EntityId);

    private static bool Visible(IBattleNpc b)
    {
        var o = (GameObject*)b.Address;
        return o->BaseId is not (0 or Stage.HelperBase) && o->OwnerId is 0 or 0xE0000000 && o->RenderFlags == VisibilityFlags.None && o->DrawObject != null && o->DrawObject->IsVisible;
    }

    /// <summary>The enemy with the most HP.</summary>
    private static IBattleNpc? BossNow() => Foes().MaxBy(b => b.MaxHp);

    /// <summary>Notes how somebody looks when they first show up, and every cast they start.</summary>
    private void Watch(IBattleChara who)
    {
        var c = (Character*)who.Address;
        if (pull!.Looks.FindLast(l => l.Id == who.EntityId) is not { } before || before.Base != 0 && (before.Base != c->GameObject.BaseId || before.Model != (uint)c->ModelContainer.ModelCharaId)) pull.Looks.Add(LookOf(who));
        NoteCast(who);
    }

    private void NoteCast(IBattleChara who)
    {
        if (!who.IsCasting) return;
        var (now, since) = (who.CastActionId, Now - who.CurrentCastTime);
        // The same attack twice in a row is two casts, so the start decides.
        if (now != 0 && (!casting.TryGetValue(who.EntityId, out var last) || last.Action != now || since - last.Since > 0.5) && pull!.Casts.Count < MaxActs && ((Character*)who.Address)->GetCastInfo() is var info && info != null)
            pull.Casts.Add(new(since, who.EntityId, now, who.TotalCastTime, (uint)who.CastTargetObjectId,
                new(who.Position.X, who.Position.Z), info->Rotation, new(info->TargetLocation.X, info->TargetLocation.Z), who.HitboxRadius));
        casting[who.EntityId] = (now, since);
    }

    private PullLook LookOf(IBattleChara who)
    {
        var c = (Character*)who.Address;
        var name = who.Name.TextValue;
        if (who is not IPlayerCharacter) return new(who.EntityId, name, 0, null, null, null, 0, false, false, c->GameObject.BaseId, c->NameId, who.HitboxRadius, (uint)c->ModelContainer.ModelCharaId, Now);
        ref var d = ref c->DrawData;
        var body = new Span<byte>(Unsafe.AsPointer(ref d.CustomizeData), sizeof(CustomizeData)).ToArray();
        var gear = d.EquipmentModelIds.ToArray().Select(e => e.Value).ToArray();
        ulong[] weapons = [d.Weapon(DrawDataContainer.WeaponSlot.MainHand).ModelId.Value, d.Weapon(DrawDataContainer.WeaponSlot.OffHand).ModelId.Value];
        return new(who.EntityId, name, (byte)who.ClassJob.RowId, body, gear, weapons, d.GlassesIds[0], d.IsHatHidden, d.IsVisorToggled, 0, 0, who.HitboxRadius, 0, Now);
    }

    private void Finish()
    {
        var done = pull!;
        pull = null;
        if (scene != null) Plugin.Log.Information("scene: {Summary}", scene.Summary);
        scene = null;
        if (done.Effects.Count == 0) return; // combat flickered, for example right after a wipe
        if (done.Players.All(p => !alive.GetValueOrDefault(p.Id, true))) uses.Clear(); // a wipe resets cooldowns
        done.Length = (lastActive - done.Start.ToUniversalTime()).TotalSeconds;
        Pulls.Add(done);
        if (Pulls.Count > KeepPulls) Pulls.RemoveAt(0);
        SavePull(done);
        var report = Report(done);
        if (done.Territory == PullAnalyzer.OmegaProtocol && !done.Sim && done.Numbers.Count > 0) Count(report);
        Refresh();
        var over = done.Sim ? report.Cause != null : done.Deaths.Select(d => d.Id).Distinct().Count() >= done.Players.Count;
        if (!Plugin.Config.Explain || !over) return;
        const ushort red = 17, yellow = 25, green = 45; // rows of the game's UIColor sheet
        var again = !done.Sim && report.Cause is { Sure: not Sureness.Unsure } c
            ? Plugin.Config.FailsTonight.Repeats(c.Kind, c.Who.Select(w => done.Players.First(p => p.Id == w).Name).ToList()) : "";
        Plugin.Chat.Print(new SeStringBuilder().AddUiForeground(report.Headline + again, red).Build());
        Plugin.Chat.Print(new SeStringBuilder().AddUiForeground(report.Advice, report.MyFault ? yellow : green).Build());
        if (report.Mits.FirstOrDefault() is { Hopeless: false, Verdict: not "" } mits) Plugin.Chat.Print(new SeStringBuilder().AddUiForeground($"MITS: {mits.Verdict}", yellow).Build());
    }

    /// <summary>Adds a pull to the scoreboards. A break of six hours starts a new night.</summary>
    private static void Count(WipeReport report)
    {
        var config = Plugin.Config;
        if (DateTime.UtcNow - config.LastPull > TimeSpan.FromHours(6)) config.FailsTonight = new();
        config.LastPull = DateTime.UtcNow;
        config.FailsTonight.Add(report.Faults);
        config.FailsEver.Add(report.Faults);
        config.Save();
    }

    internal static WipeReport Report(Pull pull) => PullAnalyzer.Analyze(pull, "", Plugin.Config.SpotsFor(pull.Players), Plugin.Config.LoopOrder, Plugin.Config.PantoOrder);

    /// <summary>Works out the recent verdicts again, for example after a spot changed.</summary>
    internal static void Refresh() => Recent = Enumerable.Reverse(Pulls).Select(p => (p, r: Report(p)))
        .Select(x => (x.p.Start.ToString("HH:mm"), x.r.Headline, x.r.Advice, x.r.MyFault, x.r.Mits.FirstOrDefault(), x.p)).ToList();

    private static string Folder => Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "pulls");
    internal static string SceneOf(Pull pull) => Path.ChangeExtension(PathOf(pull), ".scene.gz");
    internal static string PathOf(Pull pull) => Path.Combine(Folder, pull.Start.ToString("yyyyMMdd-HHmmss") + ".json");

    private static void LoadPulls()
    {
        Pulls.Clear();
        Directory.CreateDirectory(Folder);
        foreach (var file in Directory.GetFiles(Folder, "*.json").Order().TakeLast(KeepPulls))
            try { Pulls.Add(PullFile.Read(File.ReadAllText(file))); }
            catch (Exception e) { Plugin.Log.Warning(e, "skipped {File}", file); }
        Refresh();
    }

    /// <summary>Writes in the background, so a slow disk cannot make the game stutter.</summary>
    private static void SavePull(Pull pull) => Task.Run(() =>
    {
        try
        {
            File.WriteAllText(PathOf(pull), PullFile.Write(pull));
            pull.Scene?.Write(SceneOf(pull));
            pull.Scene = null; // read again when somebody watches it
            foreach (var old in Directory.GetFiles(Folder, "*.json").Order().SkipLast(KeepFiles)) File.Delete(old);
            foreach (var old in Directory.GetFiles(Folder, "*.scene.gz").Order().SkipLast(KeepScenes)) File.Delete(old);
        }
        catch (Exception e) { Plugin.Log.Error(e, "could not save the pull"); }
    });

    private void OnEffect(uint casterId, Character* caster, Vector3* position, ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects, GameObjectId* targets)
    {
        try { RecordUse(caster, header); if (pull != null) RecordAct(caster, header, effects, targets); if (pull != null) Record(caster, position, header, effects, targets); }
        catch (Exception e) { Plugin.Log.Error(e, "pull recorder hit"); }
        hook.Original(casterId, caster, position, header, effects, targets);
    }

    private void RecordUse(Character* caster, ActionEffectHandler.Header* header)
    {
        if (caster == null || header == null || header->ActionType != 1 || !Mits.IsPartyMit(header->ActionId)) return;
        if (caster->GameObject.ObjectKind != FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.Pc) return;
        uses.Add((DateTime.UtcNow, caster->GameObject.EntityId, header->ActionId));
        pull?.Uses.Add(new(Now, caster->GameObject.EntityId, header->ActionId));
    }

    /// <summary>Everybody's actions, only for the animations and damage numbers of a replay.</summary>
    private void RecordAct(Character* caster, ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects, GameObjectId* targets)
    {
        if (caster == null || header == null || header->ActionType != 1 || pull!.Acts.Count >= MaxActs) return;
        if (caster->GameObject.ObjectKind is not (FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.Pc or FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.BattleNpc)) return;
        if (caster->GameObject.OwnerId is not (0 or 0xE0000000)) return; // no pets
        var total = 0;
        for (var i = 0; i < Math.Min((int)header->NumTargets, MaxTargets); i++)
            foreach (ref var e in effects[i].Effects) total += Damage(e);
        pull.Acts.Add(new(Now, caster->GameObject.EntityId, header->ActionId, header->NumTargets > 0 ? targets[0].ObjectId : header->AnimationTargetId.ObjectId, total));
    }

    private static int Damage(in ActionEffectHandler.Effect e) => e.Type is 3 or 5 or 6 ? e.Value + ((e.Param4 & 0x40) != 0 ? e.Param3 << 16 : 0) : 0; // hit, blocked, parried

    /// <summary>Names of the mits on someone, in English whatever the client language.</summary>
    private static string[] MitsOn(IBattleChara who, bool boss) => who.StatusList.Where(s => s.StatusId != 0)
        .Select(s => Plugin.Data.GetExcelSheet<Status>(Dalamud.Game.ClientLanguage.English).GetRowOrDefault(s.StatusId)?.Name.ExtractText() ?? "").Where(n => Mits.Shows(n, boss)).ToArray();

    private void Record(Character* caster, Vector3* position, ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects, GameObjectId* targets)
    {
        if (caster == null || header == null || caster->GameObject.ObjectKind != FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.BattleNpc) return;
        if (caster->GameObject.OwnerId is not (0 or 0xE0000000) || header->ActionType != 1 || pull!.Effects.Count >= MaxEffects) return; // no pets
        var party = Party().ToDictionary(p => p.EntityId);
        var positions = party.Values.ToDictionary(p => p.EntityId, p => new Vector2(p.Position.X, p.Position.Z));
        var hits = new List<PullHit>();
        for (var i = 0; i < Math.Min((int)header->NumTargets, MaxTargets); i++)
        {
            var id = targets[i].ObjectId;
            if (!positions.ContainsKey(id)) continue;
            var damage = 0;
            foreach (ref var e in effects[i].Effects) damage += Damage(e);
            hits.Add(new(id, damage, party[id].CurrentHp, party[id].MaxHp, party[id].ShieldPercentage, damage > 0 ? MitsOn(party[id], false) : null));
        }
        var action = Plugin.Data.GetExcelSheet<Lumina.Excel.Sheets.Action>().GetRowOrDefault(header->ActionId);
        var name = action?.Name.ExtractText();
        Vector2? place = action is { TargetArea: true } && position != null ? new(position->X, position->Z) : null;
        var boss = hits.Any(h => h.Damage > 0) ? BossNow() : null;
        pull.Effects.Add(new(Now, header->ActionId, string.IsNullOrEmpty(name) ? $"attack #{header->ActionId}" : name, header->AnimationTargetId.ObjectId,
            new(caster->GameObject.Position.X, caster->GameObject.Position.Z), [.. hits], positions, place, boss == null ? null : MitsOn(boss, true), (header->RotationInt / 65535f * 2 - 1) * MathF.PI, caster->GameObject.EntityId, caster->GameObject.HitboxRadius));
    }
}
