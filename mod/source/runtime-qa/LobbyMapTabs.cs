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
static class LobbyMapTabs
{
    // Lateralus 17 Dec 2026 (thread Lateralus2): "remove the separate PvE maps and tab, players should just be able to choose from the regular
    // 1v1/2v2/3v3/4v4 map tabs". The PvE tab is gone and the [FA] PvE maps are hidden from every tab (kept installed until the C# AI replaces
    // them); a Player vs. AI lobby uses the regular maps with bots in its slots (VsAiLobby.cs).
    static readonly string[] BaseSizes={"1v1","2v2","3v3","4v4"},WithAll={"All","1v1","2v2","3v3","4v4"};
    static bool Hidden(object m)=>MapSizes.SizeOf(NameOf(m))=="PvE"||NameOf(m).IndexOf("PvE",StringComparison.OrdinalIgnoreCase)>=0||VsAiLobby.IsTwin(NameOf(m))&&!(gpt&&VsAiLobby.IsGpt(NameOf(m)));   // twins: picked through their base map
    // Osama 1 Dec 12:5x: the in-lobby map change (LobbyMapChange) uses this window with an "All" tab left of 1v1; All lists every map, including
    // the custom scenarios that only it shows (LobbyMapChange.AllOnly). Create a lobby keeps the five size tabs.
    static bool withAll;static string[] Sizes{get{var s=withAll?WithAll:BaseSizes;return gpt?s.Append(Gpt).ToArray():s;}}
    // Player vs. AI lobbies: the "vs AI ChatGPT" maps have their own section (Osama 23 Dec 2026: "just make it a section in the PVE map", "so we can just select it and play")
    const string Gpt="ChatGPT";static bool gpt;
    static string Label(string size)=>size=="4v4"?"4v4/5v5":size==Gpt?"vs ChatGPT":size;
    static bool tabsSaid;
    static MethodInfo show,button;static FieldInfo win,openToSearch,orange,dim;static MethodInfo showOpen;
    // Thumbnails with a scroll bar (Lateralus 28 Nov 2026 18:1x: "the create a lobby menu removes the thumbnails and turns it into a list, can you
    // add a scroll bar instead so all maps can keep their thumbnail"). ShowMaps draws picture cards only up to 6 maps; above that it draws text
    // rows in a scrolled box (7 lines of 56 px). For Create a lobby the rows are replaced by ArrowQueue's own cards (Panels.Card, so MapLabels
    // tags them too) at 80 % size, 3 per row, in the same scrolled box; ArrowQueue's scroll code keeps working on 56 px steps (_lines is set to
    // the cards' height in steps, and its scroll bar is added when it did not make one). Also hides "Open to the mod search right away": every
    // mod lobby is now listed by itself (ModLobbyNoGroup), with the "Show in Mod Lobbies list" box in the lobby.
    static MethodInfo card,box;static FieldInfo content,lines,scroll,track,thumb,thumbImg;static MethodInfo applyScroll;
    const float CardScale=0.8f,CardW=320f*CardScale,CardH=222f*CardScale,RowPitch=196f,ColGap=24f,Step=56f;
    static IList full,shown;static object def,onPick,onCancel;static string mode,tab;static bool again,broken;
    public static void Install(HarmonyLib.Harmony h)
    {
        var panels=AccessTools.TypeByName("ArrowQueue.Panels");var kit=AccessTools.TypeByName("ArrowQueue.UiKit");var page=AccessTools.TypeByName("ArrowQueue.ModPage");
        show=panels==null?null:AccessTools.Method(panels,"ShowMaps");button=kit==null?null:AccessTools.Method(kit,"TextButton");
        win=panels==null?null:AccessTools.Field(panels,"_win");openToSearch=panels==null?null:AccessTools.Field(panels,"OpenToSearch");showOpen=panels==null?null:AccessTools.Method(panels,"ShowOpen");
        orange=page==null?null:AccessTools.Field(page,"Orange");dim=page==null?null:AccessTools.Field(page,"Dim");
        if(show==null||button==null||win==null||openToSearch==null||showOpen==null||orange==null||dim==null||show.GetParameters().Length!=6)
        {MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS: ArrowQueue map window not found; Create a lobby shows every map in one list");return;}
        h.Patch(show,prefix:new HarmonyMethod(typeof(LobbyMapTabs),nameof(Before)),postfix:new HarmonyMethod(typeof(LobbyMapTabs),nameof(After)));
        card=AccessTools.Method(panels,"Card");box=kit==null?null:AccessTools.Method(kit,"Box");applyScroll=AccessTools.Method(panels,"ApplyScroll");
        content=AccessTools.Field(panels,"_content");lines=AccessTools.Field(panels,"_lines");scroll=AccessTools.Field(panels,"_scroll");
        track=AccessTools.Field(panels,"_track");thumb=AccessTools.Field(panels,"_thumb");thumbImg=AccessTools.Field(panels,"_thumbImg");
        if(applyScroll!=null)h.Patch(applyScroll,postfix:new HarmonyMethod(typeof(LobbyMapTabs),nameof(AfterScroll)));
        if(new object[]{card,box,applyScroll,content,lines,scroll,track,thumb,thumbImg}.Any(x=>x==null))MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS: ArrowQueue card/scroll members not found; more than 6 maps stay a text list");
        MelonLogger.Msg("FREEDOM_ARROW_LOBBY_TABS installed: Create a lobby has 1v1 / 2v2 / 3v3 / 4v4/5v5 tabs; PvE maps hidden");
    }
    static string SizeOf(object m)
    {
        var name=m?.GetType().GetProperty("Name")?.GetValue(m) as string??"";
        if(withAll&&LobbyMapChange.AllOnly.Contains(name))return "All";
        if(VsAiLobby.IsGpt(name))return Gpt;
        return MapSizes.SizeOf(name) is string s&&BaseSizes.Contains(s)?s:null;   // a map that is not in the list is in every tab
    }
    static int Count(string size){int n=0;foreach(var m in full)if(In(m,size))n++;return n;}
    static bool In(object m,string size)=>!Hidden(m)&&(size=="All"||SizeOf(m) is var s&&(s==null||s==size));
    static void Before(object[] __args)
    {
        if(broken||!(__args[5] is true)||__args[0] is not IList maps)return;
        try
        {
            if(!again)
            {
                withAll=LobbyMapChange.Active;query="";
                full=(IList)Activator.CreateInstance(maps.GetType())!;foreach(var m in maps)full.Add(m);
                gpt=(VsAiLobby.Creating||VsAiLobby.Current)&&maps.Cast<object>().Any(m=>VsAiLobby.IsGpt(NameOf(m)));
                def=__args[1];onPick=__args[2];onCancel=__args[3];mode=__args[4] as string;
                if(!withAll&&full.Cast<object>().All(m=>SizeOf(m)==null)){full=null;return;}   // no size tags: ArrowQueue's own list
                tab=SizeOf(def) is {} d&&d!="All"&&Count(d)>0?d:withAll?"All":Sizes.First(s=>Count(s)>0);
            }
            if(full==null)return;
            maps.Clear();
            foreach(var m in full)if(In(m,tab)&&Matches(m))maps.Add(m);
            // Lateralus 1 Dec 14:5x (0.9.9-rc.1): "this menu should stay a consistent size regardless of which tab is selected ... also 1v1 has
            // the search in a bad position". ArrowQueue's ShowMaps sizes the window from the map count: up to 6 maps a picture window of 1-2 rows
            // (4v4/5v5 had 3 maps: one row), above that a list of (count+1)/2 lines, at most 7, with a scroll gutter only above 7 lines. The search
            // box was placed from that height before our cards grew it (1v1, 7 maps: search in the middle of the cards). For Map Selection the
            // list is padded to 15 entries, so ShowMaps always draws its largest list window (7 lines, 56 px each, with the gutter: 1052 x 594).
            // The padding rows are thrown away: our picture grid is drawn from the real list (shown).
            shown=null;
            if(withAll)
            {
                shown=(IList)Activator.CreateInstance(maps.GetType())!;foreach(var m in maps)shown.Add(m);
                object pad=maps.Count>0?maps[0]:full.Count>0?full[0]:null;
                if(pad!=null)while(maps.Count<15)maps.Add(pad);
            }
        }
        catch(Exception x){broken=true;full=null;MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS_FAILED: one list from now on. "+x.Message);}
    }
    static void After(object[] __args)
    {
        if(broken||full==null||!(__args[5] is true))return;
        try
        {
            if(win.GetValue(null) is not GameObject w||w==null)return;
            // Lateralus 19 Dec 2026 ("change this menu so the 4v4/5v5 button has the same amount of spacing as the other buttons"): the tabs were
            // 72 apart centre to centre, so the wider 4v4/5v5 label sat 18 px from 3v3 against ~50 px elsewhere. Now each tab is as wide as its
            // label (+ padding) and the labels are the same distance apart, right to left from where the 4v4/5v5 label ends.
            const float Gap=38f,Pad=8f;float right=-106f;   // right edge of the last label (4v4/5v5); the close button is at x -26, 40 wide
            for(int i=Sizes.Length-1;i>=0;i--)
            {
                string size=Sizes[i];int n=Count(size);
                var color=size==tab?(Color)orange.GetValue(null)!:n>0?(Color)dim.GetValue(null)!:new Color(1f,1f,1f,0.25f);
                Action click=()=>Switch(size);
                var made=button.Invoke(null,new object[]{w.transform,"FaSize"+size,new Vector2(1f,1f),new Vector2(right+Pad,-28f),new Vector2(64f,30f),
                    Label(size),18f,color,click,Enum.ToObject(button.GetParameters()[9].ParameterType,514)});   // 514 = centre, as ArrowQueue's default
                var go=made?.GetType().GetField("Item1")?.GetValue(made) as GameObject;
                var lab=made?.GetType().GetField("Item2")?.GetValue(made) as Il2CppTMPro.TMP_Text;
                float tw=lab!=null?Mathf.Ceil(lab.GetPreferredValues(Label(size)).x):Label(size).Length*11f;
                var rt=go!=null?go.GetComponent<RectTransform>():null;
                if(rt!=null){rt.sizeDelta=new Vector2(tw+2f*Pad,30f);rt.anchoredPosition=new Vector2(right+Pad,-28f);}
                if(!tabsSaid){tabsSaid=size==Sizes[0];MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_TABS tab {Label(size)}: label {tw:0} wide, right edge {right:0}");}
                right-=tw+Gap;
            }
            HideOpenBox(w);
            if(withAll){Retitle(w);Search(w);}
            Cards(shown??(__args[0] as IList),__args[1],withAll);
        }
        catch(Exception x){broken=true;MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS_FAILED: tabs not drawn. "+x.Message);}
    }
    // Osama 1 Dec 13:5x: "lets add a search button to the map selection screen on the bottom left". A search box at the bottom left of
    // Map Selection (ArrowQueue's own ModPage.SearchField look); typing refilters the cards of the current tab in place (name contains the text,
    // any case), and the text is kept when switching tabs.
    static string query="";static MethodInfo searchField;static bool searchBroken;
    static string NameOf(object m)=>m?.GetType().GetProperty("Name")?.GetValue(m) as string??"";
    static bool Matches(object m)=>query.Length==0||NameOf(m).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
    static void Search(GameObject w)
    {
        if(searchBroken)return;
        try
        {
            searchField??=AccessTools.Method(AccessTools.TypeByName("ArrowQueue.ModPage"),"SearchField");
            if(searchField==null){searchBroken=true;MelonLogger.Error("FREEDOM_ARROW_LOBBY_TABS: ArrowQueue search box not found; Map Selection has no search");return;}
            var wr=w.GetComponent<RectTransform>();float h=wr!=null?wr.sizeDelta.y:700f;
            var f=(Il2CppTMPro.TMP_InputField)searchField.Invoke(null,new object[]{w.transform,36f,h-72f,340f,38f});
            if(f==null)return;
            foreach(var t in f.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(true))if(t.gameObject.name=="Placeholder")t.text="Search maps…";
            f.characterLimit=40;f.text=query;
            f.onValueChanged.AddListener((UnityEngine.Events.UnityAction<string>)(v=>Refilter(v)));
        }
        catch(Exception x){searchBroken=true;MelonLogger.Warning("FREEDOM_ARROW_LOBBY_TABS: search box not added: "+(x.InnerException??x).Message);}
    }
    static void Refilter(string v)
    {
        try
        {
            query=(v??"").Trim();if(full==null)return;
            var list=(IList)Activator.CreateInstance(full.GetType())!;
            foreach(var m in full)if(In(m,tab)&&Matches(m))list.Add(m);
            Cards(list,def,true);
        }
        catch(Exception x){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_TABS: search failed: "+(x.InnerException??x).Message);}
    }

    // Osama 1 Dec 13:0x: in a lobby the window is "Map Selection", not "Create a lobby".
    static void Retitle(GameObject w)
    {
        try
        {
            foreach(var t in w.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(true))
            {
                if(t.text is "CREATE A LOBBY" or "СОЗДАТЬ ЛОББИ")t.text=t.text=="CREATE A LOBBY"?"MAP SELECTION":"ВЫБОР КАРТЫ";
                else if(t.text.StartsWith("Your own private Scenario lobby"))t.text="Pick the map for this lobby. All also lists your custom scenarios.";
                else if(t.text.StartsWith("Своё закрытое сценарное лобби"))t.text="Выберите карту для этого лобби. Во вкладке All — и ваши сценарии.";
            }
        }
        catch(Exception x){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_TABS: title not changed: "+x.Message);}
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
    static void Cards(IList maps,object def,bool grid=false)
    {
        lazyMaps=null;
        // Map Selection (grid): always our picture grid, so the search box can refilter it in place; Create a lobby: ArrowQueue's own cards up to 6
        if(maps==null||(!grid&&maps.Count<=6)||card==null||applyScroll==null)return;
        try
        {
            if(content.GetValue(null) is not RectTransform c||c==null)return;
            for(int i=c.childCount-1;i>=0;i--)UnityEngine.Object.Destroy(c.GetChild(i).gameObject);
            float width=c.sizeDelta.x,left=Mathf.Max(0f,(width-3*CardW-2*ColGap)/2f);
            string defName=def?.GetType().GetProperty("Name")?.GetValue(def) as string;int defRow=-1;
            // Osama 1 Dec 13:0x ("fps in the map selection seems really low"): with All, a lobby offered 186 maps (47 FA + 139 custom), and
            // every card with its picture was built at once (50-80 ms stutters every 1-2 s while open). Cards are now built for the rows on
            // screen plus two below, and further rows as the box scrolls (ApplyScroll postfix).
            lazyMaps=maps;lazyContent=c;lazyLeft=left;lazyDef=defName;lazyBuilt=0;
            for(int i=0;i<maps.Count;i++){string name=maps[i]?.GetType().GetProperty("Name")?.GetValue(maps[i]) as string;if(defName!=null&&name==defName){defRow=i/3;break;}}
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
            if(n<=7&&track.GetValue(null) is RectTransform t0&&t0!=null&&t0.gameObject.activeSelf)t0.gameObject.SetActive(false);   // padded list made one; the grid fits
            else if(n>7&&track.GetValue(null) is RectTransform t1&&t1!=null&&!t1.gameObject.activeSelf)t1.gameObject.SetActive(true);
            if(n>7&&(track.GetValue(null) is not RectTransform t||t==null)&&vp!=null)
            {
                var w=vp.parent;var at=vp.anchoredPosition;
                var tr=(GameObject)box.Invoke(null,new object[]{w,"ScrollTrack",new Vector2(0f,1f),new Vector2(0f,1f),new Vector2(at.x+width+12f,at.y),new Vector2(6f,vp.sizeDelta.y-6f),new Color(1f,1f,1f,0.08f),true})!;
                track.SetValue(null,tr.GetComponent<RectTransform>());
                var th=(GameObject)box.Invoke(null,new object[]{tr.transform,"Thumb",new Vector2(0.5f,1f),new Vector2(0.5f,1f),Vector2.zero,new Vector2(6f,40f),new Color(1f,1f,1f,0.35f),false})!;
                thumb.SetValue(null,th.GetComponent<RectTransform>());thumbImg.SetValue(null,th.GetComponent<UnityEngine.UI.Image>());
            }
            scroll.SetValue(null,defRow>0?Mathf.Clamp(Mathf.FloorToInt(defRow*RowPitch/Step),0,Mathf.Max(0,n-7)):0);
            BuildRows(Mathf.Max(defRow,0)+4);
            applyScroll.Invoke(null,null);
            if(!cardsLogged){cardsLogged=true;MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_TABS: {maps.Count} maps as picture cards, {rows} rows, scroll bar {(n>7?"on":"off")}");}
        }
        catch(Exception x){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_TABS: picture cards not drawn: "+(x.InnerException??x).Message);}
    }
    static bool cardsLogged;
    static IList lazyMaps;static RectTransform lazyContent;static float lazyLeft;static string lazyDef;static int lazyBuilt;static bool scrollHooked;
    static void BuildRows(int rows)
    {
        if(lazyMaps==null||lazyContent==null||lazyContent.Pointer==IntPtr.Zero)return;
        int upTo=Mathf.Min(lazyMaps.Count,rows*3);
        for(int i=lazyBuilt;i<upTo;i++)
        {
            var m=lazyMaps[i];string name=m?.GetType().GetProperty("Name")?.GetValue(m) as string;bool isDef=lazyDef!=null&&name==lazyDef;
            card.Invoke(null,new object[]{lazyContent,m,isDef,lazyLeft+(i%3)*(CardW+ColGap),(i/3)*RowPitch});
            var made=lazyContent.GetChild(lazyContent.childCount-1);made.localScale=new Vector3(CardScale,CardScale,1f);   // pivot is its top-left corner
        }
        if(upTo>lazyBuilt)lazyBuilt=upTo;
    }
    static void AfterScroll()
    {
        try{if(lazyMaps!=null&&lazyBuilt<lazyMaps.Count&&scroll.GetValue(null) is int sc)BuildRows(Mathf.FloorToInt(sc*Step/RowPitch)+4);}
        catch(Exception x){lazyMaps=null;MelonLogger.Warning("FREEDOM_ARROW_LOBBY_TABS: more cards not built: "+(x.InnerException??x).Message);}
    }
    static void Switch(string size)
    {
        if(broken||full==null||size==tab||Count(size)==0)return;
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
