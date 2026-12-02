using System.Linq;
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
        h.Patch(AccessTools.Method(typeof(SpectatorPlayerInfo),"SetStats"),prefix:new HarmonyMethod(typeof(SpectatorStats),nameof(Before)),postfix:new HarmonyMethod(typeof(SpectatorStats),nameof(After)));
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

    // Plane-sale column (dev.6, Lateralus 2 Dec 2026: "The plane sell income column is overlapping with the conquest income column"). dev.5 placed
    // it one local-position step right of income; the row texts are not laid out that way (log: step -187), so it sat on another column. Now,
    // in world space after the game has written the row: each column's drawn text centre is measured, and the five columns plus the new one
    // are spread evenly over the span the five used (first column stays, the new column takes the old income spot). The team header's icons
    // move with their columns (icon nearest each column's text), and a copy of the coins icon with the F-15C icon heads the new column.
    static readonly System.Collections.Generic.Dictionary<System.IntPtr,Il2CppTMPro.TextMeshProUGUI> planeTexts=new();
    static readonly System.Collections.Generic.HashSet<System.IntPtr> headers=new();
    static float CenterX(Il2CppTMPro.TMP_Text t){t.ForceMeshUpdate();var b=t.textBounds;return t.transform.TransformPoint(b.size.x>0.01f?b.center:Vector3.zero).x;}
    static void After(SpectatorPlayerInfo __instance)
    {
        try{PlaneColumn(__instance);}
        catch(System.Exception e){if(!colSaid){colSaid=true;MelonLogger.Warning("FREEDOM_ARROW_SPECTATOR_STATS plane column: "+e.Message);}}
    }
    static bool colSaid;
    static void PlaneColumn(SpectatorPlayerInfo row)
    {
        var cols=new Il2CppTMPro.TextMeshProUGUI[]{row._capturedZonesText,row._destroyedUnitsText,row._lostUnitsText,row._kdText,row._incomeText};
        if(cols.Any(c=>c==null))return;
        if(!planeTexts.TryGetValue(row.Pointer,out var t)||t==null||t.WasCollected)
        {
            var xs=cols.Select(CenterX).ToArray();float span=xs[4]-xs[0];
            if(Mathf.Abs(span)<1f)return;   // not laid out yet
            var inc=row._incomeText;
            var go=UnityEngine.Object.Instantiate(inc.gameObject,inc.transform.parent,false);go.name="FA_PlaneSaleIncome";
            t=go.GetComponent<Il2CppTMPro.TextMeshProUGUI>();planeTexts[row.Pointer]=t;
            go.transform.position=inc.transform.position;   // the new column takes the income spot
            var dx=new float[5];
            for(int i=0;i<5;i++){dx[i]=xs[0]+i*span/5f-xs[i];var p=cols[i].transform.position;cols[i].transform.position=new Vector3(p.x+dx[i],p.y,p.z);}
            Header(row,xs,dx);
            if(planeTexts.Count==1)MelonLogger.Msg($"FREEDOM_ARROW_SPECTATOR_STATS plane column: columns at {string.Join(", ",xs.Select(x=>x.ToString("0")))} -> 6 columns {span/5f:0} apart");
        }
        float m=PlaneSale.PerMinute(row._playerInfo);
        string txt=m>=0.5f?"+"+Mathf.RoundToInt(m):"-";
        if(t.text!=txt)t.SetText(txt);
    }
    static void Header(SpectatorPlayerInfo row,float[] xs,float[] dx)
    {
        var team=row.GetComponentInParent<SpectatorTeamPanel>();if(team==null||!headers.Add(team.Pointer))return;
        var c=new Vector3[4];
        var icons=new System.Collections.Generic.List<(UnityEngine.UI.Image im,float x)>();
        foreach(var im in team.GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            if(im.GetComponentInParent<SpectatorPlayerInfo>()!=null)continue;
            var r=im.rectTransform;if(r.rect.width<4||r.rect.width>80)continue;
            r.GetWorldCorners(c);icons.Add((im,(c[0].x+c[2].x)/2f));
        }
        var pick=new UnityEngine.UI.Image[5];var names=new string[5];
        float tol=Mathf.Abs(xs[4]-xs[0])/8f;
        for(int i=0;i<5;i++)
        {
            var best=icons.Where(q=>!pick.Contains(q.im)).OrderBy(q=>Mathf.Abs(q.x-xs[i])).FirstOrDefault();
            if(best.im!=null&&Mathf.Abs(best.x-xs[i])<=tol){pick[i]=best.im;names[i]=best.im.name;}
        }
        MelonLogger.Msg($"FREEDOM_ARROW_SPECTATOR_STATS header icons: {string.Join(", ",names.Select(n=>n??"-"))}");
        if(pick[4]!=null)
        {
            var go=UnityEngine.Object.Instantiate(pick[4].gameObject,pick[4].transform.parent,false);go.name="FA_PlaneSaleIcon";
            go.transform.position=pick[4].transform.position;   // the new column's header takes the coins spot
            var img=go.GetComponent<UnityEngine.UI.Image>();img.preserveAspect=true;
            if(Il2CppBrokenArrow.Client.Ecs.UI.IconsLoader.LoadSprite(PlaneSale.Icon,false,img)==null)MelonLogger.Warning("FREEDOM_ARROW_SPECTATOR_STATS: plane icon not found");
        }
        for(int i=0;i<5;i++)if(pick[i]!=null){var p=pick[i].transform.position;pick[i].transform.position=new Vector3(p.x+dx[i],p.y,p.z);}
    }
}
