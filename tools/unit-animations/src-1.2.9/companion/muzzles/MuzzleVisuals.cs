using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Effects;
using Il2CppBrokenArrow.Client.Ecs.Render.Components;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;

namespace FA099bAnimationFix;

internal static partial class MuzzleVisuals
{
    private sealed class Anchor
    {
        internal Vector3 Tip, Axis, Native;
        internal bool Pod;
    }

    private sealed class Part
    {
        internal Anchor Anchor;
        internal Renderer Renderer;
        internal Transform Frame;
        internal MeshFilter Filter;
        internal Mesh Mesh;
    }

    private sealed class Parts
    {
        internal Transform Owner;
        internal int NextScan;
        internal readonly List<Part> All = new();
        internal readonly List<Renderer> Airframes = new();
    }

    private static readonly Dictionary<IntPtr,(IntPtr weapon,int barrel,int frame,Vector3 origin)> DeferredSides = new();
    private static int nextPodSweep;

    private static readonly Dictionary<int, Dictionary<string, Anchor>> Recipes = new();
    private static readonly Dictionary<(int, int), Parts> Cache = new();
    private static readonly Anchor M230 = new() { Pod = true, Tip = new(.013652f,-.374088f,1.782998f),
        Axis = Vector3.forward, Native = new(0,-.379f,2.021f) };
    private static readonly Anchor NC621 = new() { Pod = true, Tip = new(.000272f,-.162931f,2.173167f),
        Axis = Vector3.forward, Native = new(0,-.164f,2.183f) };
    private static Func<Entity, WeaponComponent> readWeapon;
    private static Func<Entity, ViewComponent> readView;
    private static Func<Entity, WarheadComponent> readWarhead;
    private delegate bool LegacyFrame(Transform owner, int weapon, out Vector3 point, out Quaternion rotation, out Transform frame);
    private static LegacyFrame legacyFrame;
    private static int nextSweep;
    private static bool warned;

    private static void Add(int id, string key, Vector3 tip, Vector3 axis)
    {
        if (!Recipes.TryGetValue(id, out var map)) Recipes.Add(id, map = new(StringComparer.Ordinal));
        map.Add(key, new Anchor { Tip = tip, Axis = axis });
    }

    private static bool IsPod(int id) => id is 2017487 or 2017550 or 2021569;
    private static bool Supports(int id) => IsPod(id) || Recipes.ContainsKey(id);

    private static bool PodAirframe(string mesh, int id)
    {
        var (prefix, hash) = id switch {
            2017487 => ("FAM_m_z20na_", "9d34f4137e70"),
            2017550 => ("FAM_m_z20naw_", "2a4ae7035417"),
            2021569 => ("FAM_m_z9t_", "60d1111b4aca"),
            _ => ("", "")
        };
        return mesh.StartsWith(prefix, StringComparison.Ordinal) &&
            (mesh.Contains("_faa_"+hash+".fam_", StringComparison.Ordinal) ||
             mesh.Contains("_faa_"+hash+"_rev.fam_", StringComparison.Ordinal));
    }

    private static Anchor Identify(Mesh mesh, int id)
    {
        if (!mesh) return null;
        string name = mesh.name;
        if (IsPod(id))
        {
            if (id == 2021569) return name == "Nexter_NC_621_pod" && mesh.vertexCount == 1063 ? NC621 : null;
            return name == "IDAP_M230" && mesh.vertexCount == 4140 ? M230 : null;
        }
        if (!name.StartsWith("FAM_", StringComparison.Ordinal) || !Recipes.TryGetValue(id, out var map)) return null;
        int tail = name.LastIndexOf('_');
        if (tail <= 4 || !int.TryParse(name.AsSpan(tail + 1), out _)) return null;
        map.TryGetValue(name.Substring(4, tail - 4), out var anchor);
        return anchor;
    }

