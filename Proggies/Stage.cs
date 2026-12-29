using System.Numerics;
using System.Runtime.CompilerServices;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using Action = Lumina.Excel.Sheets.Action;
using GameCamera = FFXIVClientStructs.FFXIV.Client.Game.Camera;

namespace Proggies;

/// <summary>
/// Plays a pull with copies of everybody in the game world. The copies exist only on this client; nothing is sent.
/// Everything goes through FFXIVClientStructs, which is updated together with Dalamud after a patch.
/// </summary>
public sealed unsafe class Stage : IDisposable
{
    private const ushort BattleIdle = 34, BattleRun = 50, DeadPose = 73, AutoAttack = 112;
    private const uint Failed = 0xFFFFFFFF;
    internal const uint HelperBase = 9020; // the invisible actor the game itself uses for effects
    private const int Helpers = 8, FirstLocalObject = 200;
    private const float Down = -1.53f; // straight down would leave the camera without a sense of up
    private const double Ahead = 1.5; // seconds a copy gets to load before it is needed
    private const float Sky = 500; // how high above the player a foreign arena is built
    private const float RunFrom = 1.5f; // yalms per second

    private sealed class Puppet
    {
        public required uint Id;
        public required ushort Index;
        public required nint Address;
        public PullLook? Look;
        public bool Shown;
        public ushort Pose;
        public Dictionary<int, ushort> Slots = [];
        public Character* Body => (Character*)Address;
    }

    private readonly List<Puppet> puppets = [];
    private readonly HashSet<uint> hidden = [];
    private Hook<GameCamera.Delegates.GetCameraTargetObject>? cameraHook;
    private Replay? replay;
    private List<Cue> cues = [];
    private double last;
    private uint zone;
    private int nextHelper, looked;
    private Puppet? pivot;
    private Set? set;
    private Dictionary<uint, MapBoss> foes = [];
    private DateTime lightSince;
    private readonly Dictionary<int, nint> carried = [];
    private readonly List<int> waiting = [];
    private Vector2 middle;
    private float radius, north;
    private (float Min, float Vertical, float Horizontal, float Distance, float Most)? camera;

    /// <summary>Where the arena's own coordinates land in the world. Zero in the arena itself, elsewhere around the player.</summary>
    public Vector3 Shift { get; private set; }
    /// <summary>From the click until the copies are gone again.</summary>
    public bool Running { get; private set; }
    public bool FromAbove { get; set; } = true;
    /// <summary>Some bosses are so big that they cover the whole arena from above.</summary>
    public bool HideBoss { get; set; }
    public string Problem { get; private set; } = "";
    /// <summary>What to show right now; null ends the replay.</summary>
    public Func<(double Clock, float Speed)?> Time { get; set; } = () => null;

    public Stage()
    {
        Plugin.Framework.Update += OnUpdate;
    }

    /// <summary>Made only when a replay starts, so the game stays untouched for anyone who never uses it.</summary>
    private void HookCamera()
    {
        if (cameraHook == null && ActiveCamera() is var c && c != null)
            cameraHook = Plugin.Interop.HookFromAddress<GameCamera.Delegates.GetCameraTargetObject>((nint)c->VirtualTable->GetCameraTargetObject, CameraTarget);
        cameraHook?.Enable();
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnUpdate;
        if (Plugin.Framework.IsInFrameworkUpdateThread) Stop(); else Plugin.Framework.RunOnFrameworkThread(Stop).Wait(2000);
        cameraHook?.Dispose();
    }

