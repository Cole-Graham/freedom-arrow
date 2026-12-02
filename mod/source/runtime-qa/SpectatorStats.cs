using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.GameMode;
using Il2CppBrokenArrow.Client.Ecs.UI.HUD;
using Il2CppNetworkCommon.Enums;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Lateralus 2 Dec 2026 (thread Lateralus UI, "implement the proposal"): the observer / replay player rows (SpectatorPlayerInfo) show the BA
// server's FightStatisticShort, which does not know FA's conquest. See docs/engine/spectator-stats.md. SetStats(captured, destruction, losses,
// kd, income, score) (RVA 0x666370, called directly by UpdateStats) gets FA values in a prefix:
// - flag: zones the player's team holds now (ConquestMode._capturedZones); FA does not credit a capture to one player.
// - explosion / skull: the server's destruction and losses are kept. Once a minute the log compares each team's server destruction sum with
//   the client's own count (ConquestMode._destructionPoints, from this client's data and prices), to check the server prices FA units right.
// - scales: destruction / losses worked out here; no losses = -1, which the game shows as its star (the server sent 0).
// - coins: income per minute from the player's own PlayerInfo.PlayerIncome (FA income is the engine's own; the game multiplies by 60), and the
//   team's conquest score (ConquestMode._victoryPoints) as the score.
// - plane column (Lateralus 2 Dec 14:0x: "add a second column that shows the extra income from selling planes"): a copy of the income text
//   right of it with the points per minute still coming from sold planes (PlaneSale payouts run for every player), and in the team header a
//   copy of the coins icon with the F-15C map icon the shop HUD uses. Placed one column step (kd -> income) to the right; inside a layout
//   group it is simply the next sibling.
// The mode is taken from ConquestMode / WarGoalsMode.OnTimerTick. Without a mode (or on any error) the server's values stay.
static class SpectatorStats
{
    static ConquestMode conquest;static WarGoalsMode war;static bool saidOn;static float nextCompare;
    static readonly System.Collections.Generic.Dictionary<int,(TeamSide side,int destr)> serverDestr=new();
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(SpectatorPlayerInfo),"SetStats"),prefix:new HarmonyMethod(typeof(SpectatorStats),nameof(Before)));
        h.Patch(AccessTools.Method(typeof(ConquestMode),"OnTimerTick"),postfix:new HarmonyMethod(typeof(SpectatorStats),nameof(Conquest)));
        h.Patch(AccessTools.Method(typeof(WarGoalsMode),"OnTimerTick"),postfix:new HarmonyMethod(typeof(SpectatorStats),nameof(War)));
        MelonLogger.Msg("FREEDOM_ARROW_SPECTATOR_STATS: observer rows show FA zones, K/D, income and conquest score");
    }
    static void Conquest(ConquestMode __instance){conquest=__instance;war=null;}
    static void War(WarGoalsMode __instance){war=__instance;conquest=null;}
    static Il2CppSystem.Collections.Generic.Dictionary<TeamSide,Il2CppSystem.Collections.Generic.HashSet<int>> Owners()=>
        conquest!=null&&!conquest.WasCollected?conquest._capturedZones:war!=null&&!war.WasCollected?war._capturedZones:null;
    static Il2CppSystem.Collections.Generic.Dictionary<TeamSide,int> Victory()=>
        conquest!=null&&!conquest.WasCollected?conquest._victoryPoints:war!=null&&!war.WasCollected?war._victoryPoints:null;
    static Il2CppSystem.Collections.Generic.Dictionary<TeamSide,int> Destruction()=>
        conquest!=null&&!conquest.WasCollected?conquest._destructionPoints:war!=null&&!war.WasCollected?war._destructionPoints:null;
    static void Before(SpectatorPlayerInfo __instance,ref int __0,int __1,int __2,ref float __3,ref float __4,ref float __5)
    {
        try
        {
            // K/D needs no mode
            __3=__2>0?(float)__1/__2:__1>0?-1f:0f;
            var ci=__instance?._clientInfo;if(ci==null)return;var side=ci.TeamSide;
            if(side!=TeamSide.Alpha&&side!=TeamSide.Bravo)return;
            var own=Owners();
            if(own!=null&&own.TryGetValue(side,out var z)&&z!=null)__0=z.Count;
            var vp=Victory();if(vp!=null&&vp.TryGetValue(side,out int score))__5=score;
            var pi=__instance._playerInfo;if(pi!=null&&!pi.IsBot)__4=pi.PlayerIncome.Value;   // per second; the game shows x60
            serverDestr[ci.Id]=(side,__1);
            PlaneColumn(__instance,pi);
            if(!saidOn){saidOn=true;MelonLogger.Msg($"FREEDOM_ARROW_SPECTATOR_STATS first row {ci.Id}: zones {__0}, destruction {__1}, losses {__2}, kd {__3:0.00}, income {__4*60:0}/min, score {__5}");}
            Compare();
        }
        catch(System.Exception e){if(!failSaid){failSaid=true;MelonLogger.Warning("FREEDOM_ARROW_SPECTATOR_STATS: "+e.Message);}}
    }
    static bool failSaid;static int compared;
    static void Compare()
    {
        if(Time.unscaledTime<nextCompare)return;
        var d=Destruction();
        if(d!=null&&compared<60)
        {
            compared++;
            int ca=d.TryGetValue(TeamSide.Alpha,out int a)?a:-1,cb=d.TryGetValue(TeamSide.Bravo,out int b)?b:-1;
            int sa=0,sb=0;foreach(var v in serverDestr.Values){if(v.side==TeamSide.Alpha)sa+=v.destr;else sb+=v.destr;}
            MelonLogger.Msg($"FREEDOM_ARROW_SPECTATOR_STATS destruction server/client: Alpha {sa}/{ca}, Bravo {sb}/{cb}");
        }
        nextCompare=Time.unscaledTime+60f;
    }

    static readonly System.Collections.Generic.Dictionary<System.IntPtr,Il2CppTMPro.TextMeshProUGUI> planeTexts=new();
    static readonly System.Collections.Generic.HashSet<System.IntPtr> headers=new();
    static float Step(SpectatorPlayerInfo row)
    {
        var a=row._kdText?.rectTransform;var b=row._incomeText?.rectTransform;
        return a==null||b==null?0:b.localPosition.x-a.localPosition.x;
    }
    static void PlaneColumn(SpectatorPlayerInfo row,Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo pi)
    {
        var inc=row._incomeText;if(inc==null)return;
        if(!planeTexts.TryGetValue(row.Pointer,out var t)||t==null||t.WasCollected)
        {
            var go=UnityEngine.Object.Instantiate(inc.gameObject,inc.transform.parent,false);go.name="FA_PlaneSaleIncome";
            t=go.GetComponent<Il2CppTMPro.TextMeshProUGUI>();planeTexts[row.Pointer]=t;
            go.transform.SetSiblingIndex(inc.transform.GetSiblingIndex()+1);
            bool laid=inc.transform.parent.GetComponent<LayoutGroup>()!=null;
            float step=Step(row);
            if(!laid&&step>1f){var lp=inc.rectTransform.localPosition;t.rectTransform.localPosition=new Vector3(lp.x+step,lp.y,lp.z);}
            Header(row,step,laid);
            if(planeTexts.Count==1)MelonLogger.Msg($"FREEDOM_ARROW_SPECTATOR_STATS plane column: step {step:0}, layout group {laid}, row width {(row.transform as RectTransform)?.rect.width??0:0}");
        }
        float m=pi==null?0:PlaneSale.PerMinute(pi);
        string txt=m>=0.5f?"+"+Mathf.RoundToInt(m):"-";
        if(t.text!=txt)t.SetText(txt);
    }
    // the coins icon above the income column: an Image in the team panel (outside the rows) at the income text's x
    static void Header(SpectatorPlayerInfo row,float step,bool laid)
    {
        var team=row.GetComponentInParent<SpectatorTeamPanel>();if(team==null||!headers.Add(team.Pointer))return;
        var inc=row._incomeText.rectTransform;var c=new Vector3[4];inc.GetWorldCorners(c);float x=(c[0].x+c[2].x)/2f;
        UnityEngine.UI.Image best=null;float bd=float.MaxValue;
        foreach(var im in team.GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            if(im.GetComponentInParent<SpectatorPlayerInfo>()!=null)continue;
            var r=im.rectTransform;if(r.rect.width<4||r.rect.width>80)continue;
            r.GetWorldCorners(c);float d=Mathf.Abs((c[0].x+c[2].x)/2f-x);if(d<bd){bd=d;best=im;}
        }
        if(best==null||bd>40f){MelonLogger.Warning($"FREEDOM_ARROW_SPECTATOR_STATS: no header icon above the income column (nearest {bd:0} px)");return;}
        var go=UnityEngine.Object.Instantiate(best.gameObject,best.transform.parent,false);go.name="FA_PlaneSaleIcon";
        go.transform.SetSiblingIndex(best.transform.GetSiblingIndex()+1);
        var img=go.GetComponent<UnityEngine.UI.Image>();img.preserveAspect=true;
        if(Il2CppBrokenArrow.Client.Ecs.UI.IconsLoader.LoadSprite(PlaneSale.Icon,false,img)==null)MelonLogger.Warning("FREEDOM_ARROW_SPECTATOR_STATS: plane icon not found; coins icon kept");
        if(!best.transform.parent.GetComponent<LayoutGroup>()&&step>1f)
        {   // the row's step in this header's space
            var lp=best.rectTransform.localPosition;float k=inc.lossyScale.x/Mathf.Max(1e-4f,best.rectTransform.lossyScale.x);
            go.transform.localPosition=new Vector3(lp.x+step*k,lp.y,lp.z);
        }
        MelonLogger.Msg($"FREEDOM_ARROW_SPECTATOR_STATS plane header icon next to '{best.name}' ({bd:0} px from the income column)");
    }
}
