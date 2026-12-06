using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

// Muzzle points for FA models on stand-in units (Lateralus 6 Dec 2026: "build it on a test build", after focolate's per-shot effect hooks
// broke every unit's effects). No Harmony hook. When BA builds a unit, UnitEcsBuilder.OptimizeShellSpawns turns each weapon's ShellSpawn
// Transform into an offset in the weapon's AnimationReferenceObject space (WeaponShellSpawnData.SetShellSpawnOffset). Muzzle flashes
// (WeaponShootingEffectsSystem.SpawnShotVfx) and shell starts (GetWeaponShootingPosition) both read that offset. For a listed unit we write
// its own weapon's offset once, to the barrel tip of our model; every unit has its own WeaponComponent, so the stand-in type is not touched.
// Native layout, BA 27085931: WeaponComponent +0x50 AnimationReferenceObject, +0x58 ShellSpawnsData; WeaponShellSpawnData is 0x30 bytes,
// offset at +0x08 (3 floats), _useOffset at +0x28; array data at +0x20, length at +0x18.
internal static unsafe class MuzzleOffsets
{
    // weapon id, model part name must contain all of `parts`, barrel tip in that part's local space (focolate's measured tips, ZzcMuzzle.cs 1.2.8)
    sealed class Rule{internal readonly string Unit;internal readonly int Weapon;internal readonly string[] Parts;internal readonly Vector3 Tip;
        internal Rule(string unit,int weapon,string[] parts,Vector3 tip){Unit=unit;Weapon=weapon;Parts=parts;Tip=tip;}}
    static readonly Rule[] Rules={
        new("ZZC-07 30 mm",2009045,new[]{"_faa_77c26e110b3f.fam_FAG|root/body/turret_0/weapon_0_1_2|","|recoil_0_0_"},new(-.0626f,2.2887f,1.7334f)),
        new("ZZC-07 Type 86 coax",2009053,new[]{"_faa_77c26e110b3f.fam_FAG|root/body/turret_0/weapon_0_1_2|","|weapon_0_1_2_"},new(-.2677f,2.2889f,.0891f)),
    };
    const int MaxLog=40;const float GiveUp=30f;
    static World world;static EntitySet weapons;static float nextScan;static bool off;static int logged;
    static readonly System.Collections.Generic.Dictionary<ulong,(float first,Vector3 want)> state=new();
    static readonly System.Collections.Generic.HashSet<int> ids=new();

    public static void Install()
    {
        foreach(var r in Rules)ids.Add(r.Weapon);
        MelonLogger.Msg($"FREEDOM_ARROW_MUZZLE_OFFSETS installed: no hooks; writes WeaponShellSpawnData offsets for {Rules.Length} rules (weapons {string.Join(",",ids)}) once per unit after the FA model swap");
        DiagnosticLog.Write("muzzle_offsets_installed",new{rules=Rules.Length,weapons=ids});
    }
    public static void SceneChanged(){try{if(world!=null&&!world._isDisposed)weapons?.Dispose();}catch{}world=null;weapons=null;state.Clear();}
    static ulong Key(Entity e)=>*(ulong*)&e;

