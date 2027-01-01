using Il2CppBrokenArrow.Client.Ecs.Configs.UserItems;
using Il2CppBrokenArrow.MissionEditor.Storage;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The DLC a map needs (Lateralus 1 Jan 2027, thread Lateralus4: "for ranked, the map chosen is not a DLC map if the host doesn't have the DLC", then "yes build it").
// The game asks only the host: ScenarioDlcChecker skips everybody else, and without the DLC the launch does nothing (30 and 31 Dec 2026: a ranked match on Kadaga and two DeepSeek launches on Daugavpils).
// - maps.json has each map's DLC numbers ("dlc", from the map file): 2 Baltic Battalion (free), 3 Russian Guard, 4 War on Air.
// - What this player has: the game's own question (UserItemsConfig.TryGetNotOwnedDLC), every 30 s in the menus, because a DLC can be added while the game runs. Until it answers nothing is refused.
// - Told to the matchmaking server (hub SetDlc) in each hub session and when it changes: in ranked it makes a player the host who can start the map. The DeepSeek lobby draws only maps its host can start.
// No hook. Log: FREEDOM_ARROW_DLC at the first answer and each change; the first error, then off (every map is allowed, as before).
static class MapDlc
{
    const int Last=5;   // ContentMembership.DLC5, the last the game knows
    static int[] owned;static object told;static string toldWhat="";static float next;static bool broken;
    public static void Tick(float now)
    {
        if(broken)return;
        if(now>=next)
        {
            next=now+30f;
            try
            {
                var market=ScenarioDlcChecker._gameMarketService;var profile=ScenarioDlcChecker._profileUserData;if(market==null||profile?.Items==null)return;
                UserItemsConfig.TryGetNotOwnedDLC(market.MarketType,profile,out var missing);if(missing==null)return;
                var no=new HashSet<int>();foreach(var c in missing)if(c!=null)no.Add((int)c.ContentMembership);
                var has=Enumerable.Range(2,Last-1).Where(i=>!no.Contains(i)).ToArray();
                if(owned==null||!owned.SequenceEqual(has)){owned=has;MelonLogger.Msg($"FREEDOM_ARROW_DLC this player has: {(has.Length==0?"none":string.Join(", ",has))} (2 Baltic Battalion, 3 Russian Guard, 4 War on Air)");}
            }
            catch(Exception e){broken=true;owned=null;MelonLogger.Warning("FREEDOM_ARROW_DLC not readable, no map is left out on this PC: "+e.Message);return;}
        }
        if(owned==null)return;
        var link=RankedMenu.Link;string what=string.Join(",",owned);if(link==null||ReferenceEquals(link,told)&&what==toldWhat)return;
        if(RankedMenu.HubCall("SetDlc",_=>{},owned)){told=link;toldWhat=what;}
    }
    // can this player be the host on this map?
    public static bool CanHost(string scenario)=>owned==null||MapSizes.DlcOf(scenario).All(i=>owned.Contains(i));
}
