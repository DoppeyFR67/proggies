using System.Diagnostics;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Graphics.Environment;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.System.Resource.Handle;
using Object = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;

namespace Proggies;

/// <summary>Notes everything that is on screen: arena, effects, lights, sky and running animations. Only reads.</summary>
public sealed unsafe class SceneRecorder(PullScene scene)
{
    private const int MaxModels = 12000, MaxEffects = 30000, MaxMoves = 60000, MaxAnims = 60000, MaxLights = 2000, MaxEnv = 2400, MaxObjects = 40000, MaxDepth = 6;
    private const int Slots = 14;
    private const byte Loaded = 7;
    private const float Near = 0.6f, Far = 1.5f, Moved = 0.05f, Turned = 0.9999f;
    private const double MoveEvery = 0.05, EnvEvery = 0.5, FullEvery = 0.1; // seconds
    private const double Blink = 1; // something that vanishes for less than this was only hidden for a moment

    private sealed class Open
    {
        public required nint File;
        public required int Index; // -1 for what is not kept
        public required ObjectType Kind;
        public Vector3 At;
        public Quaternion Turn;
        public double MovedAt;
        public bool Carried;
        public int Seen;
        public uint Triggers;
    }

    private readonly Dictionary<nint, Open> open = [];
    private readonly Dictionary<(nint, nint), Open> closed = [];
    private readonly List<nint> gone = [];
    private readonly Dictionary<nint, IBattleChara> bodies = [];
    private readonly Dictionary<nint, int> attached = [];
    private bool began;
    private int lost, logged;
    private readonly Dictionary<nint, ObjectType> kinds = []; // by class of the object, which is quicker than asking each one
    private readonly Dictionary<uint, ushort[]> slots = [];
    private double slowest, total, first, last = double.MinValue, envAt = double.MinValue;
    private int visited, looks, round;
    private bool full;
    private (nint Class, ObjectType Kind) recent;

    /// <summary>Head markers, tethers and glows, including those that were there before the pull.</summary>
    private void Attached(double now)
    {
        void Begin(nint at, ActorEffects.Living e, double from)
        {
            if (scene.Attached.Count >= MaxEffects) return;
            attached[at] = scene.Attached.Count;
            scene.Attached.Add(new(from, double.MaxValue, e.Path, e.Caster, e.Target, e.At, e.Size, e.A, e.B, e.C));
        }
        void End(nint at) { if (attached.Remove(at, out var i)) scene.Attached[i] = scene.Attached[i] with { To = now }; }
        if (!began)
        {
            began = true;
            foreach (var (at, e) in Plugin.Effects.Alive) Begin(at, e, now);
            return;
        }
        foreach (var (at, e) in Plugin.Effects.Changes) { End(at); if (e != null) Begin(at, e, now); }
    }

    public void Look(double now, List<IBattleChara> people)
    {
        Attached(now);
        Animations(now, people);
        bodies.Clear();
        foreach (var p in people) if (((Character*)p.Address)->GameObject.DrawObject is var body && body != null) bodies[(nint)body] = p;
        var world = World.Instance();
        if (world == null) return;
        var start = Stopwatch.GetTimestamp();
        // Effects can be over in a moment, so they get every frame. The arena is much bigger and slower to change.
        full = now - last >= FullEvery;
        if (full) last = now;
        round++;
        visited = 0;
        Walk(((Object*)world)->ChildObject, 0, now, people, null);
        gone.Clear();
        foreach (var (at, it) in open) if (it.Seen != round && (full || it.Kind == ObjectType.VfxObject)) gone.Add(at);
        foreach (var at in gone) Close(at, now);
        Environment(now);
        var cost = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (looks == 0) first = cost; else slowest = Math.Max(slowest, cost);
        total += cost;
        looks++;
    }

    public string Summary => $"{scene.Models.Count} models, {scene.Effects.Count} effects ({scene.Effects.Count(e => e.On != 0)} on somebody, {lost} without a place), {scene.Attached.Count} attached{(Plugin.Effects.Works ? "" : " (not available)")}, {scene.Lights.Count} lights, {scene.ModelMoves.Count}+{scene.EffectMoves.Count} moves, "
        + $"{scene.Anims.Count} animations, {scene.Env.Count} skies; {looks} looks at {visited} objects, {total / Math.Max(1, looks):0.00} ms each, slowest {slowest:0.00} ms, first {first:0.00} ms";