    public static void LateUpdate()
    {
        if(off||!Runtime.IsApplied)return;
        float now=Time.time;if(now<nextScan)return;nextScan=now+1f;
        try
        {
            var current=ShootingSystem._gameContext;if(current==null||current._isDisposed)return;
            if(world==null||world.Pointer!=current.Pointer){SceneChanged();world=current;weapons=world.GetEntities().With<WeaponComponent>().AsSet();}
            var wa=weapons._entities;int n=System.Math.Min(weapons.Count,wa?.Length??0);
            for(int i=0;i<n&&i<8192;i++)
            {
                var e=wa[i];if(!e.IsAlive||!e.Has<WeaponComponent>())continue;
                var w=NativeEcs.Read<WeaponComponent>(e);int id=w?.WeaponInfo?.Id??0;if(!ids.Contains(id))continue;
                ulong k=Key(e);
                if(state.TryGetValue(k,out var s))
                {
                    if(float.IsNaN(s.want.x))continue;                    // not ours (other model) or given up
                    if(s.want!=Vector3.zero){Keep(w,s.want,id,now);continue;}
                    if(now-s.first>GiveUp){state[k]=(s.first,new(float.NaN,0,0));continue;}
                }
                else state[k]=(now,Vector3.zero);
                var anchor=w.AnimationReferenceObject;if(!anchor)continue;
                var tip=FindTip(anchor,id,out var rule);
                if(tip==null){continue;}                                   // model not swapped yet, or a model without a rule
                Vector3 want=Quaternion.Inverse(anchor.rotation)*(tip.Value-anchor.position);
                var before=Write(w,want);
                state[k]=(state[k].first,want);
                if(logged++<MaxLog)
                {
                    MelonLogger.Msg($"FREEDOM_ARROW_MUZZLE_OFFSETS set {rule.Unit} weapon {id}: {before.n} spawn(s), offset {Fmt(before.old)} -> {Fmt(want)} (anchor {anchor.name})");
                    DiagnosticLog.Write("muzzle_offsets_set",new{t=now,unit=rule.Unit,weapon=id,spawns=before.n,oldOffset=Fmt(before.old),oldUseOffset=before.used,newOffset=Fmt(want),anchor=anchor.name});
                }
            }
        }
        catch(System.Exception x){off=true;DiagnosticLog.Write("muzzle_offsets_failed",new{error=x.ToString(),fallback="native muzzle points"});MelonLogger.Error("FREEDOM_ARROW_MUZZLE_OFFSETS_FAILED: off for this session, native muzzle points. "+x.Message);}
    }

    // Model swaps can rebuild the unit's weapons (loadouts); put the offset back if the game reset it.
    static void Keep(WeaponComponent w,Vector3 want,int id,float now)
    {
        var (n,old,_)=Read(w);
        if(n==0||(old-want).sqrMagnitude<1e-6f)return;
        Write(w,want);
        if(logged++<MaxLog)MelonLogger.Msg($"FREEDOM_ARROW_MUZZLE_OFFSETS reset seen on weapon {id}: {Fmt(old)} -> {Fmt(want)}");
    }

    static Vector3? FindTip(Transform anchor,int id,out Rule hit)
    {
        hit=null;
        var root=anchor;for(int d=0;d<12&&root.parent;d++){root=root.parent;if(root.Find("FAM_holder"))break;}
        if(!root.Find("FAM_holder"))return null;
        foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh=f.sharedMesh;if(!mesh)continue;var name=mesh.name;
            if(name.Contains("_l1_")||name.Contains("_l2_"))continue;    // tips are measured on LOD0
            foreach(var r in Rules)
            {
                if(r.Weapon!=id)continue;bool all=true;foreach(var p in r.Parts)if(!name.Contains(p)){all=false;break;}
                if(all){hit=r;return f.transform.TransformPoint(r.Tip);}
            }
        }
        return null;
    }

    static (int n,Vector3 old,bool used) Read(WeaponComponent w)
    {
        var arr=*(System.IntPtr*)((byte*)w.Pointer+0x58);if(arr==System.IntPtr.Zero)return(0,default,false);
        int n=(int)*(long*)((byte*)arr+0x18);if(n<=0)return(0,default,false);
        var el=(byte*)arr+0x20;return(n,*(Vector3*)(el+0x8),*(el+0x28)!=0);
    }
    static (int n,Vector3 old,bool used) Write(WeaponComponent w,Vector3 want)
    {
        var r=Read(w);if(r.n==0)return r;
        var arr=*(System.IntPtr*)((byte*)w.Pointer+0x58);
        for(int i=0;i<r.n&&i<16;i++){var el=(byte*)arr+0x20+i*0x30;*(Vector3*)(el+0x8)=want;*(el+0x28)=1;}
        return r;
    }
    static string Fmt(Vector3 v)=>$"({v.x:0.###},{v.y:0.###},{v.z:0.###})";
}
