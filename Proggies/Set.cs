using System.Numerics;
using System.Runtime.InteropServices;
using FFXIVClientStructs.FFXIV.Client.Graphics.Environment;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using Light = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Light;

namespace Proggies;

/// <summary>Arena models, effects, lights and sky of a replay, placed only on this client.</summary>
internal sealed unsafe class Set(PullScene scene, Replay replay, bool arena, string game, Func<Vector3, Vector3> place)
{
    private const int PerFrame = 60; // spread out, so a big arena does not freeze the game
    private const int MaxLights = 80;
    private const byte Loaded = 7;
    private const double Brief = 3, Late = 0.5, Wait = 0.1, Glide = 0.3; // seconds
    private const float Same = 3; // yalms

    private sealed class Piece
    {
        public required nint Address;
        public required PullProp Prop;
        public bool Effect, Ready;
        public uint Triggers;
    }

    private sealed class Pieces(List<PullProp> props, List<PullMove> moves)
    {
        public readonly List<PullProp> Props = props;
        public readonly Dictionary<int, List<PullMove>> Moves = moves.GroupBy(m => m.Prop).ToDictionary(g => g.Key, g => g.ToList());
        public readonly Dictionary<int, Piece> There = [];
        public readonly List<int> Pending = [];
    }

    private readonly Pieces models = new(scene.Models, scene.ModelMoves), effects = new(scene.Effects, scene.EffectMoves);
    private readonly Dictionary<int, List<PullTrigger>> triggers = scene.Triggers.GroupBy(t => t.Prop).ToDictionary(g => g.Key, g => g.ToList());
    private readonly Dictionary<int, nint> lights = [];
    private readonly HashSet<nint> taken = [];
    private double last = double.NaN;
    private byte[]? sky, written;
    private int skyKept, skyLost;
    private int made, already;

    public string Summary => $"{made} effects placed, {already} came with an animation, {lights.Count} lights, sky kept {skyKept} of {skyKept + skyLost} frames";

    /// <summary>Lights and sky are the newest part, so they can be left out.</summary>
    public void Show(double clock, float speed, bool light)
    {
        var jumped = !(clock >= last && clock - last < Late);
        if (arena) Place(models, false, clock, jumped);
        Place(effects, true, clock, jumped);
        foreach (var (i, p) in models.There) Update(models, i, p, clock, speed);
        foreach (var (i, p) in effects.There) Update(effects, i, p, clock, speed);
        if (arena && light) { Lights(clock); Sky(clock); }
        last = clock;
    }

    /// <summary>Tethers are drawn as lines, and effects that belong to the ground of another place are only wanted with that ground.</summary>
    private bool Wanted(PullProp p) => !p.Path.StartsWith("vfx/channeling/") && (arena || !p.Path.StartsWith("bg"));

    /// <summary>Animations of the copies never make these.</summary>
    private static bool Own(PullProp p) => p.Path.StartsWith("vfx/omen/") || p.Path.StartsWith("vfx/lockon/") || p.Path.StartsWith("bg");

    private void Place(Pieces all, bool effect, double clock, bool jumped)
    {
        foreach (var i in all.There.Keys.Where(i => !On(all.Props[i], clock)).ToList()) { Remove(all.There[i].Address); all.There.Remove(i); }
        if (jumped)
        {
            all.Pending.Clear();
            for (var i = 0; i < all.Props.Count && all.Props[i].From <= clock; i++)
                if (On(all.Props[i], clock) && !all.There.ContainsKey(i) && Wanted(all.Props[i]) && (!effect || clock - all.Props[i].From < Late || all.Props[i].To - all.Props[i].From > Brief)) all.Pending.Add(i);
        }
        else
            for (var i = Replay.First(all.Props, p => p.From, last + 1e-6); i < all.Props.Count && all.Props[i].From <= clock; i++)
                if (On(all.Props[i], clock) && Wanted(all.Props[i])) all.Pending.Add(i);
        if (all.Pending.Count == 0) return;
        List<(string Path, Vector3 At, nint Address)>? there = null;
        var left = PerFrame;
        for (var n = 0; n < all.Pending.Count && left > 0; n++)
        {
            var p = all.Props[all.Pending[n]];
            if (On(p, clock))
            {
                if (effect && !Own(p))
                {
                    if (clock - p.From < Wait) continue; // an animation may bring it
                    there ??= Playing();
                    var at = place(p.At);
                    if (there.FirstOrDefault(e => e.Path == p.Path && Vector3.Distance(e.At, at) < Same && !taken.Contains(e.Address)) is { Address: not 0 } twin)
                    {
                        taken.Add(twin.Address);
                        already++;
                        all.Pending.RemoveAt(n--);
                        continue;
                    }
                }
                left--;
                if (Make(p, effect) is { } piece) all.There[all.Pending[n]] = piece;
            }
            all.Pending.RemoveAt(n--);
        }
    }

