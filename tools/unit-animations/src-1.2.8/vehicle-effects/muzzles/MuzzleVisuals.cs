using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Animations;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Effects;
using Il2CppBrokenArrow.Client.Ecs.Effects.Systems;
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
    }

    private sealed class Parts
    {
        internal Transform Owner;
        internal int NextScan;
        internal readonly List<Part> All = new();
    }

    private sealed class Shot
    {
        internal Transform Owner, Station;
        internal int Weapon;
        internal WeaponsVfxContainer Container;
        internal GameObject Prefab;
        internal Vector3 CapturedPoint;
        internal bool HasCapturedPoint;
        internal PodVolley Volley;
        internal IntPtr Closure;
    }

    private sealed class PodVolley
    {
        internal WeaponComponent Weapon;
        internal int[] Barrels;
        internal int Next, Frame;
    }
    private static readonly Dictionary<IntPtr,PodVolley> Volleys = new();
    private static readonly Dictionary<IntPtr,PodVolley> DeferredVolleys = new();
    private static readonly Dictionary<IntPtr,(IntPtr weapon,int barrel,int frame,Vector3 origin)> DeferredSides = new();
    private static int nextPodSweep;
    [ThreadStatic] private static VfxHandler playing;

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
    private static PropertyInfo closure, container, component, station, origin;
    private static int nextSweep;
    private static bool warned;
    [ThreadStatic] private static Shot shot;

    private static void Add(int id, string key, Vector3 tip, Vector3 axis)
    {
        if (!Recipes.TryGetValue(id, out var map)) Recipes.Add(id, map = new(StringComparer.Ordinal));
        var anchor = new Anchor { Tip = tip, Axis = axis };
        map.Add(key, anchor);
        // The combined Type 99 meshes retain the same barrel and frame names.
        // Their file suffix changes because the wheel and hull bindings are composed.
        if (key.StartsWith("m_ztz99b_", StringComparison.Ordinal) ||
            key.StartsWith("m_ztz99g_", StringComparison.Ordinal))
            map.Add(key.Replace(".fam_", "_rev.fam_", StringComparison.Ordinal), anchor);
    }

    private static bool IsPod(int id) => id is 2017487 or 2017550 or 2021569;
    private static bool Supports(int id) => IsPod(id) || Recipes.ContainsKey(id);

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
        foreach (var filter in owner.GetComponentsInChildren<MeshFilter>(true))
        {
            var anchor = Identify(filter.sharedMesh, weapon);
            if (anchor == null) continue;
            var renderer = filter.GetComponent<Renderer>();
            var model = filter.GetComponentInParent<UnitPrefabRoot>(true);
            if (model && model.transform != owner) continue;
            var frame = anchor.Pod ? filter.transform.parent : filter.transform;
            if (renderer && frame) group.All.Add(new Part { Anchor = anchor, Frame = frame, Renderer = renderer });
        }
        group.NextScan = now + (group.All.Count > 0 ? 60 : 12);
        if (now >= nextSweep)
        {
            foreach (var key in Cache.Where(p => !p.Value.Owner).Select(p => p.Key).ToArray()) Cache.Remove(key);
            nextSweep = now + 240;
        }
        return group;
    }

    private static Part Select(Parts candidates, bool pod, Transform station, Vector3 native)
    {
        Part best = null;
        float bestDistance = float.PositiveInfinity;
        int bestRank = -1;
        foreach (var part in candidates.All)
        {
            var renderer = part.Renderer;
            if (!part.Frame || !renderer) continue;
            bool active = renderer.gameObject.activeInHierarchy;
            if (!pod && !active) continue;
            int rank = active && renderer.enabled && !renderer.forceRenderingOff ? (renderer.isVisible ? 2 : 1) : 0;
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
        foreach (var p in GetParts(root,id).All)
        {
            if (!p.Frame || !p.Renderer) continue;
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
        var effects = typeof(WeaponShootingEffectsSystem);
        var display = effects.GetNestedTypes(all).Single(t => t.GetProperty("weaponCom")?.PropertyType == typeof(WeaponComponent)
            && t.GetProperty("effectSpawnPosition")?.PropertyType == typeof(Vector3)
            && t.GetProperty("animationContainerObject")?.PropertyType == typeof(Transform));
        var machine = display.GetNestedTypes(all).Single(t => t.GetProperty("__4__this")?.PropertyType == display &&
            t.GetProperty("vfxContainer")?.PropertyType == typeof(WeaponsVfxContainer) && t.GetMethod("MoveNext") != null);
        closure = machine.GetProperty("__4__this");
        container = machine.GetProperty("vfxContainer");
        component = display.GetProperty("weaponCom");
        station = display.GetProperty("animationContainerObject");
        origin = display.GetProperty("effectSpawnPosition");
        var type = typeof(MuzzleVisuals);
        var enter = type.GetMethod(nameof(Enter), all | BindingFlags.Static).MakeGenericMethod(machine);
        var leave = new HarmonyMethod(type, nameof(Leave));
        harmony.Patch(effects.GetMethod("SpawnShotVfx"), prefix: new HarmonyMethod(type, nameof(Request)), finalizer: leave);
        harmony.Patch(machine.GetMethod("MoveNext"), prefix: new HarmonyMethod(enter), finalizer: leave);
        var place = new HarmonyMethod(type, nameof(Place)) { priority = Priority.Low };
        var beginPlay = new HarmonyMethod(type, nameof(BeginPlay));
        var endPlay = new HarmonyMethod(type, nameof(EndPlay));
        harmony.Patch(typeof(VfxHandler).GetMethod("Play"), prefix:beginPlay, postfix:place, finalizer:endPlay);
        harmony.Patch(typeof(VfxHandler).GetMethod("PlayWithLocalPoint"), prefix:beginPlay, postfix:place, finalizer:endPlay);
        harmony.Patch(typeof(ProjectileSpawnerHelper).GetMethod("AddVfx"), postfix: new HarmonyMethod(type, nameof(AfterWarheadVfx)));
        harmony.Patch(typeof(VfxHandler).GetMethod("AutoUpdateTransform"), postfix: new HarmonyMethod(type, nameof(FollowTracer)));
        MelonLogger.Msg("FA099B_MUZZLE_READY weapons=" + Recipes.Count + " pods=3");
    }

    private static void Report(Exception ex)
    {
        if (warned) return;
        warned = true;
        MelonLogger.Warning("FA muzzle visual callback: " + ex);
    }

    private static void Leave(Shot __state) => shot = __state;

    private static void SweepPods()
    {
        int now=Time.frameCount;
        if (now<nextPodSweep) return;
        foreach (var key in Volleys.Where(p=>now-p.Value.Frame>120).Select(p=>p.Key).ToArray()) Volleys.Remove(key);
        foreach (var key in DeferredVolleys.Where(p=>now-p.Value.Frame>120).Select(p=>p.Key).ToArray()) DeferredVolleys.Remove(key);
        foreach (var key in DeferredSides.Where(p=>now-p.Value.frame>120).Select(p=>p.Key).ToArray()) DeferredSides.Remove(key);
        nextPodSweep=now+120;
    }

    private static void Request(ref Entity __0, ref Entity __1, AmmunitionVFXPreset __2, ref ShootEventComponent __3, out Shot __state)
    {
        __state = shot;
        shot = null;
        try
        {
            if (!__2 || !__2.AmmunitionCollection || !__2.AmmunitionCollection.Shot) return;
            var w = readWeapon(__1);
            int id = w?.WeaponInfo?.Id ?? 0;
            if (!Supports(id)) return;
            var at = w.AnimationReferenceObject;
            var root = at ? at.GetComponentInParent<UnitPrefabRoot>(true) : null;
            if (!root)
            {
                var view = readView(__0)?.gameObject;
                if (view) root = view.GetComponentInChildren<UnitPrefabRoot>(true);
            }
            if (root) shot = new Shot { Owner = root.transform, Station = at, Weapon = id, Prefab = __2.AmmunitionCollection.Shot };
            if (shot!=null && IsPod(id) && __3.ShellSpawnNums!=null)
            {
                var numbers=__3.ShellSpawnNums.ToArray();
                if (numbers.Length>0)
                {
                    SweepPods();
                    shot.Volley=new PodVolley { Weapon=w, Barrels=numbers, Frame=Time.frameCount };
                    Volleys[w.Pointer]=shot.Volley;
                }
            }
        }
        catch (Exception ex) { Report(ex); }
    }

    private static void Enter<T>(T __instance, out Shot __state)
    {
        __state = shot;
        shot = null;
        try
        {
            var capture = closure.GetValue(__instance);
            if (capture == null) return;
            var w = (WeaponComponent)component.GetValue(capture);
            int id = w?.WeaponInfo?.Id ?? 0;
            if (!Supports(id)) return;
            var at = (Transform)station.GetValue(capture);
            if (!at) at = w.AnimationReferenceObject;
            var root = at ? at.GetComponentInParent<UnitPrefabRoot>(true) : null;
            var fx = (WeaponsVfxContainer)container.GetValue(__instance);
            if (root && fx != null) shot = new Shot { Owner = root.transform, Station = at, Weapon = id, Container = fx,
                CapturedPoint = (Vector3)origin.GetValue(capture), HasCapturedPoint = true };
            if (shot!=null && IsPod(id) && capture is Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase native)
            {
                SweepPods();
                shot.Closure=native.Pointer;
                PodVolley volley=__state?.Volley;
                if (volley==null && DeferredVolleys.TryGetValue(native.Pointer,out var prior) && prior.Weapon.Pointer==w.Pointer)
                    volley=prior;
                if (volley==null) Volleys.TryGetValue(w.Pointer,out volley);
                // The shipped IL2CPP game inlines the outer SpawnShotVfx request
                // on the normal dual-pod path; the async closure retains w itself.
                if ((volley==null || Time.frameCount-volley.Frame>=120) && w.ShellSpawnsData?.Length==2)
                    volley=Volleys[w.Pointer]=new PodVolley {Weapon=w,Barrels=new[]{0,1},Frame=Time.frameCount};
                if (volley!=null && volley.Weapon.Pointer==w.Pointer && Time.frameCount-volley.Frame<120)
                {
                    DeferredVolleys[native.Pointer]=volley;
                    shot.Volley=volley;
                }
            }
        }
        catch (Exception ex) { Report(ex); }
    }

    private static void BeginPlay(VfxHandler __instance,out VfxHandler __state)
    {
        __state=playing;
        playing=__instance;
    }

    private static void EndPlay(VfxHandler __state) => playing=__state;

    private static bool PodLocation(Shot shot, Vector3 originalEffect, out Vector3 world,out int barrel)
    {
        world=default;
        barrel=-1;
        var volley=shot.Volley;
        if (volley==null || volley.Barrels.Length==0) return false;
        var weapon=volley.Weapon;
        var entries=weapon.ShellSpawnsData;
        if (entries==null || entries.Length==0) return false;
        if (shot.Closure!=IntPtr.Zero && DeferredSides.TryGetValue(shot.Closure,out var remembered) &&
            remembered.weapon==weapon.Pointer && Time.frameCount-remembered.frame<=12 &&
            (remembered.origin-shot.CapturedPoint).sqrMagnitude<.000001f &&
            remembered.barrel>=0 && remembered.barrel<entries.Length)
        {
            barrel=remembered.barrel;
            world=entries[barrel].GetShellSpawnPosition(ref weapon);
            return true;
        }
        int cursor=volley.Next % volley.Barrels.Length;
        int choice=cursor;
        // The original local effect can be several metres behind the helicopter.
        // Its lateral coordinate still identifies the side on most bursts. At
        // the common centre transform the actual shoot-event order is decisive.
        float first=float.MaxValue, second=float.MaxValue;
        int nearest=-1, nearestBarrel=-1;
        for (int i=0;i<volley.Barrels.Length;i++)
        {
            int index=volley.Barrels[i];
            if (index<0 || index>=entries.Length || entries[index]==null) continue;
            float distance=Vector3.Distance(originalEffect,entries[index].GetShellSpawnPosition(ref weapon));
            if (distance<first)
            {
                if (index!=nearestBarrel) second=first;
                first=distance; nearest=i; nearestBarrel=index;
            }
            else if (index!=nearestBarrel && distance<second) second=distance;
        }
        if (nearest<0) return false;
        if (second-first>.75f) choice=nearest;
        else if (shot.HasCapturedPoint && volley.Barrels.Length==2 && entries.Length==2)
        {
            float d0=Vector3.Distance(shot.CapturedPoint,entries[volley.Barrels[0]].GetShellSpawnPosition(ref weapon));
            float d1=Vector3.Distance(shot.CapturedPoint,entries[volley.Barrels[1]].GetShellSpawnPosition(ref weapon));
            if (Mathf.Abs(d0-d1)>.5f) choice=d0<d1?0:1;
        }
        barrel=volley.Barrels[choice];
        if (barrel<0 || barrel>=entries.Length || entries[barrel]==null) return false;
        world=entries[barrel].GetShellSpawnPosition(ref weapon);
        volley.Next=(choice+1)%volley.Barrels.Length;
        if (shot.Closure!=IntPtr.Zero)
        {
            DeferredSides[shot.Closure]=(weapon.Pointer,barrel,Time.frameCount,shot.CapturedPoint);
        }
        return true;
    }

    private static void Place(VfxHandler __instance,VfxHandler __state)
    {
        var s = shot;
        if (s == null || __instance == null || __state?.Pointer==__instance.Pointer) return;
        try
        {
            var prefab = __instance.Prefab;
            var effect = __instance.Transform;
            if (!prefab || !effect) return;
            if (s.Container != null)
            {
                if (s.Container.VfxHandler?.Pointer != __instance.Pointer && s.Container.Prefab != prefab) return;
            }
            else if (s.Prefab != prefab) return;
            var native=effect.position;
            Vector3 point=default; Quaternion rotation=default; Transform frame=null;
            if (IsPod(s.Weapon) && PodLocation(s,native,out var actual,out int barrel))
            {
                native=actual;
                PodFrame(s.Owner,s.Weapon,s.Volley.Weapon,barrel,out point,out rotation,out frame);
            }
            if (!frame && !TryGetFrame(s.Owner, s.Weapon, s.Station, native, out point, out rotation, out frame) &&
                !(s.HasCapturedPoint && IsPod(s.Weapon) &&
                  TryGetFrame(s.Owner, s.Weapon, s.Station, s.CapturedPoint, out point, out rotation, out frame))) return;
            effect.SetPositionAndRotation(point, rotation);
            if (!__instance._parentAttached) return;
            // Native AutoUpdateTransform rotates this displacement in world units.
            __instance._parentAttached = frame;
            __instance._parentAttachedOffset = Quaternion.Inverse(frame.rotation) * (point - frame.position);
            __instance._parentOverrideRotation = Quaternion.Inverse(frame.rotation) * rotation;
            __instance._parentLocalOffset = true;
        }
        catch (Exception ex) { Report(ex); }
    }

    private sealed class Flight
    {
        internal VfxHandler Effect;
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

    private static bool TrackWarhead(WarheadComponent w)
    {
        if (w == null) return true;
        int id = w.WeaponInfo?.Id ?? 0;
        if (id == 0) return false;
        if (!Supports(id) && !PreviousWeapon(id)) return true;
        var h = w.TracerVfxHandler;
        if (h == null || !h.Transform || !h.Transform.gameObject.activeInHierarchy) return false;
        if (Flights.TryGetValue(h.Pointer, out var old) && old.Version == h.Version) return true;
        // This pooled effect follows a projectile VFX_point. Never displace the
        // projectile, the weapon's real shell transform, or any ancestor of them.
        var visual = h.Transform;
        var source = h._parentAttached;
        if (!source || source.IsChildOf(visual) || !w.ShooterWeapon.IsAlive) return true;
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
        var flight = new Flight { Effect=h,Version=h.Version,BornFrame=Time.frameCount,
            Launch=from,Displacement=tip-from,JoinDistance=join,PreviousNative=current,PreviousOutput=current };
        Flights[h.Pointer]=flight;
        UpdateFlight(flight);
        return true;
    }

    private static void AfterWarheadVfx(ref WarheadComponent __0)
    {
        try { TrackWarhead(__0); }
        catch (Exception ex) { Report(ex); }
    }

    private static bool UpdateFlight(Flight f)
    {
        var h=f.Effect;
        if (h==null || h.Version!=f.Version || !h.Transform || !h.Transform.gameObject.activeInHierarchy) return false;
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

    private static void FollowTracer(VfxHandler __instance)
    {
        if (__instance==null || !Flights.TryGetValue(__instance.Pointer,out var flight)) return;
        try { if (!UpdateFlight(flight)) Flights.Remove(__instance.Pointer); }
        catch (Exception ex) { Flights.Remove(__instance.Pointer); Report(ex); }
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
                if (worldPointer!=IntPtr.Zero) { Volleys.Clear(); DeferredVolleys.Clear(); DeferredSides.Clear(); }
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
            // The IL2CPP wrapper can inline AddVfx, so the ECS event is also observed.
            if (newWarheads.Count>0)
            {
                foreach (var entity in newWarheads.GetEntities().ToArray()) Pending[entity]=Time.frameCount+3;
                newWarheads.Complete();
            }
            Work.Clear();
            foreach (var item in Pending)
                if (!item.Key.IsAlive || TrackWarhead(readWarhead(item.Key)) || Time.frameCount>=item.Value) Work.Add(item.Key);
            foreach (var key in Work) Pending.Remove(key);
            Expired.Clear();
            foreach (var item in Flights)
                if (Time.frameCount-item.Value.BornFrame>120 || !UpdateFlight(item.Value)) Expired.Add(item.Key);
            foreach (var key in Expired) Flights.Remove(key);
        }
        catch (Exception ex) { Report(ex); }
    }
}