    private static Parts Scan(Transform owner, int weapon, int now)
    {
        var group = new Parts { Owner = owner };
        bool pod = IsPod(weapon);
        foreach (var filter in owner.GetComponentsInChildren<MeshFilter>(true))
        {
            if (pod && filter.sharedMesh && PodAirframe(filter.sharedMesh.name, weapon))
            {
                var airframe = filter.GetComponentInParent<UnitPrefabRoot>(true);
                if (airframe && airframe.transform == owner) group.Airframes.Add(filter.GetComponent<Renderer>());
            }
            var anchor = Identify(filter.sharedMesh, weapon);
            if (anchor == null) continue;
            var renderer = filter.GetComponent<Renderer>();
            var model = filter.GetComponentInParent<UnitPrefabRoot>(true);
            if (model && model.transform != owner) continue;
            var frame = anchor.Pod ? filter.transform.parent : filter.transform;
            if (renderer && frame) group.All.Add(new Part { Anchor = anchor, Frame = frame, Renderer = renderer,
                Filter = filter, Mesh = filter.sharedMesh });
        }
        if (pod && group.Airframes.Count == 0) group.All.Clear();
        group.NextScan = now + (group.All.Count > 0 ? 60 : 12);
        if (now >= nextSweep)
        {
            foreach (var key in Cache.Where(p => !p.Value.Owner).Select(p => p.Key).ToArray()) Cache.Remove(key);
            nextSweep = now + 240;
        }
        return group;
    }

    private static bool Active(Renderer renderer) =>
        renderer && renderer.enabled && !renderer.forceRenderingOff && renderer.gameObject.activeInHierarchy;

    private static bool Mounted(Part part, Transform owner) =>
        part.Frame && part.Frame.IsChildOf(owner) && part.Renderer && part.Filter && part.Filter.sharedMesh == part.Mesh;

    private static bool MarkedAirframe(Parts parts) =>
        parts.Airframes.Any(r => Active(r) && r.transform.IsChildOf(parts.Owner));

    private static Part Select(Parts candidates, bool pod, Transform station, Vector3 native)
    {
        if (pod && !MarkedAirframe(candidates)) return null;
        Part best = null;
        float bestDistance = float.PositiveInfinity;
        int bestRank = -1;
        foreach (var part in candidates.All)
        {
            var renderer = part.Renderer;
            if (!Mounted(part,candidates.Owner)) continue;
            bool active = Active(renderer);
            if (!active && part.Anchor != NC621) continue;
            int rank = active ? (renderer.isVisible ? 2 : 1) : 0;
            if (pod)
            {
                // Multiple copies of the very same prefab are simultaneously active.
                // Pair this effect with the original hardpoint on the firing side.
                float distance = (part.Frame.TransformPoint(part.Anchor.Native) - native).sqrMagnitude;
                // The native pylon merger hides the original NC621 renderers.
                // Its original mount must then coincide with this shot to 25 mm.
                if (distance > (rank == 0 ? .000625f : 1f) || distance > bestDistance ||
                    (distance == bestDistance && rank <= bestRank)) continue;
                bestDistance = distance;
            }
            else
            {
                // Armed attachments can repeat a weapon ID on the same vehicle.
                // Prefer its own native station when the renderer is parented there.
                rank = rank * 2 + (station && part.Frame.IsChildOf(station) ? 1 : 0);
                if (rank < bestRank) continue;
                float distance = (part.Frame.TransformPoint(part.Anchor.Tip) - native).sqrMagnitude;
                if (rank == bestRank && distance >= bestDistance) continue;
                bestDistance = distance;
            }
            best = part;
            bestRank = rank;
        }
        return best;
    }

    internal static bool TryGetFrame(Transform root, int weaponId, Transform shootingAnchor, Vector3 nativePosition,
        out Vector3 point, out Quaternion rotation, out Transform frame)
    {
        point = default;
        rotation = Quaternion.identity;
        frame = null;
        if (!root || !Supports(weaponId)) return false;
        var candidates=GetParts(root,weaponId);
        var part = Select(candidates, IsPod(weaponId), shootingAnchor, nativePosition);
        if (part == null) return false;
        frame = part.Frame;
        point = frame.TransformPoint(part.Anchor.Tip);
        rotation = Quaternion.LookRotation(frame.TransformVector(part.Anchor.Axis), frame.TransformVector(Vector3.up));
        return true;
    }