    /// <summary>Every effect in the world that this set did not place.</summary>
    private List<(string, Vector3, nint)> Playing()
    {
        var mine = effects.There.Values.Select(p => p.Address).ToHashSet();
        var found = new List<(string, Vector3, nint)>();
        SceneRecorder.Each((at, kind) =>
        {
            if (kind != ObjectType.VfxObject || mine.Contains(at) || SceneRecorder.PathOf(at) is not { } path) return;
            found.Add((path, ((VfxObject*)at)->Position, at));
        });
        taken.IntersectWith(found.Select(f => f.Item3));
        return found;
    }

    private static bool On(PullProp p, double clock) => p.From <= clock && clock < p.To;

    private Piece? Make(PullProp p, bool effect)
    {
        var it = effect ? (DrawObject*)VfxObject.Create(p.Path, string.Empty) : (DrawObject*)BgObject.Create(p.Path, string.Empty);
        if (it == null) return null;
        it->Position = place(p.At);
        it->Rotation = p.Turn;
        it->Scale = p.Size;
        it->IsTransformChanged = true;
        it->IsVisible = true;
        if (effect)
        {
            made++;
            var vfx = (VfxObject*)it;
            vfx->SomeFlags &= 0xF7;
            vfx->Update(0);
        }
        return new() { Address = (nint)it, Prop = p, Effect = effect };
    }

    private void Update(Pieces all, int index, Piece p, double clock, float speed)
    {
        var it = (DrawObject*)p.Address;
        if (p.Effect)
        {
            ((VfxObject*)it)->Speed = speed;
            if (triggers.TryGetValue(index, out var switches) && Replay.First(switches, s => s.T, clock + 1e-6) is var after and > 0 && switches[after - 1].Bits is var bits && bits != p.Triggers)
            {
                for (var i = 0; i < 12; i++) if ((bits & ~p.Triggers & 1u << i) != 0) ((VfxObject*)it)->EnableTrigger(0, i);
                p.Triggers = bits;
            }
        }
        if (Spot(all, index, p.Prop, clock) is { } spot)
        {
            it->Position = place(spot.At);
            it->Rotation = spot.Turn;
            it->IsTransformChanged = true;
            if (!p.Effect && p.Ready) it->UpdateTransforms(false);
            it->UpdateCulling();
        }
        if (p.Ready) return;
        if (!p.Effect)
        {
            var model = ((BgObject*)it)->ModelResourceHandle;
            if (model == null || (byte)model->LoadState != Loaded) return;
            it->UpdateTransforms(false);
        }
        it->UpdateCulling();
        p.Ready = true;
    }

    /// <summary>Where something that moves is now; null when it stays where it was put.</summary>
    private (Vector3 At, Quaternion Turn)? Spot(Pieces all, int index, PullProp p, double clock)
    {
        if (p.On != 0 && replay.Where(p.On, clock) is { } who) return (new(who.X, p.At.Y, who.Y), p.Turn);
        if (!all.Moves.TryGetValue(index, out var moves)) return null;
        var next = Replay.First(moves, m => m.T, clock);
        var (from, turn, since) = next > 0 ? (moves[next - 1].At, moves[next - 1].Turn, moves[next - 1].T) : (p.At, p.Turn, p.From);
        if (next == moves.Count || moves[next].T - since > Glide) return (from, turn);
        var share = (float)((clock - since) / (moves[next].T - since));
        return (Vector3.Lerp(from, moves[next].At, share), Quaternion.Slerp(turn, moves[next].Turn, share));
    }

