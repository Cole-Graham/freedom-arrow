using UnityEngine;
using MelonLoader;
namespace FAModels;
// Companions (Osama 4 Dec 2026, thread "China cosmetic work": "robot wolf can you put 2 standing next to the infantry for the God Swords? like how
// the Russian units has the cosmetic dog"). A body rule may list static .fam models that stand beside chosen soldiers of the squad. Each one is a
// child of that soldier's view object, so it follows him and turns with him; it has no animation, no collider and no game data (purely visual).
// "file" is drawn in the Arsenal, "battle" in a match (falls back to "file").
public partial class Mod
{
    class Companion { public int soldier {get;set;} public string file {get;set;} = ""; public string battle {get;set;} = ""; public float[] offset {get;set;} = new float[3]; public float yaw {get;set;} public float scale {get;set;} = 1; }
    static readonly HashSet<string> companionsMade=new();
    // A bad or missing companion is dropped alone (warning), never the body rule: release builds leave TEST-only models out of the package.
    static void CheckCompanions(BodyRule r)
    {
        r.companions=r.companions.Where(c=>{
            bool ok=c.file!=""&&c.soldier>=0&&c.soldier<=20&&c.offset.Length==3&&c.offset.All(x=>float.IsFinite(x)&&Math.Abs(x)<=3f)&&float.IsFinite(c.yaw)&&c.scale>0.1f&&c.scale<5f
                   &&new[]{c.file,c.battle}.All(f=>f==""||(Path.GetFileName(f)==f&&File.Exists(Path.Combine(dir,f))));
            if(!ok)MelonLogger.Warning($"FAMODELS companion skipped unit={r.unitId} file={c.file}: missing model or invalid placement");
            return ok;
        }).ToArray();
    }
    // Returns true while a companion still waits for its soldier.
    static bool AttachCompanions(BodyView view,BodyRule rule,Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Il2CppBrokenArrow.Client.Ecs.Spawn.InfantryData> soldiers)
    {
        if(rule.companions.Length==0)return false;
        bool waiting=false;
        for(int i=0;i<rule.companions.Length;i++) {
            var c=rule.companions[i];
            var soldier=soldiers!=null&&c.soldier<soldiers.Length?soldiers[c.soldier]:null;
            if(soldier==null||soldier.ViewObject==null){waiting=true;continue;}
            var root=soldier.ViewObject.transform;
            string key=root.GetInstanceID()+"|"+i;
            if(companionsMade.Contains(key))continue;
            string file=view.battle&&c.battle!=""?c.battle:c.file;
            try {
                var holder=new GameObject("FAM_companion");
                holder.layer=root.gameObject.layer;
                holder.transform.SetParent(root,false);
                holder.transform.localPosition=new Vector3(c.offset[0],c.offset[1],c.offset[2]);
                holder.transform.localRotation=Quaternion.Euler(0,c.yaw,0);
                holder.transform.localScale=Vector3.one*c.scale;
                int subs=0;
                foreach(var part in LoadFam(file,out _))foreach(var sub in part.subs) {
                    var go=new GameObject("FAM_companion_part");go.layer=holder.layer;go.transform.SetParent(holder.transform,false);
                    go.AddComponent<MeshFilter>().sharedMesh=sub.mesh;go.AddComponent<MeshRenderer>().sharedMaterial=sub.mat;subs++;
                }
                companionsMade.Add(key);
                if(Verbose||partLogged.Add("companion|"+view.unitId+"|"+i+"|"+view.battle))MelonLogger.Msg($"FAMODELS companion unit={view.unitId} soldier={c.soldier} file={file} parts={subs}");
            } catch(Exception e){companionsMade.Add(key);MelonLogger.Error($"FAMODELS companion failed unit={view.unitId} file={file}: {e.Message}");}
        }
        return waiting;
    }
}