    private void Animations(double now, List<IBattleChara> people)
    {
        foreach (var who in people)
        {
            if (!slots.TryGetValue(who.EntityId, out var before)) slots[who.EntityId] = before = new ushort[Slots];
            ref var playing = ref ((Character*)who.Address)->Timeline.TimelineSequencer;
            for (var i = 0; i < Slots; i++)
            {
                var id = playing.TimelineIds[i];
                if (id == before[i] || scene.Anims.Count >= MaxAnims) continue;
                before[i] = id;
                scene.Anims.Add(new(now, who.EntityId, (byte)i, id));
            }
        }
    }

    private void Environment(double now)
    {
        var env = EnvManager.Instance();
        if (env == null || now - envAt < EnvEvery || scene.Env.Count >= MaxEnv) return;
        envAt = now;
        var state = new Span<byte>(&env->EnvState, sizeof(EnvState)).ToArray();
        if (scene.Env.Count == 0 || !scene.Env[^1].State.AsSpan().SequenceEqual(state)) scene.Env.Add(new(now, state, env->ActiveWeather, env->DayTimeSeconds));
    }

    private void Close(nint at, double now)
    {
        var it = open[at];
        open.Remove(at);
        if (it.Index < 0) return;
        if (it.Kind == ObjectType.Light) scene.Lights[it.Index] = scene.Lights[it.Index] with { To = now };
        else
        {
            var list = it.Kind == ObjectType.VfxObject ? scene.Effects : scene.Models;
            list[it.Index] = list[it.Index] with { To = now };
        }
        closed[(at, it.File)] = it;
    }

    private void Walk(Object* first, int depth, double now, List<IBattleChara> people, IBattleChara? owner)
    {
        if (first == null || depth > MaxDepth) return;
        var it = first;
        do
        {
            if (++visited > MaxObjects) return;
            var kind = KindOf(it);
            if (kind == ObjectType.VfxObject || full && (kind is ObjectType.BgObject or ObjectType.Light)) Note(it, kind, now, people, owner);
            if (it->ChildObject != null) Walk(it->ChildObject, depth + 1, now, people, owner ?? bodies.GetValueOrDefault((nint)it));
            it = it->NextSiblingObject;
        } while (it != null && it != first);
    }

    private ObjectType KindOf(Object* it)
    {
        var type = *(nint*)it;
        if (type == recent.Class) return recent.Kind;
        if (!kinds.TryGetValue(type, out var kind)) kinds[type] = kind = it->GetObjectType();
        recent = (type, kind);
        return kind;
    }

    /// <summary>Everything in the world right now, for comparing a replay with it.</summary>
    internal static void Each(Action<nint, ObjectType> look)
    {
        var world = World.Instance();
        if (world == null) return;
        var left = MaxObjects;
        void Down(Object* first, int depth)
        {
            if (first == null || depth > MaxDepth) return;
            var it = first;
            do
            {
                if (--left < 0) return;
                look((nint)it, it->GetObjectType());
                Down(it->ChildObject, depth + 1);
                it = it->NextSiblingObject;
            } while (it != null && it != first);
        }
        Down(((Object*)world)->ChildObject, 0);
    }

    internal static string? PathOf(nint effect)
    {
        var file = (ResourceHandle*)FileOf((Object*)effect, ObjectType.VfxObject);
        return file == null || (byte)file->LoadState != Loaded ? null : file->FileName.ToString();
    }

    private static nint FileOf(Object* it, ObjectType kind)
    {
        switch (kind)
        {
            case ObjectType.BgObject: return (nint)((BgObject*)it)->ModelResourceHandle;
            case ObjectType.Light: return (nint)((Light*)it)->RenderLight;
            default:
                var resource = ((VfxObject*)it)->VfxResourceInstance;
                return resource == null || resource->VfxResourceObject == null ? 0 : (nint)resource->VfxResourceObject->ApricotResourceHandle;
        }
    }

