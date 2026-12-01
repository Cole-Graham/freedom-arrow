using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.MemoryController;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Mirror-finish skin chosen by a loadout option (Osama 16 Nov 2026, F-22 "symbiote" / Vanguard Edition: "all the white areas, we turn into a
// mirror finish and leave the rest ... +20 point stealth coating loadout option"). The game's unit shader (Shader Graphs/UnitV3) has a mask-map
// slot (Layer_4C4561B0) that the F-22 materials leave empty, so the shader uses its default white mask everywhere. For a unit whose current
// options include the configured option, every renderer material whose name starts with the configured prefix is replaced by a copy with the
// configured albedo (the Vanguard skin) and a mask that is mirror in the white paint only; the material floats in the config scale the mask.
// UserData/FreedomArrow/mirror-skins.json; edits are read again while the game runs (every 2 s), for tuning.
// 16 Nov 2026 (dev.29 on Osama's PC): UnitV3 ignores the mask slot (masks with opposite channels looked the same), so "shader": "HDRP/Lit"
// builds the copy on HDRP Lit instead: _BaseColorMap = albedo, _MaskMap = mask (HDRP layout: R metallic, G occlusion, B detail, A smoothness).
// 29 Nov 2026 (ROC M1A2T, Osama: "recreate the M41D style camo and tetures onto the M1A2T Abrams"): a unit may have several entries, one per
// material prefix (the Abrams has one albedo atlas for LOD0 and another for the far LODs); "mask" is optional on the UnitV3 path (albedo only).
// 29 Nov 04:1x (Osama: "bake it with the 5 step layering we do"): optional "normal" (tangent-space PNG) on the HDRP/Lit path, set as FAModels does,
// and optional "cutoff" (alpha test; the vanilla Abrams material clips its albedo alpha at 0.18 for thin cut-out parts).
// 30 Nov 00:3x (Osama: "I'd even use the vanilla materials and the layer that has material bumps"): optional "detail" on the UnitV3 path = the
// shader's virtual-detail layer (_VIRTUALDETAIL + _VirtualDetailNormal, the fine chip/scratch bump vanilla uses on the TU-22M3 and UH-1Y);
// strength and tiling come from "floats" (_VirtualDetailStrange, _VitrualDetailSize).
static class MirrorSkin
{
    sealed class Entry
    {
        public string unit="",prefix="",albedo="",mask="",normal="",detail="";public string[] options=Array.Empty<string>(),exclude=Array.Empty<string>();
        public Dictionary<string,float> floats=new();public bool all;public string shader="";public float cutoff;
    }
    sealed class View{public GameObject root=null!;public Units data=null!;public Entry e=null!;public bool on;public float until;public Dictionary<IntPtr,Material[]> orig=new();}
    static string dir="";static List<Entry> entries=new();static DateTime stamp;static float nextLoad,nextTick;static int logs;
    static readonly List<View> views=new();static readonly Dictionary<string,Texture2D> texs=new();static readonly Dictionary<(Entry,IntPtr),Material> mats=new();
    public static void Install(HarmonyLib.Harmony harmony,string root)
    {
        dir=root;Load();if(entries.Count==0&&!File.Exists(Path.Combine(dir,"mirror-skins.json")))return;
        var views=typeof(Il2CppBrokenArrow.Client.Ecs.Spawn.UnitModelBuilder).GetMethods().Where(x=>x.Name=="InitView"&&x.GetParameters().Length>=4&&x.GetParameters()[1].ParameterType==typeof(Units)).ToArray();   // BA 27034064: UnitBuilder -> UnitModelBuilder
        // 1 Dec 2026 (Osama: "F-22 Symbiote coating isn't showing anymore"): vehicles and aircraft go through the 4-argument InitView, which does
        // not forward to the 5-argument one (same fault as FAModels 0.3.53), so both are hooked; After skips a view it already holds.
        foreach(var m in views)harmony.Patch(m,postfix:new HarmonyMethod(typeof(MirrorSkin),nameof(After)));
        MelonLogger.Msg($"FREEDOM_ARROW_MIRROR_SKIN installed: {entries.Count} skin(s), {views.Length} InitView hook(s)");DiagnosticLog.Write("mirror_skin_installed",new{skins=entries.Select(e=>new{e.unit,e.options,e.all}).ToArray()});
    }
    static void Load()
    {
        var f=Path.Combine(dir,"mirror-skins.json");if(!File.Exists(f)){entries=new();return;}
        var t=File.GetLastWriteTimeUtc(f);if(t==stamp)return;stamp=t;
        var list=new List<Entry>();
        foreach(var n in JsonNode.Parse(File.ReadAllText(f))!["skins"]!.AsArray())
        {
            var e=new Entry{unit=(string)n!["unit"]!,prefix=(string)n["prefix"]!,albedo=(string?)n["albedo"]??"",mask=(string?)n["mask"]??"",normal=(string?)n["normal"]??"",detail=(string?)n["detail"]??"",all=(bool?)n["all"]??false,shader=(string?)n["shader"]??"",cutoff=(float?)n["cutoff"]??0f};
            e.options=n["options"]?.AsArray().Select(x=>(string)x!).ToArray()??Array.Empty<string>();
            e.exclude=n["exclude"]?.AsArray().Select(x=>(string)x!).ToArray()??Array.Empty<string>();
            if(n["floats"] is JsonObject fl)foreach(var kv in fl)e.floats[kv.Key]=(float)kv.Value!;
            list.Add(e);
        }
        entries=list;texs.Clear();mats.Clear();
        foreach(var v in views)v.e=entries.FirstOrDefault(e=>e.unit==v.e.unit&&e.prefix==v.e.prefix)??v.e;
        foreach(var v in views)if(v.on){Restore(v);v.on=false;}
        if(logs++<20)DiagnosticLog.Write("mirror_skin_config",new{skins=list.Count});
    }
    static void After(UnitModelInfo unitModel,Units unitData,IUnitLoadScope scope)
    {
        try
        {
            if(unitData==null||unitModel?.PrefabRootScript==null)return;
            // Match by unit name or id: a loadout option with ReplaceUnitName (dev.32 "F-22 Symbiote") may rename the unit.
            var root=unitModel.PrefabRootScript.gameObject;
            foreach(var e in entries)if((e.unit==unitData.Name||e.unit==unitData.Id.ToString())&&!views.Any(v=>v.root==root&&v.e==e))
                views.Add(new View{root=root,data=unitData,e=e,until=Time.realtimeSinceStartup+5f});
        }
        catch(Exception x){if(logs++<20)DiagnosticLog.Write("mirror_skin_failed",new{where="hook",error=x.Message});}
    }
    static bool Wants(View v)
    {
        if(v.e.all)return true;
        var o=v.data.CurrentOptions;if(o==null)return false;
        for(int i=0;i<o.Count;i++){var x=o[i];if(x!=null&&(v.e.options.Contains(x.Name)||v.e.options.Contains(x.Id.ToString())))return true;}
        return false;
    }
    public static void Tick()
    {
        if(views.Count==0&&entries.Count==0)return;
        float now=Time.realtimeSinceStartup;
        if(now>nextLoad){nextLoad=now+2f;try{Load();}catch(Exception x){if(logs++<20)DiagnosticLog.Write("mirror_skin_failed",new{where="config",error=x.Message});}}
        if(now<nextTick)return;nextTick=now+0.25f;
        for(int i=views.Count-1;i>=0;i--)
        {
            var v=views[i];
            try
            {
                if(v.root==null||!v.root){views.RemoveAt(i);continue;}
                bool want=Wants(v);
                // Late renderers (LODs, gear, bays) appear after InitView: keep applying for the first 5 s.
                if(want&&(!v.on||now<v.until)){Apply(v);v.on=true;}
                else if(!want&&v.on){Restore(v);v.on=false;}
            }
            catch(Exception x){views.RemoveAt(i);if(logs++<20)DiagnosticLog.Write("mirror_skin_failed",new{where="tick",error=x.Message});}
        }
    }
    static Texture2D Tex(string png,bool linear)
    {
        string key=png+(linear?":lin":"");if(texs.TryGetValue(key,out var t)&&t)return t;
        t=new Texture2D(2,2,TextureFormat.RGBA32,true,linear){name="FA_"+png,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4,hideFlags=HideFlags.HideAndDontSave};
        // 30 Nov 2026: compressed after loading (DXT1/DXT5), like CardIcons' on-demand cards; the ROC M1A2T colour is 4096 px (89 MB as RGBA32).
        if(!ImageConversion.LoadImage(t,(Il2CppStructArray<byte>)File.ReadAllBytes(Path.Combine(dir,png)),false))throw new InvalidDataException(png);
        t.Compress(true);t.Apply(false,true);
        return texs[key]=t;
    }
    static void Apply(View v)
    {
        int swapped=0;
        foreach(var r in v.root.GetComponentsInChildren<Renderer>(true))
        {
            var ms=r.sharedMaterials;bool any=false;
            for(int k=0;k<ms.Length;k++)
            {
                var m=ms[k];if(m==null)continue;string n=m.name;
                if(!n.StartsWith(v.e.prefix)||v.e.exclude.Any(x=>n.Contains(x))||n.StartsWith("FA_MIRROR"))continue;
                if(!mats.TryGetValue((v.e,m.Pointer),out var c)||!c)
                {
                    if(v.e.shader!="")c=Lit(v.e,n);
                    else
                    {
                        c=new Material(m){name="FA_MIRROR "+n,hideFlags=HideFlags.HideAndDontSave};
                        if(v.e.albedo!="")c.SetTexture("Layer_A97CDC25",Tex(v.e.albedo,false));
                        if(v.e.mask!="")c.SetTexture("Layer_4C4561B0",Tex(v.e.mask,true));
                        if(v.e.detail!=""){c.SetTexture("_VirtualDetailNormal",Tex(v.e.detail,true));c.SetFloat("_VIRTUALDETAIL",1f);c.EnableKeyword("_VIRTUALDETAIL");}
                        foreach(var kv in v.e.floats)c.SetFloat(kv.Key,kv.Value);
                    }
                    mats[(v.e,m.Pointer)]=c;
                }
                if(!v.orig.ContainsKey(r.Pointer))v.orig[r.Pointer]=r.sharedMaterials;
                ms[k]=c;any=true;swapped++;
            }
            if(any)r.sharedMaterials=ms;
        }
        if(swapped>0&&logs++<200)DiagnosticLog.Write("mirror_skin_applied",new{unit=v.data.Name,id=v.data.Id,materials=swapped});
    }
    static Material Lit(Entry e,string n)
    {
        var sh=Shader.Find(e.shader)??throw new InvalidOperationException("shader not found: "+e.shader);
        var c=new Material(sh){name="FA_MIRROR "+n,hideFlags=HideFlags.HideAndDontSave};
        c.SetColor("_BaseColor",Color.white);c.SetTexture("_BaseColorMap",Tex(e.albedo,false));
        c.SetTexture("_MaskMap",Tex(e.mask,true));c.EnableKeyword("_MASKMAP");
        if(e.cutoff>0){c.SetFloat("_AlphaCutoffEnable",1f);c.SetFloat("_AlphaCutoff",e.cutoff);c.EnableKeyword("_ALPHATEST_ON");}
        if(e.normal!=""){c.SetTexture("_NormalMap",Tex(e.normal,true));c.SetFloat("_NormalScale",1f);c.EnableKeyword("_NORMALMAP");c.EnableKeyword("_NORMALMAP_TANGENT_SPACE");}
        c.SetFloat("_MetallicRemapMin",0f);c.SetFloat("_MetallicRemapMax",1f);c.SetFloat("_SmoothnessRemapMin",0f);c.SetFloat("_SmoothnessRemapMax",1f);c.SetFloat("_AORemapMin",0f);c.SetFloat("_AORemapMax",1f);
        foreach(var kv in e.floats)c.SetFloat(kv.Key,kv.Value);
        // Thin panels (fins, gear doors) are single faces in the game's model: draw both sides, as the game's material does.
        c.SetFloat("_DoubleSidedEnable",1f);c.SetFloat("_DoubleSidedNormalMode",0f);c.SetFloat("_CullMode",0f);c.SetFloat("_CullModeForward",0f);c.EnableKeyword("_DOUBLESIDED_ON");c.doubleSidedGI=true;
        bool ok=false;try{ok=UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(c);}catch(Exception x){if(logs++<20)DiagnosticLog.Write("mirror_skin_failed",new{where="validate",error=x.Message});}
        if(logs++<40)DiagnosticLog.Write("mirror_skin_lit",new{material=n,shader=sh.name,validated=ok});
        return c;
    }
    static void Restore(View v)
    {
        if(v.root==null||!v.root)return;
        foreach(var r in v.root.GetComponentsInChildren<Renderer>(true))if(v.orig.TryGetValue(r.Pointer,out var o))r.sharedMaterials=o;
        v.orig.Clear();if(logs++<200)DiagnosticLog.Write("mirror_skin_restored",new{unit=v.data.Name,id=v.data.Id});
    }
}
