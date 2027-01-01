using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Economy.Systems;
using Il2CppBrokenArrow.Client.Ecs.Shop.UI;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Aircraft sale rework, part 1 (Lateralus 15 Nov 2026, thread 1571554273639006392, test build only: "when you sell your planes you get 100% of the
// points back, but over a 5 minute window"; 14:30 PST: damaged/unarmed planes 100%, shot-down planes nothing, buy-again delay unchanged, no cap;
// 14:42 PST: "it would be better if we could tweak the engine's actual parameters that control refunds").
// Native RefundSystem.RefundUnit(in Entity, bool onlyCount) RVA 0x6DBEC0 (from the code, work/plane-refund-20261109/REPORT.md):
//   refund = clamp(RefundMultiplier x (Cost x (1 - HealthCostMultiplier x HP lost) - _supplyMul x missing ammo/flare supply), Min%..Max% of Cost)
// and, when onlyCount is false, adds it to the owner's PlayerInfo.Points (0x6DCC87-0x6DCCD2). Those settings are global, so for units of
// category Aircrafts (UnitCategoryType 6) the values in plane-refund.json are swapped in for the call and restored after it (same method as the
// unshipped 0.7 PlaneRefund.cs). For a real sale the instant payment is taken back and paid out evenly over PayoutSeconds (game time), in the same one-second tick as the income.
// The payout time is PlaneRefundTime.Seconds: from the ammunition and fuel used when plane-refund.json has a "Time" block (Lateralus 27 Dec 2026), else PayoutSeconds.
// Helicopters (5), pilots and every other unit keep the native refund. Lost planes: RefundUnit is not called, so nothing is paid (vanilla too).
// HUD (ShopHud.cs calls Hud): RefundRings.cs, right of the points: the points per minute still coming and one ring for each sold plane.
static class PlaneSale
{
    const int MaxLog=300;
    sealed class Settings{public int Category=6;public float Max=100,Min=20,Health=0,Supply=0,Multiplier=1,Seconds=300;public string Icon="US_F15C-Label";}
    sealed class Saved{public bool Swapped;public GameConfig Cfg;public float Max,Min,Health,Multiplier,Supply;}
    sealed class Payout{public PlayerInfo Player;public IntPtr Ptr,Session;public float Amount,Paid,Start,NextLog,Seconds;public int Unit,Id;public string Name,Icon;}
    internal static readonly Dictionary<int,float> PaidTo=new();   // player -> points paid out for sold planes, all matches of the session (AiBuy.Budget reads the difference)
    static Settings s=new();
    static bool on,broken;
    static int logged;
    static readonly object Gate=new();
    static readonly List<Payout> payouts=new();
    static int sales;static readonly List<RefundRings.Refund> mine=new();
    public static int Active=>payouts.Count;
    // points per minute still coming to this player from sold planes (observer / replay rows, SpectatorStats)
    public static float PerMinute(PlayerInfo p){if(!on||broken||p==null)return 0;float m=0;foreach(var q in payouts)if(q.Ptr==p.Pointer)m+=q.Amount/q.Seconds*60f;return m;}
    public static string Icon=>s.Icon;
    public static void Install(HarmonyLib.Harmony harmony,string root)
    {
        var file=Path.Combine(root,"plane-refund.json");if(!File.Exists(file))return;
        var c=JsonNode.Parse(File.ReadAllText(file))!;
        float F(string k,float d)=>c[k]?.GetValue<float>()??d;
        s=new Settings{Category=c["Category"]?.GetValue<int>()??6,Max=F("MaximumRefundPercent",100),Min=F("MinimumRefundPercent",20),
            Health=F("HealthCostMultiplier",0),Supply=F("SupplyMultiplier",0),Multiplier=F("RefundMultiplier",1),Seconds=F("PayoutSeconds",300),Icon=c["HudIcon"]?.GetValue<string>()??"US_F15C-Label"};
        if(!(s.Seconds>0)||s.Max<s.Min)throw new InvalidDataException("plane-refund.json: PayoutSeconds > 0 and Maximum >= Minimum");
        PlaneRefundTime.Load(c["Time"],s.Seconds);
        var m=AccessTools.Method(typeof(RefundSystem),"RefundUnit")??throw new MissingMethodException("RefundSystem.RefundUnit");
        harmony.Patch(m,prefix:new HarmonyMethod(typeof(PlaneSale),nameof(Before)){priority=Priority.First},
            postfix:new HarmonyMethod(typeof(PlaneSale),nameof(After)){priority=Priority.First},
            finalizer:new HarmonyMethod(typeof(PlaneSale),nameof(Finally)));
        on=true;
        MelonLogger.Msg($"FREEDOM_ARROW_PLANE_SALE installed: category {s.Category} refunds use max {s.Max}% min {s.Min}% health x{s.Health} supply x{s.Supply} multiplier {s.Multiplier}, paid over {s.Seconds} s");
        DiagnosticLog.Write("plane_sale_installed",new{s.Category,s.Max,s.Min,s.Health,s.Supply,s.Multiplier,s.Seconds});
    }
    static bool IsPlane(Entity e,out UnitComponent u)
    {
        u=null;if(!e.IsAlive||!e.Has<UnitComponent>())return false;
        u=NativeEcs.Read<UnitComponent>(e);return u?.UnitData!=null&&(int)u.UnitData.CategoryType==s.Category;
    }
    static void Before(in Entity __0,out Saved __state)
    {
        __state=new Saved();
        if(!on||broken||!Runtime.IsApplied)return;
        try
        {
            if(!IsPlane(__0,out _))return;
            var cfg=GameConfig.Instance;if(cfg==null)return;
            __state.Cfg=cfg;__state.Max=cfg.MaximumRefundPercent;__state.Min=cfg.MinimumRefundPercent;__state.Health=cfg.HealthCostMultiplier;
            __state.Multiplier=cfg.RefundMultiplier;__state.Supply=RefundSystem._supplyMul;
            Monitor.Enter(Gate);__state.Swapped=true;
            cfg.MaximumRefundPercent=s.Max;cfg.MinimumRefundPercent=s.Min;cfg.HealthCostMultiplier=s.Health;cfg.RefundMultiplier=s.Multiplier;
            RefundSystem._supplyMul=__state.Supply*s.Supply;
        }
        catch(Exception x){Restore(__state);Fail(x);}
    }
    static void After(in Entity __0,bool __1,float __result,Saved __state)
    {
        if(!__1)try{Commander.Refunded(__0);}catch(Exception x){Fail(x);}   // every unit that goes back, not only planes (CommanderLimits.cs)
        if(__state?.Swapped!=true)return;
        try
        {
            if(!IsPlane(__0,out var u))return;
            if(__1||!(__result>0))
            {
                if(logged<MaxLog&&!__1){logged++;DiagnosticLog.Write("plane_sale",new{t=Time.time,unit=u.UnitData.Id,cost=u.UnitData.Cost,refund=__result,note="nothing to pay"});}
                return;
            }
            var p=u.Owner?.TryCast<PlayerInfo>();if(p==null)return;
            float before=p.Points.Value;p.Points=before-__result;
            float seconds=PlaneRefundTime.Seconds(__0,u.UnitData,out var used);
            payouts.Add(new Payout{Player=p,Ptr=p.Pointer,Session=CurrentSession(),Amount=__result,Start=Time.time,NextLog=Time.time+60,Unit=u.UnitData.Id,Seconds=seconds,Id=++sales,Name=u.UnitData.HUDName?.Trim()??"",
                Icon=string.IsNullOrEmpty(u.UnitData.CurrentThumbnail)?u.UnitData.ThumbnailFileName:u.UnitData.CurrentThumbnail});
            EconomyAudit.PlaneSold(p,u.UnitData.Name,__result,seconds);
            if(logged<MaxLog){logged++;DiagnosticLog.Write("plane_sale",new{t=Time.time,unit=u.UnitData.Id,name=u.UnitData.Name,owner=p.PlayerName,ownerUid=p.UID,bot=p.IsBot,cost=u.UnitData.Cost,refund=__result,
                pointsWithInstant=before,pointsAfterTakeBack=p.Points.Value,perMinute=__result/seconds*60f,seconds,used,active=payouts.Count});}
        }
        catch(Exception x){Fail(x);}
    }
    static Exception Finally(Exception __exception,Saved __state){Restore(__state);return __exception;}
    static void Restore(Saved st)
    {
        if(st==null||!st.Swapped)return;
        try{st.Cfg.MaximumRefundPercent=st.Max;st.Cfg.MinimumRefundPercent=st.Min;st.Cfg.HealthCostMultiplier=st.Health;st.Cfg.RefundMultiplier=st.Multiplier;RefundSystem._supplyMul=st.Supply;}
        finally{st.Swapped=false;Monitor.Exit(Gate);}
    }
    // what sold planes will still pay this player (the general's state, AiGeneral)
    internal static float Coming(int uid){float c=0f;foreach(var q in payouts)if(q.Player!=null&&q.Player.UID==uid)c+=Math.Max(0f,q.Amount-q.Paid);return c;}
    // Main thread. What game time has made due is paid with the income tick, once a second, so that the points move in one step with the flat and the K/D income (Lateralus 31 Dec 2026 21:20, thread Lateralus4: "make all of
    // them tick together at the normal income tick rate"; until then every frame). IncomeTimer comes from FlatEconomy.EconomyAfter. Where no income tick comes (a spectator's PC, flat income off), LateUpdate pays after RefundClock.Wait.
    static readonly RefundClock clock=new();static bool tickSaid,waitSaid;
    // a slow PC has lost game time (CutTime, FlatEconomy.cs): the refunds of players go on by it, those of bots do not
    internal static void LostSeconds(float seconds){foreach(var q in payouts)if(q.Player!=null&&!q.Player.IsBot)q.Start-=seconds;}
    internal static void IncomeTimer(float timer){if(clock.Ticked(timer)&&on&&!broken&&payouts.Count>0)Pay(true);}
    public static void LateUpdate()
    {
        if(!on||broken||payouts.Count==0)return;
        float now=Time.time,first=float.MaxValue;foreach(var q in payouts)first=Math.Min(first,q.Start);
        if(clock.Overdue(now,first))Pay(false);
    }
    static void Pay(bool tick)
    {
        try
        {
            // 15 Nov 2026 test (Lateralus 15:26 PST "it doesn't seem to work at all"): the first version compared the session with a value that
            // started at zero and cleared every payout on the first frame after a sale, so the points were taken back and never paid.
            // Each payout now remembers its own session and is only dropped when that session has really ended.
            var cur=CurrentSession();
            float now=Time.time;clock.Paid(now);
            if(tick?!tickSaid:!waitSaid){if(tick)tickSaid=true;else waitSaid=true;MelonLogger.Msg(tick?"FREEDOM_ARROW_PLANE_SALE refunds are paid with the income tick":$"FREEDOM_ARROW_PLANE_SALE no income tick for {RefundClock.Wait} s: refunds are paid without it until one comes");}
            for(int i=payouts.Count-1;i>=0;i--)
            {
                var q=payouts[i];
                if(q.Session!=cur){payouts.RemoveAt(i);if(logged<MaxLog){logged++;DiagnosticLog.Write("plane_sale_dropped",new{t=now,unit=q.Unit,q.Amount,q.Paid,reason="match ended"});}continue;}
                float due=RefundClock.Due(q.Amount,q.Start,q.Seconds,now),d=due-q.Paid;
                if(d>0){q.Player.Points=q.Player.Points.Value+d;q.Paid=due;int pu=q.Player.UID;PaidTo[pu]=PaidTo.GetValueOrDefault(pu)+d;EconomyAudit.PlanePayout(q.Player,d);}
                if(now>=q.NextLog&&logged<MaxLog){logged++;q.NextLog=now+60;DiagnosticLog.Write("plane_sale_progress",new{t=now,unit=q.Unit,q.Amount,q.Paid,points=q.Player.Points.Value});}
                if(q.Paid>=q.Amount-1e-4f){payouts.RemoveAt(i);if(logged<MaxLog){logged++;DiagnosticLog.Write("plane_sale_paid",new{t=now,unit=q.Unit,q.Amount,seconds=now-q.Start});}}
            }
        }
        catch(Exception x){Fail(x);}
    }
    static IntPtr CurrentSession()
    {
        var g=Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance;
        return g?.GameSession==null?IntPtr.Zero:g.GameSession.Pointer;
    }
    public static void SceneChanged(){payouts.Clear();RefundRings.SceneChanged();}
    internal static void Hud(MainShopButtonUI button,PlayerInfo player)   // called by ShopHud each frame
    {
        if(!on||broken||player==null)return;
        mine.Clear();float now=Time.time;
        foreach(var q in payouts)if(q.Ptr==player.Pointer)mine.Add(new RefundRings.Refund{Id=q.Id,Icon=q.Icon,Name=q.Name,Amount=q.Amount,Paid=q.Paid,Seconds=q.Seconds,Left=Math.Max(0f,q.Seconds-(now-q.Start))});
        RefundRings.Draw(button,mine);
    }
    static void Fail(Exception x)
    {
        if(broken)return;broken=true;
        DiagnosticLog.Write("plane_sale_failed",new{error=x.ToString()});
        MelonLogger.Error("FREEDOM_ARROW_PLANE_SALE_FAILED: native refunds from now on. "+x.Message);
    }
}