    private static Parts GetParts(Transform root,int weaponId)
    {
        int now=Time.frameCount;
        var key=(root.GetInstanceID(),weaponId);
        if (!Cache.TryGetValue(key,out var parts) || parts.Owner!=root || now>=parts.NextScan)
            Cache[key]=parts=Scan(root,weaponId,now);
        return parts;
    }

    private static bool PodFrame(Transform root,int id,WeaponComponent weapon,int barrel,
        out Vector3 point,out Quaternion rotation,out Transform frame)
    {
        point=default; rotation=Quaternion.identity; frame=null;
        if (!root || weapon?.ShellSpawnsData?.Length!=2 || barrel<0 || barrel>1) return false;
        var data=weapon.ShellSpawnsData;
        if (data[0]==null || data[1]==null) return false;
        float a=root.InverseTransformPoint(data[barrel].GetShellSpawnPosition(ref weapon)).x;
        float b=root.InverseTransformPoint(data[1-barrel].GetShellSpawnPosition(ref weapon)).x;
        if (Mathf.Abs(a-b)<1.5f) return false;
        // Network interpolation and banking move the visual airframe relative to
        // the physics origin. Compare lateral order in the same owner space.
        // The two independent native descriptors and both actual mounted models
        // have to be present before this pairing can be applied.
        Part left=null,right=null;
        float minimum=float.MaxValue,maximum=float.MinValue;
        var parts=GetParts(root,id);
        if (!MarkedAirframe(parts)) return false;
        foreach (var p in parts.All)
        {
            if (!Mounted(p,root) || (!Active(p.Renderer) && p.Anchor!=NC621)) continue;
            float x=root.InverseTransformPoint(p.Frame.TransformPoint(p.Anchor.Native)).x;
            if (x<minimum) {minimum=x;left=p;}
            if (x>maximum) {maximum=x;right=p;}
        }
        if (left==null || right==null || maximum-minimum<1.5f) return false;
        Part side=a<b?left:right;
        frame=side.Frame;
        point=frame.TransformPoint(side.Anchor.Tip);
        rotation=Quaternion.LookRotation(frame.TransformVector(side.Anchor.Axis),frame.TransformVector(Vector3.up));
        return true;
    }

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        LoadRecipes();
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic;
        var reader = AccessTools.TypeByName("FAUnitAnimations.RotorMotion")?.GetMethod("ReadComponent", all | BindingFlags.Static);
        if (reader == null) throw new MissingMethodException("FAUnitAnimations.RotorMotion.ReadComponent");
        readWeapon = reader.MakeGenericMethod(typeof(WeaponComponent)).CreateDelegate<Func<Entity, WeaponComponent>>();
        readView = reader.MakeGenericMethod(typeof(ViewComponent)).CreateDelegate<Func<Entity, ViewComponent>>();
        readWarhead = reader.MakeGenericMethod(typeof(WarheadComponent)).CreateDelegate<Func<Entity, WarheadComponent>>();
        var previous = AccessTools.TypeByName("FAUnitAnimations.ZzcMuzzle")?.GetMethod("TryGetFrame", all | BindingFlags.Static);
        if (previous != null) legacyFrame = previous.CreateDelegate<LegacyFrame>();
        if (!ScopedFlash.Install(harmony, ResolveFlash))
            throw new MissingMethodException("Compatible FA shot callback not found.");
        MelonLogger.Msg("FA099B_MUZZLE_READY scoped=true weapons=" + Recipes.Count + " pods=3");
    }

    private static void Report(Exception ex)
    {
        if (warned) return;
        warned = true;
        MelonLogger.Warning("FA muzzle visual callback: " + ex);
    }

    private static bool ResolveFlash(WeaponComponent weapon, Transform owner, Transform station,
        Vector3 captured, IntPtr closure, Vector3 native,
        out Vector3 point, out Quaternion rotation, out Transform frame)
    {
        point = default;
        rotation = Quaternion.identity;
        frame = null;
        int id = weapon.WeaponInfo?.Id ?? 0;
        if (!Supports(id)) return false;
        // Let the main driver own every exact match it already handles.
        if (legacyFrame != null && legacyFrame(owner, id, out _, out _, out _)) return false;
        if (!IsPod(id)) return TryGetFrame(owner, id, station, native, out point, out rotation, out frame);
        int now = Time.frameCount;
        if (now >= nextPodSweep)
        {
            foreach (var key in DeferredSides.Where(p => now-p.Value.frame > 120).Select(p => p.Key).ToArray())
                DeferredSides.Remove(key);
            nextPodSweep = now + 120;
        }
        int barrel;
        if (DeferredSides.TryGetValue(closure, out var old) && old.weapon == weapon.Pointer &&
            now-old.frame <= 12 && (old.origin-captured).sqrMagnitude < .000001f)
            barrel = old.barrel;
        else if (!NearestDescriptor(weapon, native, out _, out barrel) &&
                 !NearestDescriptor(weapon, captured, out _, out barrel))
            return false;
        if (!PodFrame(owner, id, weapon, barrel, out point, out rotation, out frame)) return false;
        DeferredSides[closure] = (weapon.Pointer, barrel, now, captured);
        return true;
    }

    private sealed class Flight
    {
        internal VfxHandler Effect;
        internal Transform Visual, Source;
        internal int Version, BornFrame;
        internal Vector3 Launch, Displacement, PreviousNative, PreviousOutput;
        internal float JoinDistance;
    }

    private static readonly Dictionary<IntPtr, Flight> Flights = new();
    private static readonly Dictionary<Entity,int> Pending = new();
    private static readonly List<Entity> Work = new();
    private static readonly List<IntPtr> Expired = new();
    private static EntitySet newWarheads;
    private static IntPtr worldPointer;

    private static bool PreviousWeapon(int id) => id is 2009045 or 2009053 or 2010323 or 2010331
        or 2019882 or 2011219 or 2011227 or 2011245 or 2011253;

    private static bool NearestDescriptor(WeaponComponent weapon,Vector3 spawn,out Vector3 world,out int barrel)
    {
        world=default; barrel=-1;
        var entries=weapon?.ShellSpawnsData;
        if (entries==null) return false;
        float best=float.MaxValue,second=float.MaxValue;
        for (int i=0;i<entries.Length;i++)
        {
            var entry=entries[i];
            if (entry==null) continue;
            Vector3 candidate=entry.GetShellSpawnPosition(ref weapon);
            float distance=Vector3.Distance(candidate,spawn);
            if (distance<best) { second=best; best=distance; world=candidate; barrel=i; }
            else if (distance<second) second=distance;
        }
        return best<5f && second-best>.75f;
    }

    private static bool TrackWarhead(Entity entity, WarheadComponent w)
    {
        if (w == null) return true;
        int id = w.WeaponInfo?.Id ?? 0;
        if (id == 0) return false;
        if (!Supports(id) && !PreviousWeapon(id)) return true;
        var h = w.TracerVfxHandler;
        if (h == null || h.IsDestroyed || h.IsFree || h.IsCooled ||
            !h.Transform || !h.Transform.gameObject.activeInHierarchy) return false;
        if (Flights.TryGetValue(h.Pointer, out var old) && old.Version == h.Version) return true;
        // This pooled effect follows a projectile VFX_point. Never displace the
        // projectile, the weapon's real shell transform, or any ancestor of them.
        var visual = h.Transform;
        var source = h._parentAttached;
        if (!source || source.IsChildOf(visual) || !w.ShooterWeapon.IsAlive) return true;
        if (!entity.Has<ViewComponent>()) return false;
        var projectile = readView(entity)?.gameObject;
        if (!projectile || !source.IsChildOf(projectile.transform) || projectile.transform.IsChildOf(visual)) return true;
        var weapon = readWeapon(w.ShooterWeapon);
        var station = weapon?.AnimationReferenceObject;
        var owner = station ? station.GetComponentInParent<UnitPrefabRoot>(true) : null;
        if (!owner && w.Shooter.Entity.IsAlive)
        {
            var view = readView(w.Shooter.Entity)?.gameObject;
            if (view) owner = view.GetComponentInChildren<UnitPrefabRoot>(true);
        }
        if (!owner) return false;
        Vector3 native = w.SpawnPosition;
        if (!TryGetFrame(owner.transform, id, station, native, out var tip, out _, out _) &&
            !(IsPod(id) && NearestDescriptor(weapon,native,out var present,out var barrel) &&
              (PodFrame(owner.transform,id,weapon,barrel,out tip,out _,out _) ||
               TryGetFrame(owner.transform,id,station,present,out tip,out _,out _))) &&
            !(PreviousWeapon(id) && legacyFrame != null && legacyFrame(owner.transform,id,out tip,out _,out _))) return true;
        Vector3 current = visual.position;
        float originalGap = Vector3.Distance(native,tip);
        float join = Mathf.Clamp(8f + 2f * originalGap, 12f, 40f);
        // The native tracer graph sometimes starts two metres behind SpawnPosition.
        // Treat that measured visual start as the origin only during emission.
        float traveled = Vector3.Distance(current,native);
        if (traveled >= join) return true;
        Vector3 from = traveled <= 2.5f ? current : native;
        var flight = new Flight { Effect=h,Visual=visual,Source=source,Version=h.Version,BornFrame=Time.frameCount,
            Launch=from,Displacement=tip-from,JoinDistance=join,PreviousNative=current,PreviousOutput=current };
        Flights[h.Pointer]=flight;
        UpdateFlight(flight);
        return true;
    }

    private static bool UpdateFlight(Flight f)
    {
        var h=f.Effect;
        if (h==null || h.Version!=f.Version || h.IsDestroyed || h.IsFree || h.IsCooled ||
            !f.Source || h._parentAttached!=f.Source || !f.Visual || h.Transform!=f.Visual ||
            !f.Visual.gameObject.activeInHierarchy) return false;
        Vector3 native=h.Transform.position;
        if ((native-f.PreviousOutput).sqrMagnitude <= .00000001f) native=f.PreviousNative;
        float progress=Mathf.Clamp01(Vector3.Distance(native,f.Launch)/f.JoinDistance);
        float remaining=1f-progress*progress*(3f-2f*progress);
        Vector3 point=native+remaining*f.Displacement;
        h.Transform.position=point;
        f.PreviousNative=native;
        f.PreviousOutput=point;
        return progress<1f;
    }

    internal static void UpdateTracers()
    {
        if (readWarhead==null) return;
        try
        {
            var game=GameController.Instance;
            var world=game?.IsEnabledEcs==true ? game.GameContext : null;
            IntPtr pointer=world?.Pointer ?? IntPtr.Zero;
            if (pointer!=worldPointer)
            {
                if (worldPointer!=IntPtr.Zero) { DeferredSides.Clear(); Cache.Clear(); }
                var previous=newWarheads;
                newWarheads=null;
                worldPointer=pointer;
                Flights.Clear();
                Pending.Clear();
                previous?.Dispose();
            }
            if (world==null) return;
            newWarheads ??= world.GetEntities().WhenAdded<WarheadComponent>().AsSet();
            // A reactive query yields only rounds created since Complete().
            if (newWarheads.Count>0)
            {
                foreach (var entity in newWarheads.GetEntities().ToArray()) Pending[entity]=Time.frameCount+3;
                newWarheads.Complete();
            }
            Work.Clear();
            foreach (var item in Pending)
                if (!item.Key.IsAlive || TrackWarhead(item.Key,readWarhead(item.Key)) || Time.frameCount>=item.Value) Work.Add(item.Key);
            foreach (var key in Work) Pending.Remove(key);
            Expired.Clear();
            foreach (var item in Flights)
                if (Time.frameCount-item.Value.BornFrame>120 || !UpdateFlight(item.Value)) Expired.Add(item.Key);
            foreach (var key in Expired) Flights.Remove(key);
        }
        catch (Exception ex) { Report(ex); }
    }
}
