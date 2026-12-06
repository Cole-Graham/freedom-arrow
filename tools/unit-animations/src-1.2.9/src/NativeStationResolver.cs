using System;
using System.Collections.Generic;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppBrokenArrow.Client.Ecs.Selection;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using UnityEngine;

namespace FAUnitAnimations;

internal static class NativeStationResolver
{
    private static readonly Dictionary<int,UnitModelInfo> Built = new();
    private static readonly List<int> Expired = new();
    private static int captures;
    internal static event Action<GameObject> Changed;
    private static readonly Dictionary<int,(Transform Root,int Gun,int Alternate,float Expire)> AwaitingGun=new();
    private static readonly List<int> VisitedGuns=new();
    private static float checkGunsAfter;

    internal static void RefreshPending()
    {
        if(AwaitingGun.Count==0 || Time.unscaledTime<checkGunsAfter)return;
        checkGunsAfter=Time.unscaledTime+.2f;
        VisitedGuns.Clear();
        VisitedGuns.AddRange(AwaitingGun.Keys);
        foreach(int key in VisitedGuns){
            var item=AwaitingGun[key];
            if(!item.Root || PivotDriver.IsArmory(item.Root) || Time.unscaledTime>item.Expire){AwaitingGun.Remove(key);continue;}
            if(!RegisteredPitch(item.Root,item.Gun,item.Alternate))continue;
            AwaitingGun.Remove(key);
            Changed?.Invoke(item.Root.gameObject);
        }
    }

    internal static EntityBinder BinderFor(Transform root)
    {
        return root && Built.TryGetValue(root.gameObject.GetInstanceID(),out var info) &&
            info.PrefabRootScript && info.PrefabRootScript.transform==root ? info.EntityBinder : null;
    }

    internal static bool SameChannel(string a,string b)
    {
        if(a==b)return true;
        var x=a.Split('_');var y=b.Split('_');
        return x.Length>1 && y.Length>1 && x[0]==y[0] && x[1]==y[1] &&
               (x[0]=="weapon" || x[0]=="recoil") && int.TryParse(x[1],out _);
    }

    internal static Transform Member(Transform parent,string path)
    {
        if(!parent || string.IsNullOrEmpty(path) || path[0]=='/')return null;
        var exact=parent.Find(path);
        if(exact)return exact;
        int split=path.LastIndexOf('/');
        if(split>=0){parent=parent.Find(path.Substring(0,split));path=path.Substring(split+1);}
        if(!parent)return null;
        Transform only=null;
        for(int i=0;i<parent.childCount;i++){
            var child=parent.GetChild(i);
            if(!SameChannel(child.name,path))continue;
            if(only)return null; // Multiple genuine stations require an explicit path.
            only=child;
        }
        return only;
    }

    internal static bool HasTurret(Transform root,int id)
    {
        if(!root || !Built.TryGetValue(root.gameObject.GetInstanceID(),out var info) ||
           !info.PrefabRootScript || info.PrefabRootScript.transform!=root || info.Turrets==null)return false;
        foreach(var pair in info.Turrets)
            if(pair!=null && pair.Item1!=null && pair.Item1.Id==id && pair.Item2 &&
               pair.Item2.transform.IsChildOf(root))return true;
        return false;
    }

    internal static List<Transform> TurretRoots(Transform root,int id)
    {
        var roots=new List<Transform>();
        if(!root || !Built.TryGetValue(root.gameObject.GetInstanceID(),out var info) ||
           !info.PrefabRootScript || info.PrefabRootScript.transform!=root || info.Turrets==null)return roots;
        foreach(var pair in info.Turrets)
        {
            if(pair==null || pair.Item1?.Id!=id || !pair.Item2)continue;
            var pivot=pair.Item2.transform;
            if(pivot.IsChildOf(root) && !roots.Contains(pivot))roots.Add(pivot);
        }
        return roots;
    }

