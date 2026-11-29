using System.Collections;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Create a lobby: one tab per game size (Lateralus 16 Nov 2026, thread 1571554273639006392: "the menu that pops up should have tabs or
// some selector buttons to view maps of each game size seperately. 1v1, 2v2, 3v3, and 5v5 (we will never create maps dedicated to 4v4 so
// don't add a tab for that)"). The window is ArrowQueue's Panels.ShowMaps(maps, def, onPick, onCancel, mode, create) (decompiled
// ArrowQueue.dll 0ab2455b). For create == true the prefix keeps the full list and leaves only the maps of one size in it; the postfix adds
// the four tabs at the top right with ArrowQueue's own UiKit.TextButton. A tab click shows the window again with that size. A map is in a
// size by the "[1v1]" etc. tag in its name; a map without a tag is in every tab. Tabs with no maps do nothing (an empty card grid has
// a negative height). The search window (create == false) is not changed.
// 0.9.0-dev.36 (Osama 17 Nov 2026 13:1x PST, thread 1571014792016171120: "add a section to our map selection that is PVE"): a fifth tab, PvE, for maps
// tagged "[PvE]" (humans on one team against the map script's AI, with no bot in the lobby).
// 0.9.6 (Lateralus 23 Nov 2026): a map's size comes from the map list (MapSizes.cs, UserData/FreedomArrow/maps.json), not from its name.
// The [5v5] maps are now [4v4], and their tab reads "4v4/5v5" ("We will not have separate 4v4 and 5v5 map designs").
// 0.9.8b (Osama 29 Nov 2026 04:2x PST, thread 1567745029781454889: "we need an others category to the create a lobby system, far to the left
// of 1v1 ... this is for workshop items and all other maps that arent FA"): an "Others" tab, leftmost. A map that is not in the FA map list
// (workshop and vanilla maps) is only in Others; before, it was in every tab.
// 0.9.8b test (Osama 29 Nov 2026 05:0x PST: "THE OTHERS BUTTON DOESNT WORK OR RESPOND TO ANY CLICKS" / "Just make it an all button or something that
// opens the old map browser"): Others was always empty, because ArrowQueue offers only Steam Workshop maps (on Vengeance 14 offered, 223 disk
// maps left out), and those are FA maps; an empty tab ignores clicks. Others is now "All": in a lobby (MapCategories) it closes this picker
// and opens the game's own Scenario selection, with every map; from the menu's Create a lobby it shows every map ArrowQueue offers.
static class LobbyMapTabs
{
    static readonly string[] Sizes={"All","1v1","2v2","3v3","4v4","PvE"};
    static string Label(string size)=>size=="4v4"?"4v4/5v5":size;
    static float Width(string size)=>size=="4v4"?96f:64f;
    static MethodInfo show,button,dismiss;public static Action PendingAll;static Action allHandler;static FieldInfo win,openToSearch,orange,dim;static MethodInfo showOpen;
    // Thumbnails with a scroll bar (Lateralus 28 Nov 2026 18:1x: "the create a lobby menu removes the thumbnails and turns it into a list, can you
    // add a scroll bar instead so all maps can keep their thumbnail"). ShowMaps draws picture cards only up to 6 maps; above that it draws text
    // rows in a scrolled box (7 lines of 56 px). For Create a lobby the rows are replaced by ArrowQueue's own cards (Panels.Card, so MapLabels
    // tags them too) at 80 % size, 3 per row, in the same scrolled box; ArrowQueue's scroll code keeps working on 56 px steps (_lines is set to
    // the cards' height in steps, and its scroll bar is added when it did not make one). Also hides "Open to the mod search right away": every
    // mod lobby is now listed by itself (ModLobbyNoGroup), with the "Show in Mod Lobbies list" box in the lobby.
    static MethodInfo card,box;static FieldInfo content,lines,scroll,track,thumb,thumbImg;static MethodInfo applyScroll;
    const float CardScale=0.8f,CardW=320f*CardScale,CardH=222f*CardScale,RowPitch=196f,ColGap=24f,Step=56f;
    static IList full;static object def,onPick,onCancel;static string mode,tab;static bool again,broken;
    public static void Install(HarmonyLib.Harmony h)
    {
        var panels=AccessTools.TypeByName("ArrowQueue.Panels");var kit=AccessTools.TypeByName("ArrowQueue.UiKit");var page=AccessTools.TypeByName("ArrowQueue.ModPage");
        show=panels==null?null:AccessTools.Method(panels,"ShowMaps");button=kit==null?null:AccessTools.Method(kit,"TextButton");
        win=panels==null?null:AccessTools.Field(panels,"_win");openToSearch=panels==null?null:AccessTools.Field(panels,"OpenToSearch");showOpen=panels==null?null:AccessTools.Method(panels,"ShowOpen");dismiss=panels==null?null:AccessTools.Method(panels,"Dismiss");
        orange=page==null?null:AccessTools.Field(page,"Orange");dim=page==null?null:AccessTools.Field(page,"Dim");
        if(show==null||button==null||win==null||openToSearch==null||showOpen==null||orange==null||dim==null||show.GetParameters().Length!=6)
        {MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS: ArrowQueue map window not found; Create a lobby shows every map in one list");return;}
        h.Patch(show,prefix:new HarmonyMethod(typeof(LobbyMapTabs),nameof(Before)),postfix:new HarmonyMethod(typeof(LobbyMapTabs),nameof(After)));
        card=AccessTools.Method(panels,"Card");box=kit==null?null:AccessTools.Method(kit,"Box");applyScroll=AccessTools.Method(panels,"ApplyScroll");
        content=AccessTools.Field(panels,"_content");lines=AccessTools.Field(panels,"_lines");scroll=AccessTools.Field(panels,"_scroll");
        track=AccessTools.Field(panels,"_track");thumb=AccessTools.Field(panels,"_thumb");thumbImg=AccessTools.Field(panels,"_thumbImg");
        if(new object[]{card,box,applyScroll,content,lines,scroll,track,thumb,thumbImg}.Any(x=>x==null))MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS: ArrowQueue card/scroll members not found; more than 6 maps stay a text list");
        MelonLogger.Msg("FREEDOM_ARROW_LOBBY_TABS installed: Create a lobby has All / 1v1 / 2v2 / 3v3 / 4v4/5v5 / PvE tabs");
    }
    static string SizeOf(object m)
    {
        var name=m?.GetType().GetProperty("Name")?.GetValue(m) as string??"";
        return MapSizes.SizeOf(name) is string s&&Sizes.Contains(s)?s:"All";   // a map that is not in the FA list (workshop, vanilla) is in All only
    }
    static bool In(object m,string size)=>size=="All"||SizeOf(m)==size;
    static int Count(string size){int n=0;foreach(var m in full)if(In(m,size))n++;return n;}
    static void Before(object[] __args)
    {
        if(broken||!(__args[5] is true)||__args[0] is not IList maps)return;
        try
        {
            if(!again)
            {
                full=(IList)Activator.CreateInstance(maps.GetType())!;foreach(var m in maps)full.Add(m);
                def=__args[1];onPick=__args[2];onCancel=__args[3];mode=__args[4] as string;allHandler=PendingAll;PendingAll=null;
                if(full.Cast<object>().All(m=>SizeOf(m)=="All")){full=null;return;}   // no FA maps at all: ArrowQueue's own list
                tab=SizeOf(def) is {} d&&Count(d)>0?d:Sizes.First(s=>Count(s)>0);
            }
            if(full==null)return;
            maps.Clear();
            foreach(var m in full)if(In(m,tab))maps.Add(m);
        }
        catch(Exception x){broken=true;full=null;MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS_FAILED: one list from now on. "+x.Message);}
    }
    static void After(object[] __args)
    {
        if(broken||full==null||!(__args[5] is true))return;
        try
        {
            if(win.GetValue(null) is not GameObject w||w==null)return;
            float x=-82f;   // right edge of the PvE tab, as before; tabs go right to left with an 8 px gap
            for(int i=Sizes.Length-1;i>=0;i--)
            {
                string size=Sizes[i];int n=Count(size);float wdt=Width(size);
                var color=size==tab?(Color)orange.GetValue(null)!:n>0?(Color)dim.GetValue(null)!:new Color(1f,1f,1f,0.25f);
                Action click=()=>Switch(size);
                // Right to left from the close button (x -26, 40 wide): PvE nearest it.
                button.Invoke(null,new object[]{w.transform,"FaSize"+size,new Vector2(1f,1f),new Vector2(x-(wdt-64f)/2f,-28f),new Vector2(wdt,30f),
                    Label(size),18f,color,click,Enum.ToObject(button.GetParameters()[9].ParameterType,514)});   // 514 = centre, as ArrowQueue's default
                x-=wdt+8f;
            }
            HideOpenBox(w);
            Cards(__args[0] as IList,__args[1]);
        }
        catch(Exception x){broken=true;MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS_FAILED: tabs not drawn. "+x.Message);}
    }
    static void HideOpenBox(GameObject w)
    {
        try
        {
            w.transform.Find("OpenSquare")?.gameObject.SetActive(false);
            foreach(var t in w.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(true))
                if(t.text is "Open to the mod search right away" or "Сразу открыть для поиска мода")t.gameObject.SetActive(false);
        }
        catch(Exception x){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_TABS: open-to-search box not hidden: "+x.Message);}
    }
    static void Cards(IList maps,object def)
    {
        if(maps==null||maps.Count<=6||card==null||applyScroll==null)return;   // ArrowQueue draws cards itself up to 6
        try
        {
            if(content.GetValue(null) is not RectTransform c||c==null)return;
            for(int i=c.childCount-1;i>=0;i--)UnityEngine.Object.Destroy(c.GetChild(i).gameObject);
            float width=c.sizeDelta.x,left=Mathf.Max(0f,(width-3*CardW-2*ColGap)/2f);
            string defName=def?.GetType().GetProperty("Name")?.GetValue(def) as string;int defRow=-1;
            for(int i=0;i<maps.Count;i++)
            {
                var m=maps[i];string name=m?.GetType().GetProperty("Name")?.GetValue(m) as string;bool isDef=defName!=null&&name==defName;
                if(isDef)defRow=i/3;
                card.Invoke(null,new object[]{c,m,isDef,left+(i%3)*(CardW+ColGap),(i/3)*RowPitch});
                var made=c.GetChild(c.childCount-1);made.localScale=new Vector3(CardScale,CardScale,1f);   // pivot is its top-left corner
            }
            int rows=(maps.Count+2)/3;float height=rows*RowPitch;
            c.sizeDelta=new Vector2(width,height);
            int n=Mathf.CeilToInt(height/Step);lines.SetValue(null,n);
            var vp=c.parent as RectTransform;
            // ShowMaps sized the box (and window) for the text rows, at most 7 lines; the cards need the full 7 lines (392 px, two card rows),
            // or the last row could never scroll into view.
            if(vp!=null&&vp.sizeDelta.y<7*Step-0.5f)
            {
                float grow=7*Step-vp.sizeDelta.y;vp.sizeDelta=new Vector2(vp.sizeDelta.x,7*Step);
                if(vp.parent is RectTransform wr)wr.sizeDelta=new Vector2(wr.sizeDelta.x,wr.sizeDelta.y+grow);
            }
            if(n>7&&(track.GetValue(null) is not RectTransform t||t==null)&&vp!=null)
            {
                var w=vp.parent;var at=vp.anchoredPosition;
                var tr=(GameObject)box.Invoke(null,new object[]{w,"ScrollTrack",new Vector2(0f,1f),new Vector2(0f,1f),new Vector2(at.x+width+12f,at.y),new Vector2(6f,vp.sizeDelta.y-6f),new Color(1f,1f,1f,0.08f),true})!;
                track.SetValue(null,tr.GetComponent<RectTransform>());
                var th=(GameObject)box.Invoke(null,new object[]{tr.transform,"Thumb",new Vector2(0.5f,1f),new Vector2(0.5f,1f),Vector2.zero,new Vector2(6f,40f),new Color(1f,1f,1f,0.35f),false})!;
                thumb.SetValue(null,th.GetComponent<RectTransform>());thumbImg.SetValue(null,th.GetComponent<UnityEngine.UI.Image>());
            }
            scroll.SetValue(null,defRow>0?Mathf.Clamp(Mathf.FloorToInt(defRow*RowPitch/Step),0,Mathf.Max(0,n-7)):0);
            applyScroll.Invoke(null,null);
            if(!cardsLogged){cardsLogged=true;MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_TABS: {maps.Count} maps as picture cards, {rows} rows, scroll bar {(n>7?"on":"off")}");}
        }
        catch(Exception x){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_TABS: picture cards not drawn: "+(x.InnerException??x).Message);}
    }
    static bool cardsLogged;
    static void Switch(string size)
    {
        if(broken||full==null)return;
        if(size=="All"&&allHandler!=null)
        {
            try{var open=allHandler;dismiss?.Invoke(null,null);full=null;open();MelonLogger.Msg("FREEDOM_ARROW_LOBBY_TABS: All -> the game's Scenario selection");}
            catch(Exception x){MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS: All failed: "+(x.InnerException??x).Message);}
            return;
        }
        if(size==tab||Count(size)==0)return;
        try
        {
            bool open=(bool)openToSearch.GetValue(null)!;   // ShowMaps resets the "open to the mod search" box; keep the player's choice
            tab=size;again=true;
            var list=(IList)Activator.CreateInstance(full.GetType())!;
            show.Invoke(null,new object[]{list,def,onPick,onCancel,mode,true});
            openToSearch.SetValue(null,open);showOpen.Invoke(null,null);
        }
        catch(Exception x){broken=true;MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS_FAILED: tab switch. "+(x.InnerException??x).Message);}
        finally{again=false;}
    }
}
