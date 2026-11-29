using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Mod Lobbies page without the group and search systems (Lateralus 22 Nov 2026, thread 1572962048705429598: "the whole group and search
// system for mod lobbies is really pointless, we just want to remove it (but don't remove it from the ranked system)"; "we still want the
// unranked mod lobbies, but everyone just manually joins lobbies"). ArrowQueue's ModPage.Build (decompiled ArrowQueue.dll 0ab2455b, 0.10.31)
// makes the left column: FORMAT squares (Mode_*), the FIND bar (Action), the search Status line, GROUP (GroupHead, Leave, Member0-4,
// MemberName0-4, GroupHint), CREATE YOUR OWN LOBBY (Create) and ONLINE WITH THE MOD (ModHead/ModCount/ModSub). The postfix moves the
// format, find, status and group parts into an inactive holder (ArrowQueue's own refresh can switch them on, they stay hidden) and moves
// Create and the online count up. Who is online keeps its list, without the Invite/Remove buttons (FillPeople postfix). ArrowQueue's
// party backend is unchanged: the Ranked page's group uses it.
static class ModLobbyNoGroup
{
    static FieldInfo fRows,fHint,fOffer,fNextOffer,fHad;static MethodInfo mText;static bool logged;
    static void NoOffer(object v)
    {
        try{fHad!.SetValue(null,v!=null);fOffer!.SetValue(null,false);fNextOffer!.SetValue(null,float.PositiveInfinity);}catch{}
    }
    public static void Install(HarmonyLib.Harmony h)
    {
        var page=AccessTools.TypeByName("ArrowQueue.ModPage");
        var build=page==null?null:AccessTools.Method(page,"Build");var fill=page==null?null:AccessTools.Method(page,"FillPeople");
        fRows=page==null?null:AccessTools.Field(page,"_rows");fHint=page==null?null:AccessTools.Field(page,"_hint");
        mText=AccessTools.Method(AccessTools.TypeByName("ArrowQueue.Text"),"T");
        if(build==null||fill==null){MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP: ArrowQueue ModPage.Build/FillPeople not found; the group and search stay");return;}
        h.Patch(build,postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(AfterBuild)));
        h.Patch(fill,postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(AfterPeople)));
        // Lateralus 28 Nov 2026 16:2x ("this whole search system for mod lobbies is completely pointless we don't need it anymore", screenshot of the
        // "PLAYER SEARCH · MOD / NOT IN THE SEARCH / OPEN TO THE SEARCH" card in a lobby): ArrowQueue's LobbyCard.Pump offers a host who is not
        // searching to open the lobby to the search (_offer, recomputed every 0.25 s, also after a search starts or stops via _hadSearch). The prefix
        // keeps _offer false and stops the recompute. The card still shows for a running search (ranked) and for the lobby map download.
        var card=AccessTools.TypeByName("ArrowQueue.LobbyCard");var pump=card==null?null:AccessTools.Method(card,"Pump");
        fOffer=card==null?null:AccessTools.Field(card,"_offer");fNextOffer=card==null?null:AccessTools.Field(card,"_nextOffer");fHad=card==null?null:AccessTools.Field(card,"_hadSearch");
        if(pump==null||fOffer==null||fNextOffer==null||fHad==null)MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP: ArrowQueue LobbyCard.Pump/_offer not found; the lobby still offers OPEN TO THE SEARCH");
        else h.Patch(pump,prefix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(NoOffer)));
        MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP installed: Mod Lobbies page without group and search, no OPEN TO THE SEARCH card in lobbies (Ranked keeps them)");
    }
    static readonly string[] Hide={"FormatHead","Action","Status","GroupHead","Leave","GroupHint"};
    static void AfterBuild(Transform body)
    {
        try
        {
            var left=body==null?null:body.Find("Left");if(left==null){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP: no Left column");return;}
            var holder=new GameObject("FA hidden group and search");holder.SetActive(false);holder.transform.SetParent(left,false);
            var move=new List<Transform>();
            for(int i=0;i<left.childCount;i++){var c=left.GetChild(i);var n=c.name;if(Array.IndexOf(Hide,n)>=0||n.StartsWith("Mode_")||n.StartsWith("Member"))move.Add(c);}
            foreach(var c in move)c.SetParent(holder.transform,false);
            // Create goes where FORMAT was; ONLINE WITH THE MOD follows it (the same 60/20/24 spacing as before)
            Y(left,"Create",70f);Y(left,"ModHead",130f);Y(left,"ModCount",150f);Y(left,"ModSub",154f);
            if(!logged){logged=true;MelonLogger.Msg($"FREEDOM_ARROW_MOD_LOBBY_NO_GROUP page built: {move.Count} group/search parts hidden");}
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP build: "+e.Message);}
    }
    static void Y(Transform parent,string name,float y)
    {
        var t=parent.Find(name);var rt=t==null?null:t.GetComponent<RectTransform>();
        if(rt!=null)rt.anchoredPosition=new Vector2(rt.anchoredPosition.x,-y);
    }
    static void AfterPeople()
    {
        try
        {
            if(fRows?.GetValue(null) is Transform rows)
                foreach(var t in rows.GetComponentsInChildren<Transform>(true))if(t.name=="Invite"||t.name=="Kick")t.gameObject.SetActive(false);
            if(fHint?.GetValue(null) is Il2CppTMPro.TextMeshProUGUI hint)
                hint.text=mText?.Invoke(null,new object[]{"Игроки в сети с модом. Серые — другая сборка.","Players online with the mod. Grey: another build."}) as string??"Players online with the mod. Grey: another build.";
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP people: "+e.Message);}
    }
}