    private static bool Busy => Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.BetweenAreas51]
        || Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent] || Plugin.Condition[ConditionFlag.WatchingCutscene] || Plugin.ClientState.IsGPosing || Plugin.Objects.LocalPlayer == null;

    public void Start(Replay what, Vector2 center, float around)
    {
        Problem = "";
        Running = true;
        Plugin.Framework.RunOnFrameworkThread(() => Build(what, center, around));
    }

    private void Build(Replay what, Vector2 center, float around)
    {
        Stop();
        (middle, radius, north, looked) = (center, around, 0, 0);
        if (Busy) { Problem = "Not possible right now."; return; }
        try
        {
            zone = Plugin.ClientState.TerritoryType;
            var me = Plugin.Objects.LocalPlayer!;
            var here = zone == what.Pull.Territory;
            var arena = !here && what.Scene is { Models.Count: > 0 };
            Shift = here ? new(0, what.Pull.Height, 0) : me.Position - new Vector3(center.X, arena ? -Sky : 0, center.Y);
            set = what.Scene is { } scene ? new(scene, what, arena, PullRecorder.GameVersion, at => at - new Vector3(0, what.Pull.Height, 0) + Shift) : null;
            if (arena) TryLight();
            last = Time()?.Clock ?? what.Begin;
            cues = Unrecorded(what);
            replay = what;
            Running = true;
            foreach (var p in what.Pull.Players) Add(p.Id, what.LookOf(p.Id, last), true);
            for (var i = 0; i < Helpers; i++) Add(0, null, false);
            Add(0, null, false);
            pivot = puppets.LastOrDefault(p => p.Id == 0);
            if (pivot != null) Move(pivot.Body, middle, 0);
            HookCamera();
        }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>If the game ends while the lights are new, the next start knows it and leaves them out.</summary>
    private void TryLight()
    {
        var config = Plugin.Config;
        if (config.TryingLight) (config.ArenaLight, config.TryingLight) = (false, false);
        if (config.ArenaLight) config.TryingLight = true;
        lightSince = DateTime.UtcNow;
        config.Save();
    }

    private void LightWorked()
    {
        if (!Plugin.Config.TryingLight) return;
        Plugin.Config.TryingLight = false;
        Plugin.Config.Save();
    }

    /// <summary>Animations were recorded one by one. Actions are only played for what is missing there.</summary>
    private static List<Cue> Unrecorded(Replay what)
    {
        if (what.Scene is not { Anims.Count: > 0 } scene) return what.Cues();
        var sheet = Plugin.Data.GetExcelSheet<Action>();
        var seen = scene.Anims.Where(a => a.Id != 0).ToLookup(a => (a.Who, a.Id), a => a.T);
        return what.Cues().Where(c =>
        {
            if (sheet.GetRowOrDefault(c.Action) is not { } action) return false;
            var id = c.Cast ? (ushort)(action.AnimationStart.ValueNullable?.Name.RowId ?? 0) : (ushort)Math.Max(0, action.AnimationEnd.RowId);
            bool Seen(ushort one) => seen[(c.Who, one)].Any(t => t > c.T - 0.5 && t < c.T + 1);
            return !Seen(id) && !(c.Cast && Seen((ushort)(id + 1))) && !(c.Action is 7 or 8 && scene.Anims.Any(a => a.Who == c.Who && a.Id != 0 && a.Slot != 0 && Math.Abs(a.T - c.T) < 0.5));
        }).ToList();
    }

    private void Fail(Exception e)
    {
        Plugin.Log.Error(e, "full replay");
        Stop();
        Problem = "The full replay stopped with an error.";
    }

    private void Add(uint id, PullLook? look, bool player)
    {
        var manager = ClientObjectManager.Instance();
        var made = manager->CreateBattleCharacter();
        if (made == Failed) { Problem = "Too many characters around, some are missing."; return; }
        var body = manager->GetObjectByIndex((ushort)made);
        if (body == null) return;
        puppets.Add(new() { Id = id, Index = (ushort)made, Address = (nint)body, Look = look }); // from here on Stop deletes it
        if (player) Dress(body, id, look);
        else body->CharacterSetup.SetupBNpc(look?.Base ?? HelperBase, look?.NameId ?? 0);
        body->GameObject.TargetableStatus = 0;
        body->Timeline.IsWeaponDrawn = true;
        body->SetMode(CharacterModes.AnimLock, 0);
    }

    /// <summary>Starts from a real player, then puts on what was recorded. Older pulls have no looks, so whoever is still here is copied as they are.</summary>
    private static void Dress(Character* body, uint id, PullLook? look)
    {
        var from = Plugin.Objects.FirstOrDefault(o => o.EntityId == id && o.ObjectIndex < FirstLocalObject) ?? Plugin.Objects.LocalPlayer!;
        body->CharacterSetup.CopyFromCharacter((Character*)from.Address, CharacterSetupContainer.CopyFlags.ClassJob);
        if (look is not { Body: { } shape, Gear: { } gear, Weapons: { } weapons } || shape.Length != sizeof(CustomizeData)) return;
        ref var d = ref body->DrawData;
        shape.CopyTo(new Span<byte>(Unsafe.AsPointer(ref d.CustomizeData), sizeof(CustomizeData)));
        for (var i = 0; i < Math.Min(gear.Length, d.EquipmentModelIds.Length); i++) d.EquipmentModelIds[i].Value = gear[i];
        d.GlassesIds[0] = look.Glasses;
        d.IsHatHidden = look.HatHidden;
        d.IsVisorToggled = look.Visor;
        body->CharacterData.ClassJob = look.Job;
        for (var i = 0; i < Math.Min(weapons.Length, 2); i++)
            d.LoadWeapon((DrawDataContainer.WeaponSlot)i, new WeaponModelId { Value = weapons[i] }, 1, 0, 0, 0, false);
    }

    public void Stop()
    {
        cameraHook?.Disable();
        RestoreCamera();
        foreach (var effect in carried.Values) Plugin.Effects.End(effect);
        carried.Clear();
        waiting.Clear();
        foreach (var p in puppets) Remove(p);
        puppets.Clear();
        pivot = null;
        if (set != null) Plugin.Log.Information("full replay: {Summary}", set.Summary);
        set?.Clear();
        LightWorked();
        set = null;
        foreach (var o in Plugin.Objects.Where(o => hidden.Contains(o.EntityId) && o.ObjectIndex < FirstLocalObject)) ((GameObject*)o.Address)->RenderFlags &= ~Invisible;
        hidden.Clear();
        replay = null;
        attached = false;
        Running = false;
    }

    private const VisibilityFlags Invisible = VisibilityFlags.Model | VisibilityFlags.Nameplate;

    private void OnUpdate(IFramework _)
    {
        if (replay == null) return;
        try
        {
            if (Busy || Plugin.ClientState.TerritoryType != zone || Time() is not { } now) { Stop(); return; }
            if (zone == replay.Pull.Territory) HideLive();
            foes = replay.Foes(now.Clock).ToDictionary(f => f.Id);
            Cast(now.Clock);
            if ((DateTime.UtcNow - lightSince).TotalSeconds > 5) LightWorked();
            set?.Show(now.Clock, now.Speed, Plugin.Config.ArenaLight);
            foreach (var p in puppets) Show(p, now.Clock, now.Speed);
            Attach(now.Clock);
            var step = now.Clock - last;
            if (step is > 0 and < 0.5) // a jump plays nothing
            {
                foreach (var anim in replay.Anims(last, now.Clock)) Animate(anim);
                foreach (var cue in cues.Where(c => c.T > last && c.T <= now.Clock)) Act(cue);
            }
            last = now.Clock;
            if (FromAbove) LookDown(); else RestoreCamera();
        }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>The real party and boss stand in the same place, so they are not drawn meanwhile.</summary>
    private void HideLive()
    {
        foreach (var o in Plugin.Objects)
        {
            if (o.ObjectIndex >= FirstLocalObject || o.EntityId is 0 or 0xE0000000 || o.ObjectKind is not (Dalamud.Game.ClientState.Objects.Enums.ObjectKind.Pc or Dalamud.Game.ClientState.Objects.Enums.ObjectKind.BattleNpc)) continue;
            var it = (GameObject*)o.Address;
            if ((it->RenderFlags & Invisible) != 0 && !hidden.Contains(o.EntityId)) continue; // hidden by the game, leave it that way
            hidden.Add(o.EntityId);
            it->RenderFlags |= Invisible;
        }
    }

    private Vector3 World(Vector2 at) => new Vector3(at.X, 0, at.Y) + Shift;

    /// <summary>Effects on characters: head markers, tethers, glows. The game makes them itself, between the copies.</summary>
    private void Attach(double clock)
    {
        if (replay!.Scene?.Attached is not { Count: > 0 } all) return;
        bool On(int i) => all[i].From <= clock && clock < all[i].To;
        foreach (var i in carried.Keys.Where(i => !On(i)).ToList()) { Plugin.Effects.End(carried[i]); carried.Remove(i); }
        waiting.RemoveAll(i => !On(i));
        var jumped = clock < last || clock - last > 0.5 || !attached;
        attached = true;
        for (var i = jumped ? 0 : Replay.First(all, e => e.From, last + 1e-6); i < all.Count && all[i].From <= clock; i++)
            if (On(i) && !carried.ContainsKey(i) && !waiting.Contains(i) && (clock - all[i].From < 0.5 || all[i].To - all[i].From > 3)) waiting.Add(i); // what was over quickly is not started late
        foreach (var i in waiting.ToList())
        {
            // An unseen caster is replaced by a helper in the place of the target.
            if (Body(all[i].Caster, all[i].At) is not { } caster) continue; // still loading
            if ((all[i].Target == all[i].Caster ? caster : Body(all[i].Target, all[i].At)) is not { } target) continue;
            waiting.Remove(i);
            if (Plugin.Effects.Play(all[i], (GameObject*)caster, (GameObject*)target) is var made && made != 0) carried[i] = made;
        }
    }

    private bool attached;

    private nint? Body(uint id, Vector3 at)
    {
        var p = puppets.FirstOrDefault(x => x.Id != 0 && x.Id == id);
        if (p == null)
        {
            if (puppets.Where(x => x.Id == 0 && x != pivot).ToList() is not { Count: > 0 } helpers) return null;
            p = helpers[nextHelper++ % helpers.Count];
            if (p.Shown) Move(p.Body, new(at.X, at.Z), 0, at.Y - replay!.Pull.Height);
        }
        return p.Shown ? p.Address : null;
    }

    /// <summary>Before a copy goes away, so nothing points to it any more.</summary>
    private void Detach(uint id)
    {
        if (replay!.Scene?.Attached is not { } all) return;
        foreach (var i in carried.Keys.Where(i => all[i].Caster == id || all[i].Target == id).ToList()) { Plugin.Effects.End(carried[i]); carried.Remove(i); }
    }

    /// <summary>Enemies come and go, some fights have hundreds of them. Only those that are there now or soon get a copy.</summary>
    private void Cast(double clock)
    {
        var wanted = foes.Keys.Concat(replay!.Foes(clock + Ahead).Select(f => f.Id)).ToHashSet();
        foreach (var gone in puppets.Where(p => p.Look is { Body: null } && (!wanted.Contains(p.Id) || !ReferenceEquals(p.Look, replay.LookOf(p.Id, clock)))).ToList()) { Detach(gone.Id); Remove(gone); puppets.Remove(gone); }
        foreach (var id in wanted.Where(id => puppets.All(p => p.Id != id)))
            if (replay.LookOf(id, clock) is { } look) Add(id, look, false);
    }

    private static void Remove(Puppet p)
    {
        var manager = ClientObjectManager.Instance();
        if (manager != null && (nint)manager->GetObjectByIndex(p.Index) == p.Address) manager->DeleteObjectByIndex(p.Index, 0); // a zone change may have removed it already
    }

    private void Show(Puppet p, double clock, float speed)
    {
        var body = p.Body;
        if (!p.Shown)
        {
            if (!body->GameObject.IsReadyToDraw()) return;
            body->GameObject.EnableDraw();
            p.Shown = true;
        }
        body->Timeline.OverallSpeed = speed;
        if (p.Id == 0) return;
        var foe = foes.GetValueOrDefault(p.Id);
        if (p.Look is { Body: null })
        {
            if (foe == null || HideBoss && !foe.Extra) body->GameObject.RenderFlags |= VisibilityFlags.Model; else body->GameObject.RenderFlags &= ~VisibilityFlags.Model;
        }
        var recorded = replay!.Pose(p.Id, clock);
        if (replay.Where(p.Id, clock) is { } at)
        {
            var moving = (at - (replay.Where(p.Id, clock - 0.2) ?? at)) / 0.2f;
            Move(body, at, replay.Facing(p.Id, clock) ?? (moving.Length() > RunFrom ? MathF.Atan2(moving.X, moving.Y) : body->GameObject.Rotation), replay.Up(p.Id, clock));
            Pose(p, recorded ?? (replay.Dead(p.Id, clock) ? DeadPose : moving.Length() > RunFrom ? BattleRun : BattleIdle));
        }
        else if (foe != null)
        {
            Move(body, foe.At, foe.Angle, foe.Y == 0 ? 0 : foe.Y - replay.Pull.Height);
            Pose(p, recorded ?? BattleIdle);
        }
    }

    private void Move(Character* body, Vector2 at, float angle, float up = 0)
    {
        var w = World(at);
        body->GameObject.SetPosition(w.X, w.Y + up, w.Z);
        body->GameObject.SetRotation(angle);
    }

    private static void Pose(Puppet p, ushort pose)
    {
        if (p.Pose == pose) return;
        p.Pose = pose;
        p.Body->Timeline.BaseOverride = pose;
        p.Body->Timeline.TimelineSequencer.PlayTimeline(pose);
    }

    /// <summary>The first slot holds the pose, which is set every frame. The others hold everything that plays on top of it.</summary>
    private void Animate(PullAnim anim)
    {
        if (anim.Slot == 0 || puppets.FirstOrDefault(p => p.Id != 0 && p.Id == anim.Who) is not { Shown: true } p) return;
        ref var play = ref p.Body->Timeline.TimelineSequencer;
        if (anim.Id != 0) play.PlayTimeline(anim.Id);
        else if (p.Slots.GetValueOrDefault(anim.Slot) is not 0 and var before && play.GetSlotTimeline(anim.Slot) == before) play.SetSlotTimeline(anim.Slot, 0); // a loop ends only when told to
        p.Slots[anim.Slot] = anim.Id;
    }

    /// <summary>Plays the animation of an action. The effects belong to it. Attacks of unseen actors go to a helper that is put in the right place.</summary>
    private void Act(Cue cue)
    {
        if (Plugin.Data.GetExcelSheet<Action>().GetRowOrDefault(cue.Action) is not { } action) return;
        var p = puppets.FirstOrDefault(x => x.Id != 0 && x.Id == cue.Who);
        if (p == null)
        {
            if (cue.At is not { } at || puppets.Where(x => x.Id == 0 && x != pivot).ToList() is not { Count: > 0 } helpers) return;
            p = helpers[nextHelper++ % helpers.Count];
            Move(p.Body, at, cue.Angle);
        }
        if (!p.Shown) return;
        if (cue.Cast)
        {
            var start = (ushort)(action.AnimationStart.ValueNullable?.Name.RowId ?? 0);
            if (start != 0) p.Body->Timeline.PlayActionTimeline(start, (ushort)(start + 1)); // the loop follows its start in the sheet
            return;
        }
        var end = action.AnimationEnd.RowId;
        if (end is > 0 and < ushort.MaxValue) p.Body->Timeline.PlayActionTimeline((ushort)end);
        else if (cue.Action is 7 or 8) p.Body->Timeline.PlayActionTimeline(AutoAttack);
    }

    /// <summary>From above the camera follows an unseen copy in the middle of the arena, otherwise the copy of this player.</summary>
    private GameObject* CameraTarget(GameCamera* self)
    {
        var real = cameraHook!.Original(self);
        var follow = replay == null ? null : FromAbove ? pivot : puppets.FirstOrDefault(p => p.Id == replay.Pull.Me);
        return follow is { Shown: true } ? (GameObject*)follow.Address : real;
    }

    private static GameCamera* ActiveCamera() => CameraManager.Instance() == null ? null : CameraManager.Instance()->Camera;

    private void LookDown()
    {
        var c = ActiveCamera();
        if (c == null) return;
        if (camera == null)
        {
            camera = (c->DirVMin, c->DirV, c->DirH, c->Distance, c->MaxDistance);
            c->Distance = c->InterpDistance = Math.Clamp(radius / MathF.Tan(c->FoV / 2) * 1.05f, 20, 100);
        }
        // Every frame, because the game and the stick both turn it back. Zooming stays possible.
        c->MaxDistance = 110;
        c->DirVMin = c->DirV = Down;
        c->DirH = north;
        if (++looked is not (30 or 60 or 240)) return;
        var seen = Plugin.GameGui.WorldToScreen(World(middle), out var here) & Plugin.GameGui.WorldToScreen(World(middle - new Vector2(0, 5)), out var up);
        Plugin.Log.Information("camera: turn {Turn} pitch {Pitch} distance {Distance}/{Interp} at {At} looking at {LookAt}, middle {Middle} on screen {Here}, north {Up}",
            c->DirH, c->DirV, c->Distance, c->InterpDistance, c->LastPosition, c->LastLookAtVector, World(middle), here, up);
        if (looked == 30 && seen && up.Y > here.Y) north = MathF.PI; // north belongs at the top
    }

    private void RestoreCamera()
    {
        var c = ActiveCamera();
        if (camera is not { } was || c == null) return;
        (c->DirVMin, c->DirV, c->DirH, c->Distance, c->InterpDistance, c->MaxDistance) = (was.Min, was.Vertical, was.Horizontal, was.Distance, was.Distance, was.Most);
        camera = null;
    }
}