    private void Note(Object* it, ObjectType kind, double now, List<IBattleChara> people, IBattleChara? owner)
    {
        if (!((DrawObject*)it)->IsVisible) return;
        var (at, file) = ((nint)it, FileOf(it, kind));
        if (file == 0) return;
        if (open.TryGetValue(at, out var known))
        {
            known.Seen = round;
            if (known.File == file) { Trigger(known, it, now); Follow(known, it, now, people); return; }
            Close(at, now); // the memory was used again for something else
        }
        Vector3 place = it->Position;
        Quaternion turn = it->Rotation;
        var list = kind == ObjectType.VfxObject ? scene.Effects : scene.Models;
        if (kind != ObjectType.Light && closed.Remove((at, file), out var back) && now - list[back.Index].To < Blink && Vector3.Distance(back.At, place) < Near)
        {
            list[back.Index] = list[back.Index] with { To = double.MaxValue };
            back.Seen = round;
            open[at] = back;
            return;
        }
        var fresh = new Open { File = file, Index = -1, Kind = kind, At = place, Turn = turn, MovedAt = now, Seen = round, Carried = owner != null };
        if (kind == ObjectType.Light)
        {
            if (scene.Lights.Count < MaxLights) { fresh.Index = scene.Lights.Count; scene.Lights.Add(LightOf((Light*)it, now)); }
        }
        else
        {
            var handle = (ResourceHandle*)file;
            if ((byte)handle->LoadState != Loaded) return; // next time
            // The place of a carried effect counts from its owner. Without owner and place nobody can tell where it was.
            if (owner != null && logged++ < 8) Plugin.Log.Debug("carried effect at {At}, owner at {Owner}", place, owner.Position);
            if (owner != null) (place, turn) = (owner.Position + Vector3.Transform(place, Quaternion.CreateFromAxisAngle(Vector3.UnitY, owner.Rotation)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, owner.Rotation) * turn);
            else if (kind == ObjectType.VfxObject && place == Vector3.Zero) { lost++; open[at] = fresh; return; }
            if (list.Count < (kind == ObjectType.VfxObject ? MaxEffects : MaxModels))
            {
                fresh.Index = list.Count;
                var path = handle->FileName.ToString();
                var effect = kind == ObjectType.VfxObject ? (VfxObject*)it : null;
                var on = owner?.EntityId ?? (effect == null || path.StartsWith("vfx/omen/") || path.StartsWith("bg") ? 0 : people.Where(p => Flat(p.Position, place) < Near).OrderBy(p => Flat(p.Position, place)).FirstOrDefault()?.EntityId ?? 0);
                list.Add(new(path, place, turn, it->Scale, now, double.MaxValue, on, effect == null ? 0 : effect->ActorCaster, effect == null ? 0 : effect->ActorTarget));
            }
        }
        open[at] = fresh;
        Trigger(fresh, it, now);
    }

    private void Trigger(Open known, Object* it, double now)
    {
        if (known.Index < 0 || known.Kind != ObjectType.VfxObject || ((VfxObject*)it)->VfxResourceInstance->EnabledTriggerBits is var bits && bits == known.Triggers) return;
        known.Triggers = bits;
        if (scene.Triggers.Count < MaxMoves) scene.Triggers.Add(new(now, known.Index, bits));
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));

    private void Follow(Open known, Object* it, double now, List<IBattleChara> people)
    {
        if (known.Index < 0 || known.Carried || known.Kind == ObjectType.Light || now - known.MovedAt < MoveEvery) return;
        Vector3 place = it->Position;
        Quaternion turn = it->Rotation;
        var effect = known.Kind == ObjectType.VfxObject;
        if (effect && scene.Effects[known.Index].On is not 0 and var on)
        {
            if (people.FirstOrDefault(p => p.EntityId == on) is { } who && Flat(who.Position, place) < Far) return; // walks along with its actor
            scene.Effects[known.Index] = scene.Effects[known.Index] with { On = 0 };
        }
        if (Vector3.Distance(known.At, place) < Moved && Math.Abs(Quaternion.Dot(known.Turn, turn)) > Turned) return;
        var moves = effect ? scene.EffectMoves : scene.ModelMoves;
        (known.At, known.Turn, known.MovedAt) = (place, turn, now);
        if (moves.Count < MaxMoves) moves.Add(new(now, known.Index, place, turn));
    }

    private static PullLight LightOf(Light* it, double now)
    {
        var r = it->RenderLight;
        return new(it->Position, it->Rotation, it->Scale, (int)r->LightShape, (int)r->LightFlags, r->Color, r->Intensity, (int)r->FalloffType, r->FlatLightSkewAngleDegrees,
            r->FalloffFactor, r->SpotLightAngleDegrees, r->AngularFalloffDegrees, r->Range, r->CharacterShadowRange, r->ShadowPlaneNear, r->ShadowPlaneFar, now, double.MaxValue);
    }
}
