using System.Text;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppNetworkCommon.Enums;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

// 2 Dec 2026 (Lateralus, thread Lateralus3: "the other team should be able to see the surrender vote in progress", "Start with step 1").
// Step 1 = logging only; changes nothing. Question it answers: does the BA server send the ENEMY team's surrender vote to this client?
// The client's NetworkVotingService.HandleVoteSurrender drops a VotingData whose TeamSide is not the local player's side
// (cmp al,[VotingData+0x1C]; jne, at 0x6AFEFA and 0x6B03F6 in build 27085931), so the vanilla panel never shows it either way.
// FREEDOM_ARROW_SURRENDER_VOTE lines (Latest.log + diagnostic log), at most 80 a session:
//   msg 55 (VoteSurrender) / 56 (VotingSurrenderEnd): mine/enemy, local side, parsed protobuf fields, raw bytes (hex).
//   timer VotingSurrender{Alpha,Bravo}[Cooldown] (types 30-33) appearing/disappearing in NetworkTimeService.Timers, with mine/enemy.
// "enemy" lines in a match where the other team voted = the data reaches us, step 2 (read-only enemy panel) is possible.
static class SurrenderVoteLog
{
    const int Max=80;
    static int lines;
    static readonly Dictionary<int,float> seen=new();

    public static void Install(HarmonyLib.Harmony h)
    {
        var voting=AccessTools.TypeByName("Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.NetworkVotingService")??throw new TypeLoadException("NetworkVotingService");
        var time=AccessTools.TypeByName("Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Scenario.NetworkTimeService")??throw new TypeLoadException("NetworkTimeService");
        var incoming=AccessTools.Method(voting,"OnIncomingMessage")??throw new MissingMethodException("NetworkVotingService.OnIncomingMessage");
        var remote=AccessTools.Method(time,"RemoteTimer")??throw new MissingMethodException("NetworkTimeService.RemoteTimer");
        h.Patch(incoming,prefix:new HarmonyMethod(typeof(SurrenderVoteLog),nameof(Incoming)));
        h.Patch(remote,postfix:new HarmonyMethod(typeof(SurrenderVoteLog),nameof(AfterTimer)));
        MelonLogger.Msg("FREEDOM_ARROW_SURRENDER_VOTE installed: logs vote messages 55/56 and surrender timers 30-33 for both teams; feeds the read-only enemy vote panel");
    }

    public static void Reset()=>seen.Clear();   // a new scene starts with no surrender timers

    static string Mine()
    {
        try{return Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession?.CurrentPlayer?.TeamSide.ToString()??"?";}catch{return "?";}
    }