    private void Lights(double clock)
    {
        for (var i = 0; i < scene.Lights.Count; i++)
        {
            var l = scene.Lights[i];
            var on = l.From <= clock && clock < l.To;
            if (!on && lights.Remove(i, out var gone)) Remove(gone);
            if (!on || lights.ContainsKey(i) || lights.Count >= MaxLights || !l.Usable) continue;
            var it = Light.Create((LightShape)l.Shape, string.Empty);
            if (it == null || it->RenderLight == null) continue;
            lights[i] = (nint)it;
            it->Position = place(l.At);
            it->Rotation = l.Turn;
            it->Scale = l.Size;
            var r = it->RenderLight;
            r->LightFlags = (LightFlags)l.Flags;
            r->Color = l.Color;
            r->Intensity = l.Intensity;
            r->MaxRange = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Light.UnlimitedMaxRange;
            r->FalloffType = (LightFalloffType)l.Falloff;
            r->FlatLightSkewAngleDegrees = l.Skew;
            (r->FalloffFactor, r->SpotLightAngleDegrees, r->AngularFalloffDegrees) = (l.FalloffFactor, l.Spot, l.Angular);
            (r->Range, r->CharacterShadowRange, r->ShadowPlaneNear, r->ShadowPlaneFar) = (l.Range, l.ShadowRange, l.Near, l.Far);
            ((DrawObject*)it)->IsVisible = true;
            ((DrawObject*)it)->IsTransformChanged = true;
            ((DrawObject*)it)->UpdateCulling();
        }
    }

    /// <summary>Puts the recorded sky, fog and ambient light over the ones of this place. The game may calculate its own again, that is counted.</summary>
    private void Sky(double clock)
    {
        var env = EnvManager.Instance();
        if (env == null || scene.Game != game || Replay.First(scene.Env, e => e.T, clock + 1e-6) is not (var next and > 0) || scene.Env[next - 1].State.Length != sizeof(EnvState)) return;
        var now = new Span<byte>(&env->EnvState, sizeof(EnvState));
        if (written != null) { if (now.SequenceEqual(written)) skyKept++; else skyLost++; }
        if (sky == null || written != null && !now.SequenceEqual(written)) sky = now.ToArray();
        written = Mixed(sky, scene.Env[next - 1].State);
        written.CopyTo(now);
    }

    /// <summary>Takes the recorded numbers, but keeps everything that could be an address.</summary>
    internal static byte[] Mixed(byte[] here, byte[] recorded)
    {
        static bool Address(ulong v) => v >> 32 is > 0 and < 0x8000;
        var mixed = (byte[])here.Clone();
        var to = MemoryMarshal.Cast<byte, ulong>(mixed.AsSpan());
        var from = MemoryMarshal.Cast<byte, ulong>(recorded.AsSpan());
        for (var i = 0; i < to.Length; i++) if (!Address(to[i]) && !Address(from[i])) to[i] = from[i];
        return mixed;
    }

    private static void Remove(nint address)
    {
        var it = (DrawObject*)address;
        it->CleanupRender();
        it->Dtor(1);
    }

    public void Clear()
    {
        foreach (var p in models.There.Values.Concat(effects.There.Values)) Remove(p.Address);
        foreach (var l in lights.Values) Remove(l);
        models.There.Clear();
        effects.There.Clear();
        lights.Clear();
        var env = EnvManager.Instance();
        if (env != null && sky != null && written != null && new Span<byte>(&env->EnvState, sizeof(EnvState)).SequenceEqual(written)) sky.CopyTo(new Span<byte>(&env->EnvState, sizeof(EnvState)));
        sky = written = null;
    }
}