    internal static void BeforeAnimationInit(UnitModelInfo __0)
    {
        if(H.AnimInit.Off)return;
        try{Capture(__0);}catch(System.Exception error){H.AnimInit.Fail(error);}
    }

    internal static void Capture(UnitModelInfo model)
    {
        if(model==null || !model.PrefabRootScript)return;
        StationBindPose.Capture(model);
        Built[model.PrefabRootScript.gameObject.GetInstanceID()]=model;
        Changed?.Invoke(model.PrefabRootScript.gameObject);
        if(++captures%128!=0)return;
        foreach(var pair in Built)
            if(pair.Value==null || !pair.Value.PrefabRootScript)Expired.Add(pair.Key);
        foreach(int key in Expired)Built.Remove(key);
        Expired.Clear();
    }

    // A path can carry a slot or an exact FA turret id when a particular loadout
    // requires it. Existing four-field FAG tags are accepted verbatim.
    internal static bool TryFind(Transform root,string path,Vector3 anchor,out Transform result)
    {
        result=null;
        if(!root || string.IsNullOrEmpty(path))return false;
        int id=-1,alternateId=-1,slot=-1;
        int sep=path.IndexOf(';');
        bool targeted=sep>0;
        if(targeted)
        {
            var selector=path.Substring(0,sep);
            if(selector.StartsWith("id=",StringComparison.Ordinal) && int.TryParse(selector.Substring(3),out id)){}
            else if(selector.StartsWith("ids=",StringComparison.Ordinal))
            {
                var values=selector.Substring(4).Split(',');
                if(values.Length!=2 || !int.TryParse(values[0],out id) || !int.TryParse(values[1],out alternateId))return true;
            }
            else if(selector.StartsWith("slot=",StringComparison.Ordinal) && int.TryParse(selector.Substring(5),out slot)){}
            else return true;
            path=path.Substring(sep+1);
        }
        string[] names=path.Split('/');
        int baseIndex=Array.FindIndex(names,n=>n.StartsWith("turret_",StringComparison.Ordinal));
        if(baseIndex<0)return targeted;
        // ZBD-86G and both recon entries share the same FAM. Their primary
        // gun is always in runtime slot zero, but the G uses a separate ID.
        // The BMP and SPG donors both have a live "turret_0/weapon_0".
        // Use the prefab's actual primary station, as the game does for shells.
        bool type86=id==2010888;
        // The released K200 tag predates selectors. Its calibrated attachment
        // point identifies this shared M2/Mk19 recipe in all four mesh files.
        bool k200=!targeted && (anchor-new Vector3(.660f,2.190f,.740f)).sqrMagnitude<.000001f;
        if((type86 || k200) && path=="root/body/turret_0/weapon_0"){
            int gun=type86?2010887:18;
            int alternative=type86?2011271:21;
            var live=RegisteredPitch(root,gun,alternative);
            if(live){result=live;return true;}
            if(!PivotDriver.IsArmory(root))
                AwaitingGun.TryAdd(root.GetInstanceID(),(root,gun,alternative,Time.unscaledTime+30f));
            var prefab=root.GetComponent<UnitPrefabRoot>();
            if(prefab && prefab.MainTurrets!=null &&
                prefab.MainTurrets.TryGetValue(0,out var main) && main){
                var point=Member(main.transform,"weapon_0");
                if(point && point.IsChildOf(root)){result=point;return true;}
            }
            if(type86)alternateId=3000011;
        }
        var origin=root.TransformPoint(anchor);
        Transform best=null;
        float bestDistance=float.MaxValue;
        var seen=new HashSet<int>();
        void Visit(UnitPrefabTurretInfo station,int turretId)
        {
            if(!station || !station.transform.IsChildOf(root) || !seen.Add(station.GetInstanceID()))return;
            if((id<0 || id==turretId || (alternateId>=0 && alternateId==turretId)) && (slot<0 || station.TurretIndex==slot))
            {
                var mount=station.transform;
                // Match the inner cupola first when the path contains nested turrets.
                for(int i=baseIndex;i<names.Length;i++)
                {
                    if(names[i]!=mount.name && !(targeted && i==baseIndex))continue;
                    string rest=string.Join("/",names,i+1,names.Length-i-1);
                    var node=rest.Length==0?mount:Member(mount,rest);
                    if(!node)continue;
                    float dist=(node.position-origin).sqrMagnitude;
                    if(dist<bestDistance){best=node;bestDistance=dist;}
                }
            }
            if(station.ChildTurrets!=null)
                foreach(var child in station.ChildTurrets)Visit(child.Value,-1);
        }
        if(Built.TryGetValue(root.gameObject.GetInstanceID(),out var info) &&
           info?.PrefabRootScript && info.PrefabRootScript.transform==root && info.Turrets!=null)
        {
            foreach(var pair in info.Turrets)
                if(pair!=null && pair.Item1!=null)Visit(pair.Item2,pair.Item1.Id);
        }
        if(!best && !targeted)
        {
            var instance=root.GetComponent<UnitPrefabRoot>();
            if(instance && instance.MainTurrets!=null)
                foreach(var pair in instance.MainTurrets)Visit(pair.Value,-1);
        }
        // Live FAM streaming can precede UnitModelBuilder's selected-ID table.
        // Match the complete native turret/weapon suffix only when there is one
        // active physical station for it. Never choose between two live mounts.
        if(!best && targeted){
            bool hasTable=info!=null && info.PrefabRootScript &&
                info.PrefabRootScript.transform==root && info.Turrets!=null && info.Turrets.Count>0;
            if(!hasTable || slot>=0 || HasTurret(root,id) || (alternateId>=0 && HasTurret(root,alternateId)))
                best=UniqueVisibleStation(root,names,baseIndex,slot);
        }
        result=best;
        return targeted || best;
    }