    static void Incoming(byte __0,Il2CppStructArray<byte> __1)
    {
        if(__0!=55&&__0!=56)return;
        try
        {
            var data=__1==null?Array.Empty<byte>():(byte[])__1;
            var f=Parse(data);string mine=Mine();
            // VotingData: 1 Initiator, 2 TeamSide, 3 AcceptedVotes, 4 RefusedVotes, 5 VotersCount, 6 VotesRequired (ProtoMember numbers, dump.cs).
            // protobuf-net leaves out a field at its default, so a 55 without field 2 is TeamSide 0 = Alpha (dev.3 log: 089E1A189E1A28013001).
            // 56 is not protobuf: byte 0 = TeamSide, then 1 = surrendered (dev.3 log: 0001000000).
            string side=__0==56?(data.Length>0?((TeamSide)data[0]).ToString():"?"):f.TryGetValue(2,out var s)&&s.Count>0?((TeamSide)(int)s[0]).ToString():TeamSide.Alpha.ToString();
            if(__0==56)f=new();
            // Step 2: feed the read-only enemy panel (EnemySurrenderVote.cs) before the log cap; it ignores our own side.
            try
            {
                var ts=__0==56?(data.Length>0?(TeamSide)data[0]:TeamSide.NotDefined):f.TryGetValue(2,out var s2)&&s2.Count>0?(TeamSide)(int)s2[0]:TeamSide.Alpha;
                int N(int k)=>f.TryGetValue(k,out var v)?v.Count:0;
                int V(int k)=>f.TryGetValue(k,out var v)&&v.Count>0?(int)v[0]:0;
                if(__0==55)EnemySurrenderVote.Vote(ts,N(3),N(4),V(5),V(6));else EnemySurrenderVote.End(ts,data.Length>1&&data[1]!=0);
            }
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_ENEMY_SURRENDER update failed: "+e.Message);}
            if(lines>=Max)return;
            string who=side=="?"||mine=="?"?"unknown":side==mine?"mine":"enemy";
            string Get(int k)=>f.TryGetValue(k,out var v)?string.Join(",",v):"-";
            string hex=Convert.ToHexString(data,0,Math.Min(data.Length,96));
            lines++;
            MelonLogger.Msg($"FREEDOM_ARROW_SURRENDER_VOTE msg {__0} ({(__0==55?"VoteSurrender":"VotingSurrenderEnd")}) team {side} = {who}, local {mine}; "
                +$"{(__0==56&&data.Length>1?(data[1]!=0?"surrendered":"vote failed")+"; ":"")}f1 {Get(1)} f3 {Get(3)} f4 {Get(4)} f5 {Get(5)} f6 {Get(6)}; {data.Length} bytes {hex}");
            DiagnosticLog.Write("surrender_vote",new{msg=(int)__0,team=side,who,local=mine,initiator=Get(1),accepted=Get(3),refused=Get(4),voters=Get(5),required=Get(6),bytes=data.Length,hex,t=Time.time});
        }
        catch(Exception e){lines++;MelonLogger.Warning("FREEDOM_ARROW_SURRENDER_VOTE parse failed: "+e.Message);}
    }

    static void AfterTimer(Il2CppSystem.Object __instance)
    {
        try
        {
            var svc=__instance.TryCast<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Scenario.NetworkTimeService>();
            var timers=svc?.Timers;if(timers==null)return;
            string mine=Mine();
            for(int k=30;k<=33;k++)
            {
                var type=(TimerType)k;
                bool has=timers.ContainsKey(type);float v=has?timers[type]:0;
                bool had=seen.TryGetValue(k,out var old);
                if(has==had)continue;   // log only when a surrender timer appears or goes away
                if(has)seen[k]=v;else seen.Remove(k);
                if(k==30||k==32)EnemySurrenderVote.Timer(k==30?TeamSide.Alpha:TeamSide.Bravo,has,v);
                if(lines>=Max)continue;
                string team=k<=31?"Alpha":"Bravo",who=mine=="?"?"unknown":team==mine?"mine":"enemy";
                lines++;
                MelonLogger.Msg($"FREEDOM_ARROW_SURRENDER_VOTE timer {type} ({k}) {(has?"set "+v.ToString("0.#"):"removed")}, team {team} = {who}, local {mine}");
                DiagnosticLog.Write("surrender_timer",new{type=k,name=type.ToString(),state=has?"set":"removed",value=v,team,who,local=mine,t=Time.time});
            }
        }
        catch(Exception e){lines++;MelonLogger.Warning("FREEDOM_ARROW_SURRENDER_VOTE timer read failed: "+e.Message);}
    }

    // Minimal protobuf reader: varints (wire 0), packed varints (wire 2), skips fixed32/64. Field number -> values.
    static Dictionary<int,List<long>> Parse(byte[] b)
    {
        var r=new Dictionary<int,List<long>>();int i=0;
        long Var(){long v=0;int sh=0;while(i<b.Length){byte c=b[i++];v|=(long)(c&0x7F)<<sh;if((c&0x80)==0)break;sh+=7;}return v;}
        void Add(int k,long v){if(!r.TryGetValue(k,out var l))r[k]=l=new();l.Add(v);}
        while(i<b.Length)
        {
            long key=Var();int field=(int)(key>>3),wire=(int)(key&7);
            if(wire==0)Add(field,Var());
            else if(wire==2){int len=(int)Var(),end=Math.Min(b.Length,i+len);while(i<end)Add(field,Var());i=end;}
            else if(wire==5)i+=4;else if(wire==1)i+=8;else break;
        }
        return r;
    }
}
