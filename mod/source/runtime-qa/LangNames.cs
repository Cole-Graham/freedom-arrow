using System.Text.Json;
using HarmonyLib;
using Il2CppBrokenArrow.Shared.Ecs.Localization;
using MelonLoader;

namespace FreedomArrow;

// Osama 23 Nov 2026 13:0x: "you put both names at the same time, it should have been English OR chinese not both" (spec names such as
// "PLARF Rocket Conscript Force 火箭..." and unit names such as "J-5 Drone 歼-5无人机"). Our data keeps one bilingual string per name: English first,
// then the Chinese. The game shows text through LocalizationService.GetLocalizedStringPart; a postfix replaces exactly those bilingual strings with
// the half for the game language (a "zh" or "chin" language code shows Chinese, every other language English), as PartySizeWarning picks its text.
// Only strings that appear as values in our packaged constants (UserData/FreedomArrow/constants/*.json) and contain both Latin letters and CJK are
// split, so vanilla Chinese text that starts with a Latin name (e.g. "M1A2 ...") is never cut.
static class LangNames
{
    static readonly HashSet<string> Bilingual=new();
    static readonly Dictionary<string,(string en,string zh)> Split=new();
    static string lang="\0";static bool chinese;
    static readonly string[] WholeInChinese={"ROCA JAB & ROCN LCC 聯兵營及濱海作戰指揮部"};
    public static void Install(HarmonyLib.Harmony h,string root)
    {
        foreach(var f in Directory.GetFiles(Path.Combine(root,"constants"),"*.json"))
            using(var doc=JsonDocument.Parse(File.ReadAllBytes(f)))Collect(doc.RootElement);
        Bilingual.Add(Conquest.BotIncome.Title);Bilingual.Add(Conquest.BotIncome.Text);   // the lobby setting of the vs AI maps
        foreach(var s in Bilingual){var p=Halves(s);if(p!=null)Split[s]=p.Value;}
        // ROC (Shawn 28 Nov 12:2x): the ROC deck name shows "ROCA JAB & ROCN LCC" in other languages (Shawn 28 Nov 14:4x) and the whole string in Chinese.
        foreach(var s in WholeInChinese)if(Split.TryGetValue(s,out var p))Split[s]=(p.en,s);
        try{LoadChineseNames(root);}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_ZH_NAMES failed, file ignored: "+e.Message);}
        h.Patch(AccessTools.Method(typeof(LocalizationService),nameof(LocalizationService.GetLocalizedStringPart))??throw new MissingMethodException("LocalizationService.GetLocalizedStringPart"),
            postfix:new HarmonyMethod(typeof(LangNames),nameof(Post)));
        // dev.14 log (Osama's PC, 23 Nov 19:35): installed with 120 names, but GetLocalizedStringPart never returned one of them (no "language"
        // line), and the cards still showed both halves. Our names are not localization keys, so the game asks TryResolveSimpleKey, gets false
        // and shows the raw string. A postfix answers with the half for the game language instead (not for network text, netCode true).
        h.Patch(AccessTools.Method(typeof(LocalizationService),nameof(LocalizationService.TryResolveSimpleKey))??throw new MissingMethodException("LocalizationService.TryResolveSimpleKey"),
            postfix:new HarmonyMethod(typeof(LangNames),nameof(Resolve)));
        MelonLogger.Msg($"FREEDOM_ARROW_LANG_NAMES installed: {Split.Count} bilingual names shown in the game language");
    }
    static void Collect(JsonElement e)
    {
        switch(e.ValueKind)
        {
            case JsonValueKind.Object:foreach(var p in e.EnumerateObject())Collect(p.Value);break;
            case JsonValueKind.Array:foreach(var v in e.EnumerateArray())Collect(v);break;
            case JsonValueKind.String:var s=e.GetString();if(s!=null&&HasCjk(s)&&s.Any(c=>c<128&&char.IsLetter(c)))Bilingual.Add(s);break;
        }
    }
    static bool Cjk(char c)=>(c>='　'&&c<='鿿')||(c>='＀'&&c<='￯')||(c>='豈'&&c<='﫿');
    static bool HasCjk(string s){foreach(var c in s)if(Cjk(c))return true;return false;}
    // English half = text before the last space/newline that precedes the first CJK character; Chinese half = the rest.
    internal static (string en,string zh)? Halves(string s)
    {
        int i=0;while(i<s.Length&&!Cjk(s[i]))i++;
        if(i==s.Length)return null;
        int j=s.LastIndexOfAny(new[]{' ','\n','\t','　'},i);
        if(j<=0)return null;
        string en=s.Substring(0,j).Trim(),zh=s.Substring(j).Trim();
        if(en.Length==0||zh.Length==0||!en.Any(c=>c<128&&char.IsLetter(c)))return null;
        return (en,zh);
    }
    // SmallWD 9 Dec 2026 (#chinese localization): "a file that only replaces these weapon and unit HUD names in Chinese, by id, easy to add
    // new ids to later". The file is UserData/FreedomArrow/zh-hud-names.csv, his sheet saved as CSV (UTF-8, or GBK as Chinese Excel saves it).
    // Columns by header: real_id (or id), category (unit/weapon/ammo, default unit), hud_Chi_Local (or hud_zh), and optional hud (the English
    // HUDName, used only for ids that our constants do not rename). A row with an empty Chinese name is skipped. The file is not part of the
    // package, so editing it never fails the payload check and never changes the ArrowQueue build code. Display only: other languages are unchanged.
    static readonly HashSet<string> Override=new();
    static void LoadChineseNames(string root)
    {
        var path=Path.Combine(root,"zh-hud-names.csv");
        if(!File.Exists(path)){MelonLogger.Msg("FREEDOM_ARROW_ZH_NAMES no zh-hud-names.csv: Chinese names unchanged");return;}
        var bytes=File.ReadAllBytes(path);string text;
        try{text=new System.Text.UTF8Encoding(false,true).GetString(bytes);}
        catch(System.Text.DecoderFallbackException){System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);text=System.Text.Encoding.GetEncoding("GB18030").GetString(bytes);}
        var rows=Csv(text.TrimStart('\uFEFF'));
        if(rows.Count==0)return;
        int Col(params string[] names){for(int i=0;i<rows[0].Count;i++)foreach(var n in names)if(string.Equals(rows[0][i].Trim(),n,StringComparison.OrdinalIgnoreCase))return i;return -1;}
        int cId=Col("real_id","id"),cCat=Col("category"),cZh=Col("hud_chi_local","hud_zh"),cHud=Col("hud");
        if(cId<0||cZh<0)throw new InvalidDataException("header needs real_id (or id) and hud_Chi_Local (or hud_zh)");
        var tables=new Dictionary<string,Dictionary<string,string>>{["unit"]=HudNames(root,"units.json"),["weapon"]=HudNames(root,"weapons.json"),["ammo"]=HudNames(root,"ammunitions.json")};
        int applied=0,skipped=0;var unknown=new List<string>();
        foreach(var r in rows.Skip(1))
        {
            string At(int c)=>c>=0&&c<r.Count?r[c].Trim():"";
            string id=At(cId),zh=At(cZh),cat=At(cCat).ToLowerInvariant();if(cat=="")cat="unit";
            if(id==""||zh==""){skipped++;continue;}
            string hud=tables.TryGetValue(cat,out var t)&&t.TryGetValue(id,out var h)?h:At(cHud);
            if(hud==""){unknown.Add(cat+" "+id);continue;}
            string en=Split.TryGetValue(hud,out var p)?p.en:Halves(hud)?.en??hud;
            if(Override.Contains(hud)&&Split[hud].zh!=zh){MelonLogger.Warning($"FREEDOM_ARROW_ZH_NAMES {cat} {id}: '{hud}' already has '{Split[hud].zh}', '{zh}' ignored");continue;}
            Split[hud]=(en,zh);Override.Add(hud);applied++;
        }
        MelonLogger.Msg($"FREEDOM_ARROW_ZH_NAMES {applied} Chinese names from zh-hud-names.csv ({skipped} rows without a name)");
        if(unknown.Count>0)MelonLogger.Warning($"FREEDOM_ARROW_ZH_NAMES {unknown.Count} ids not in our data and no hud column: "+string.Join(", ",unknown.Take(20)));
    }
    // id -> HUDName for the rows our constants set (e.g. units.json {"1197":{"HUDName":"AA Troopers 防空班",...}}).
    static Dictionary<string,string> HudNames(string root,string file)
    {
        var d=new Dictionary<string,string>();var f=Path.Combine(root,"constants",file);if(!File.Exists(f))return d;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(f));
        if(doc.RootElement.ValueKind!=JsonValueKind.Object)return d;
        foreach(var p in doc.RootElement.EnumerateObject())
            if(p.Value.ValueKind==JsonValueKind.Object&&p.Value.TryGetProperty("HUDName",out var h)&&h.ValueKind==JsonValueKind.String)d[p.Name]=h.GetString()!;
        return d;
    }
    internal static List<List<string>> Csv(string text)
    {
        var rows=new List<List<string>>();var row=new List<string>();var cell=new System.Text.StringBuilder();bool q=false;
        for(int i=0;i<text.Length;i++)
        {
            char c=text[i];
            if(q){if(c=='"'){if(i+1<text.Length&&text[i+1]=='"'){cell.Append('"');i++;}else q=false;}else cell.Append(c);}
            else if(c=='"')q=true;
            else if(c==','){row.Add(cell.ToString());cell.Clear();}
            else if(c=='\n'||c=='\r'){if(c=='\r'&&i+1<text.Length&&text[i+1]=='\n')i++;row.Add(cell.ToString());cell.Clear();if(row.Any(x=>x.Length>0))rows.Add(row);row=new();}
            else cell.Append(c);
        }
        row.Add(cell.ToString());if(row.Any(x=>x.Length>0))rows.Add(row);
        return rows;
    }
    static void Post(LocalizationService __instance,ref string __result)
    {
        if(__result==null||!Split.TryGetValue(__result,out var p))return;
        __result=Pick(__instance,p,"part");
    }
    static void Resolve(LocalizationService __instance,string __0,ref string __1,bool __2,ref bool __result)
    {
        if(__2||__0==null||!Split.TryGetValue(__0,out var p))return;
        // A name the game dictionary already translates keeps that translation, except a zh-hud-names.csv name in Chinese.
        if(__result){if(!Override.Contains(__0))return;var z=Pick(__instance,p,"key");if(chinese)__1=z;return;}
        __1=Pick(__instance,p,"key");__result=true;
    }
    static bool loggedKey,loggedPart;
    static string Pick(LocalizationService s,(string en,string zh) p,string via)
    {
        string code="";try{code=s?.CurrentLanguage??"";}catch{}
        if(code!=lang){lang=code;var c=code.Trim().ToLowerInvariant();chinese=c.StartsWith("zh")||c.StartsWith("chi")||c.Contains("chin");/* 28 Nov: Shawn's Chinese game reports 'chi' (ISO 639-2) and got English */MelonLogger.Msg($"FREEDOM_ARROW_LANG_NAMES language '{code}': {(chinese?"Chinese":"English")}");}
        if(via=="key"&&!loggedKey){loggedKey=true;MelonLogger.Msg($"FREEDOM_ARROW_LANG_NAMES first name via TryResolveSimpleKey: '{p.en}'");}
        if(via=="part"&&!loggedPart){loggedPart=true;MelonLogger.Msg($"FREEDOM_ARROW_LANG_NAMES first name via GetLocalizedStringPart: '{p.en}'");}
        return chinese?p.zh:p.en;
    }
}