    private static Transform RegisteredPitch(Transform root,int weapon,int alternative)
    {
        var binder=BinderFor(root);
        if(!binder)binder=root.GetComponentInParent<EntityBinder>();
        if(!binder || !binder.TryGetEntity(out var entity))return null;
        var set=RotorMotion.ReadComponent<UnitBattleInfoSetComponent>(entity);
        if(set==null || ReferenceEquals(set.Weapons,null))return null;
        foreach(var entry in set.Weapons.ToArray()){
            var w=entry.Weapon;
            if(w?.WeaponInfo==null || (w.WeaponInfo.Id!=weapon && w.WeaponInfo.Id!=alternative) || ReferenceEquals(w.ShellSpawnsData,null))continue;
            foreach(var shot in w.ShellSpawnsData){
                if(shot==null || !shot.ShellSpawn || !shot.ShellSpawn.IsChildOf(root))continue;
                for(var node=shot.ShellSpawn.parent;node && node!=root;node=node.parent)
                    if(node.name.StartsWith("weapon_",StringComparison.Ordinal) && node.name.Length>7 && char.IsDigit(node.name[7]))return node;
            }
        }
        return null;
    }

    private static Transform UniqueVisibleStation(Transform root,string[] names,int baseIndex,int slot)
    {
        Transform only=null;
        string rest=string.Join("/",names,baseIndex+1,names.Length-baseIndex-1);
        foreach(var node in root.GetComponentsInChildren<Transform>(true)){
            if(!node || node.name!=names[baseIndex])continue;
            var found=rest.Length==0?node:Member(node,rest);
            if(!found || !found.gameObject.activeSelf)continue;
            bool visible=true;
            for(var t=found.parent;t&&t!=root;t=t.parent)
                if(!t.gameObject.activeSelf){visible=false;break;}
            if(!visible)continue;
            if(slot>=0){
                var station=node.GetComponent<UnitPrefabTurretInfo>();
                if(!station||station.TurretIndex!=slot)continue;
            }
            if(only&&only!=found)return null;
            only=found;
        }
        return only;
    }
}
