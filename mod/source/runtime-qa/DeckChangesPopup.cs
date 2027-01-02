using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Message in the Armory (Lateralus 1 Jan 2027: it came at the game's start over the mod's title screen, "only show it once the player enters the armory menu"; before that on the Home page) after the deck check changed cards of the player's own decks (Lateralus 28 Dec 2026, thread 1580640410185764885: "yes ok" to
// "show a short message after the import ... with the unit names"). The changes come from BA Local Skirmish (DeckConvert.cs, DeckChanges) through the
// AppDomain. The deck files keep the old cards until the player saves (DeckFolder.cs), so the same changes come back at every start: what was shown and
// closed with OK is written to Decks/FreedomArrow/freedom-arrow-deck-changes-seen.txt and is not shown again.
static class DeckChangesPopup
{
    const string Slot="FreedomArrow.DeckChanges",SeenFile="freedom-arrow-deck-changes-seen.txt";const int MaxLines=9;
    static ArsenalUnitPreview armory;static float nextLook;
    static Canvas canvas;static HashSet<string> seen;static List<string[]> shown;static float next;static bool off,open;
    static string Key(string[] c)=>c[0].Replace('\n',' ').Replace('\r',' ')+"|"+c[1];
    static string SeenPath=>DeckFolder.Folder==null?null:Path.Combine(DeckFolder.Folder,SeenFile);
    public static void Tick()
    {
        if(off||Time.unscaledTime<next)return;next=Time.unscaledTime+1f;
        try
        {
            if(open){if(!InArmory())Hide();return;}
            if(AppDomain.CurrentDomain.GetData(Slot) is not List<string[]> all)return;
            if(seen==null){var p=SeenPath;seen=new HashSet<string>(p!=null&&File.Exists(p)?File.ReadAllLines(p):Array.Empty<string>());}
            List<string[]> fresh;lock(all)fresh=all.Where(c=>c.Length==6&&!seen.Contains(Key(c))).ToList();
            if(fresh.Count==0||!InArmory())return;
            shown=fresh;Build();
        }
        catch(Exception e){off=true;try{Hide();}catch{}MelonLogger.Error("FREEDOM_ARROW_DECK_CHANGES_FAILED: no message about changed deck cards. "+e.Message);}
    }
    // The Armory is on screen: its stage is switched on when the player enters and off when he leaves, and gets its data at the first visit. Never over the Home page. Searched only while there is something to show.
    static bool InArmory()
    {
        if(HomeLinks.Visible)return false;
        if(armory==null){if(Time.unscaledTime<nextLook)return false;nextLook=Time.unscaledTime+2f;armory=UnityEngine.Object.FindObjectOfType<ArsenalUnitPreview>();}
        return armory!=null&&armory.isActiveAndEnabled&&armory._data!=null;
    }
    static void Hide(){open=false;if(FaUi.Alive(canvas))UnityEngine.Object.Destroy(canvas.gameObject);canvas=null;}
    static void Close()
    {
        foreach(var c in shown)seen.Add(Key(c));
        Hide();
        var p=SeenPath;if(p!=null)File.AppendAllLines(p,shown.Select(Key));
        MelonLogger.Msg($"FREEDOM_ARROW_DECK_CHANGES closed: {shown.Count} change(s) will not be shown again");
    }
    static string Row(string to,int i,bool zh)=>to.Split(':')[i] switch{"0"=>zh?"侦察":"RECON","1"=>zh?"步兵":"INF","2"=>zh?"载具":"VEH","3"=>zh?"支援":"SUP","4"=>zh?"后勤":"LOG","5"=>zh?"直升机":"HEL",_=>zh?"飞机":"AIR"};
    static List<string> Lines(bool zh)
    {
        var l=new List<string>();
        foreach(var g in shown.GroupBy(c=>(from:c[2],to:c[3])).OrderBy(g=>g.Key.to=="").ThenBy(g=>g.Key.from,StringComparer.Ordinal))
        {
            int decks=g.Select(c=>c[0]).Distinct().Count();bool fewer=g.Any(c=>int.Parse(c[5])<int.Parse(c[4]));
            string s=g.Key.to.StartsWith("row:")?(zh?$"{g.Key.from}：现属于{Row(g.Key.to,2,zh)}，已从{Row(g.Key.to,1,zh)}移除":$"{g.Key.from}: now in {Row(g.Key.to,2,zh)}, removed from {Row(g.Key.to,1,zh)}")
                :g.Key.to==""?(zh?$"{g.Key.from}：所选配置已移除，改用标准配置":$"{g.Key.from}: an option is not in Freedom Arrow, standard one used")
                :g.Key.to==g.Key.from?(zh?$"{g.Key.from}：该武器现为独立单位卡":$"{g.Key.from}: this weapon now has its own card")
                :zh?$"{g.Key.from}  →  {g.Key.to}":$"{g.Key.from}  >  {g.Key.to}";
            l.Add(s+(zh?$"（{decks} 个卡组{(fewer?"，数量减少":"")}）":$"  ({decks} deck{(decks==1?"":"s")}{(fewer?", fewer units":"")})"));
        }
        if(l.Count>MaxLines){int more=l.Count-MaxLines+1;l.RemoveRange(MaxLines-1,more);l.Add(zh?$"以及另外 {more} 项":$"and {more} more");}
        return l;
    }
    static void Build()
    {
        bool zh=FaUi.Chinese();var lines=Lines(zh);
        canvas=FaUi.Overlay("FA_DeckChanges",31000);FaUi.Cur=canvas.transform;
        const float W=820,pad=28,row=30;float H=pad+40+58+lines.Count*row+20+46+pad;
        var dim=FaUi.Img(0,0,10,10,new Color(0,0,0,0.6f),true).rectTransform;dim.anchorMin=Vector2.zero;dim.anchorMax=Vector2.one;dim.offsetMin=dim.offsetMax=Vector2.zero;
        var box=FaUi.Img(0,0,W,H,new Color(0.07f,0.08f,0.10f,0.98f),true).rectTransform;box.anchorMin=box.anchorMax=box.pivot=new Vector2(0.5f,0.5f);box.anchoredPosition=Vector2.zero;
        FaUi.Cur=box;FaUi.Frm(0,0,W,H,FaUi.Border);
        float y=pad;
        FaUi.Txt(pad,y,W-2*pad,36,zh?"卡组已按 FREEDOM ARROW 调整":"DECKS UPDATED FOR FREEDOM ARROW",26,FaUi.Main,true);y+=40;
        FaUi.Txt(pad,y,W-2*pad,50,zh?"部分卡片的配置或单位在本模组中已更改、移至别处或被移除。新单位的价格可能更高。":"This mod moved or removed some units or options in your decks. A new unit can cost more in battle.",17,FaUi.Dim,false,TextAlignmentOptions.TopLeft,true);y+=58;
        foreach(var s in lines){FaUi.Txt(pad,y,W-2*pad,row,s,18,FaUi.Main);y+=row;}
        y+=20;FaUi.TextButton(W-pad-160,y,160,46,zh?"确定":"OK",20,FaUi.Green,true,Close,"deck changes ok");
        open=true;
        MelonLogger.Msg($"FREEDOM_ARROW_DECK_CHANGES shown: {shown.Count} change(s), {lines.Count} line(s): "+string.Join(" | ",lines));
    }
}
