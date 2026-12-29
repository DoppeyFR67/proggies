using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace Proggies;

/// <summary>
/// Effects that belong to a character: head markers, tethers, glows. They are not in the scene like the others, so the game's own function is watched and used.
/// This is the only place with a signature of its own. When a patch moves the function, only these effects are missing.
/// </summary>
public sealed unsafe class ActorEffects : IDisposable
{
    private const string Signature = "40 53 55 56 57 48 81 EC ?? ?? ?? ?? 0F 29 B4 24 ?? ?? ?? ?? 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 84 24 ?? ?? ?? ?? 0F B6 AC 24 ?? ?? ?? ?? 0F 28 F3 49 8B F8";
    private const int MaxAlive = 4000;

    private delegate nint Create(byte* path, GameObject* caster, GameObject* target, float size, byte a, ushort b, byte c);
    private delegate nint Delete(nint effect, uint flags);

    public sealed record Living(DateTime Since, string Path, uint Caster, uint Target, Vector3 At, float Size, byte A, ushort B, byte C);

    private readonly Hook<Create>? create;
    private Hook<Delete>? delete;
    private nint deleter;
    private readonly ConcurrentQueue<(nint Effect, Living? Made)> news = new();

    /// <summary>Everything that is there right now, by address.</summary>
    public Dictionary<nint, Living> Alive { get; } = [];
    /// <summary>What appeared or disappeared since the last look. Null when it disappeared.</summary>
    public List<(nint Effect, Living? Made)> Changes { get; } = [];
    public bool Works => create != null;
    /// <summary>Markers over heads since the last time somebody took them out.</summary>
    public ConcurrentQueue<(DateTime At, uint Target, string Path)> Marks { get; } = new();

    public ActorEffects()
    {
        try
        {
            create = Plugin.Interop.HookFromSignature<Create>(Signature, OnCreate);
            create.Enable();
            Plugin.Framework.Update += Update;
        }
        catch (Exception e) { Plugin.Log.Warning(e, "effects on characters are not available in this game version"); }
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= Update;
        create?.Dispose();
        delete?.Dispose();
    }

    private nint OnCreate(byte* path, GameObject* caster, GameObject* target, float size, byte a, ushort b, byte c)
    {
        var made = create!.Original(path, caster, target, size, a, b, c);
        try
        {
            if (made != 0 && target != null && path != null && new ReadOnlySpan<byte>(path, 10).SequenceEqual("vfx/lockon"u8))
            {
                Marks.Enqueue((DateTime.UtcNow, target->EntityId, Marshal.PtrToStringUTF8((nint)path) ?? ""));
                while (Marks.Count > 200) Marks.TryDequeue(out _);
            }
            if (made != 0 && caster != null && target != null && Plugin.Config.FullReplay)
            {
                if (deleter == 0) deleter = **(nint**)made; // every effect of this kind has the same one
                news.Enqueue((made, new(DateTime.UtcNow, Marshal.PtrToStringUTF8((nint)path) ?? "", caster->EntityId, target->EntityId, target->Position, size, a, b, c)));
            }
        }
        catch (Exception e) { Plugin.Log.Error(e, "effect"); }
        return made;
    }

    private nint OnDelete(nint effect, uint flags)
    {
        news.Enqueue((effect, null));
        return delete!.Original(effect, flags);
    }

    private void Update(Dalamud.Plugin.Services.IFramework _)
    {
        try { Update(); }
        catch (Exception e) { Plugin.Log.Error(e, "effects"); }
    }

    private void Update()
    {
        WatchDeletes();
        Changes.Clear();
        while (news.TryDequeue(out var one))
        {
            if (one.Made == null) { own.Remove(one.Effect); if (!Alive.Remove(one.Effect)) continue; }
            else if (Alive.Count < MaxAlive) Alive[one.Effect] = one.Made;
            Changes.Add(one);
        }
    }

    private void WatchDeletes()
    {
        if (delete != null || deleter == 0) return;
        delete = Plugin.Interop.HookFromAddress<Delete>(deleter, OnDelete);
        delete.Enable();
        Alive.Clear(); // some may have ended unseen
    }

    /// <summary>Makes one between two characters, exactly like the game does. 0 when that is not possible.</summary>
    public nint Play(PullAttached e, GameObject* caster, GameObject* target)
    {
        if (create == null) return 0;
        nint effect;
        fixed (byte* path = System.Text.Encoding.UTF8.GetBytes(e.Path + "\0")) effect = OnCreate(path, caster, target, e.Size, e.A, e.B, e.C);
        WatchDeletes(); // without it nobody would notice when the game removes the effect by itself
        if (effect != 0) own.Add(effect);
        return effect;
    }

    private readonly HashSet<nint> own = [];

    /// <summary>Ends an effect that Play made, unless the game already did.</summary>
    public void End(nint effect)
    {
        while (news.TryPeek(out _)) Update();
        if (!own.Remove(effect) || !Alive.ContainsKey(effect) || delete == null) return;
        delete.Original(effect, 1);
        Alive.Remove(effect);
    }
}
