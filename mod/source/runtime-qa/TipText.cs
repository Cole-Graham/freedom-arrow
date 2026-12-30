using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Tooltip;
using Il2CppInterop.Runtime;
using MelonLoader;
namespace FreedomArrow;
// Tooltip texts, written so that the game's garbage collector knows about them (Osama 30 Dec 2026 12:55 PST: "we can't have a streamer like this crashing"; Virgil V517, V518).
// The crash: GameAssembly.dll 0x4227e93, String.TrimWhiteSpaceHelper, three players on 30 Dec, all on 1.0.0 / 1.0.0c. UiTooltip.OnPointerEnter trims the title and the text of
// its TooltipData. The generated setter of UiTooltip.Data copies that struct with a bare memory copy (cpblk). The game collects step by step (gc-max-time-slice=3): a tooltip that
// was already visited in a running collection is not visited again unless the write is announced, so a new text can be freed while the tooltip still points to it, and the next
// mouse-over reads freed memory. il2cpp_gc_wbarrier_set_field is the announced write (store, then the dirty mark; disassembled in build 27569374).
// - Put: the only way our code writes UiTooltip.Data (tools/ai-general/check_code.py stops a build that writes it directly).
// - Guard: before the game trims, both texts must still be strings. A dead one is taken out (that tooltip stays closed once) and logged with the name of its object.
static unsafe class TipText
{
    static int[] slots;static int title,text;static IntPtr stringClass;static bool broken,first;static int caught,over,dead;
    static readonly Dictionary<IntPtr,TooltipData> kept=new();   // the last struct written into each tooltip: holds its texts alive even if an announcement is ever missed
    public static void SceneChanged(){kept.Clear();Report();}
    // At each match end and at quit: a log without this line comes from a guard that never ran (Virgil V525, 30 Dec 2026).
    public static void Report(){if(over==0)return;MelonLogger.Msg($"FREEDOM_ARROW_TIP_TEXT guard checked {over} mouse-overs, {dead} dead");over=dead=0;}
    public static void Install(HarmonyLib.Harmony h)
    {
        Find();
        h.Patch(AccessTools.Method(typeof(UiTooltip),nameof(UiTooltip.OnPointerEnter))??throw new MissingMethodException("UiTooltip.OnPointerEnter"),prefix:new HarmonyMethod(typeof(TipText),nameof(Guard)));
        MelonLogger.Msg($"FREEDOM_ARROW_TIP_TEXT installed: {slots.Length} references of UiTooltip.Data announced to the collector (title 0x{title:X}, text 0x{text:X}); guard on UiTooltip.OnPointerEnter; incremental collector {UnityEngine.Scripting.GarbageCollector.isIncremental}");
    }
    static void Find()
    {
        if(slots!=null)return;
        var c=Il2CppClassPointerStore<UiTooltip>.NativeClassPtr;var data=IL2CPP.il2cpp_class_get_field_from_name(c,"Data");
        if(data==IntPtr.Zero)throw new MissingFieldException("UiTooltip","Data");
        int start=(int)IL2CPP.il2cpp_field_get_offset(data);var l=new List<int>();
        Walk(IL2CPP.il2cpp_class_from_type(IL2CPP.il2cpp_field_get_type(data)),start,l,0);
        if(title==0||text==0||l.Count<3)throw new MissingFieldException("TooltipData","TitleLocKey / TextLocKey");
        stringClass=IL2CPP.il2cpp_object_get_class(IL2CPP.ManagedStringToIl2Cpp("Freedom Arrow"));   // of a real string: a wrong class would call every text dead
        if(!Alive(IL2CPP.ManagedStringToIl2Cpp("a tooltip text")))throw new InvalidOperationException("a live string does not pass the check");
        slots=l.ToArray();
    }
    // every reference inside the struct, also those of a struct inside it (PrefabType)
    static void Walk(IntPtr c,int start,List<int> l,int depth)
    {
        IntPtr it=IntPtr.Zero,f;
        while((f=IL2CPP.il2cpp_class_get_fields(c,ref it))!=IntPtr.Zero)
        {
            if((IL2CPP.il2cpp_field_get_flags(f)&0x10)!=0)continue;   // static
            int at=start+(int)IL2CPP.il2cpp_field_get_offset(f)-2*IntPtr.Size;   // offsets of a struct's fields count the header of its box
            var k=IL2CPP.il2cpp_class_from_type(IL2CPP.il2cpp_field_get_type(f));
            if(!IL2CPP.il2cpp_class_is_valuetype(k)){l.Add(at);if(depth==0){var n=System.Runtime.InteropServices.Marshal.PtrToStringAnsi(IL2CPP.il2cpp_field_get_name(f));if(n=="TitleLocKey")title=at;else if(n=="TextLocKey")text=at;}}
            else if(depth<3&&!IL2CPP.il2cpp_class_is_enum(k)&&!IL2CPP.il2cpp_class_is_blittable(k))Walk(k,at,l,depth+1);
        }
    }
    public static void Put(UiTooltip tip,TooltipData data)
    {
        tip.Data=data;kept[tip.Pointer]=data;
        if(broken)return;
        try
        {
            Find();var p=tip.Pointer;
            foreach(int s in slots){var v=*(IntPtr*)(p+s);if(v!=IntPtr.Zero)IL2CPP.il2cpp_gc_wbarrier_set_field(p,p+s,v);}
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_TIP_TEXT failed, texts are written the old way: "+e);}
    }
    // The same for an array whose elements are structs with references: Il2CppReferenceArray copies them the same silent way (SharedMount.cs).
    public static void Announce(IntPtr array,int count,IntPtr element)
    {
        var l=new List<int>();Walk(element,0,l,1);uint align=0;int size=IL2CPP.il2cpp_class_value_size(element,ref align);
        for(int i=0;i<count;i++)foreach(int s in l){var at=array+4*IntPtr.Size+i*size+s;var v=*(IntPtr*)at;if(v!=IntPtr.Zero)IL2CPP.il2cpp_gc_wbarrier_set_field(array,at,v);}
    }
    static void Guard(UiTooltip __instance)
    {
        if(broken)return;
        try
        {
            var p=__instance.Pointer;over++;bool a=Dead(p,title),b=Dead(p,text);
            if(!first){first=true;MelonLogger.Msg("FREEDOM_ARROW_TIP_TEXT guard runs: first mouse-over checked");}
            if(!a&&!b)return;dead++;
            if(++caught<=20||caught%100==0)MelonLogger.Warning($"FREEDOM_ARROW_TIP_TEXT dead {(a?b?"title and text":"title":"text")} caught on '{Path(__instance)}', taken out; {caught} in this session");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_TIP_TEXT guard failed, off: "+e);}
    }
    static bool Alive(IntPtr s)
    {
        if(s==IntPtr.Zero)return true;if(*(IntPtr*)s!=stringClass)return false;
        int n=*(int*)(s+0x10);return n>=0&&n<65536&&*(char*)(s+0x14+2*n)=='\0';
    }
    static bool Dead(IntPtr p,int slot){if(Alive(*(IntPtr*)(p+slot)))return false;*(IntPtr*)(p+slot)=IntPtr.Zero;return true;}
    internal static int DeadTexts(UiTooltip tip){Find();return (Alive(*(IntPtr*)(tip.Pointer+title))?0:1)+(Alive(*(IntPtr*)(tip.Pointer+text))?0:1);}   // TipTest.cs
    // TipTest.cs: the guard itself. A pointer to 64 bytes of our own that are no string goes into the title and then into the text, and the game's own OnPointerEnter is called, as by the
    // mouse. Without the guard the game would read a length of 1.4 billion and crash at GameAssembly.dll 0x4227e93. Then the same with two live texts, which must stay.
    internal static string ProveGuard(UiTooltip tip)
    {
        Find();var p=tip.Pointer;var fake=System.Runtime.InteropServices.Marshal.AllocHGlobal(64);for(int i=0;i<8;i++)((long*)fake)[i]=0x5353535353535353;
        try
        {
            var d=tip.Data;d.TitleLocKey="guard proof title";d.TextLocKey="guard proof text";Put(tip,d);var a=*(IntPtr*)(p+title);var b=*(IntPtr*)(p+text);
            int o=over,c=caught;tip.OnPointerEnter(null);bool live=over==o+1&&caught==c&&*(IntPtr*)(p+title)==a&&*(IntPtr*)(p+text)==b;
            if(over==o)return "NOT PROVEN: the guard did not run on OnPointerEnter; no fake text was tried";
            *(IntPtr*)(p+title)=fake;tip.OnPointerEnter(null);bool one=caught==c+1&&*(IntPtr*)(p+title)==IntPtr.Zero&&*(IntPtr*)(p+text)==b;
            *(IntPtr*)(p+text)=fake;tip.OnPointerEnter(null);bool two=caught==c+2&&*(IntPtr*)(p+text)==IntPtr.Zero;
            tip.OnPointerExit(null);return $"{(live&&one&&two?"PROVEN":"NOT PROVEN")}: live texts stay {live}, fake title caught {one}, fake text caught {two}";
        }
        finally{if(*(IntPtr*)(p+title)==fake)*(IntPtr*)(p+title)=IntPtr.Zero;if(*(IntPtr*)(p+text)==fake)*(IntPtr*)(p+text)=IntPtr.Zero;System.Runtime.InteropServices.Marshal.FreeHGlobal(fake);}
    }
    static string Path(UiTooltip tip){string s="";try{var t=tip.transform;for(int i=0;t!=null&&i<6;i++,t=t.parent)s=s==""?t.name:t.name+"/"+s;}catch{s+="?";}return s;}
}
