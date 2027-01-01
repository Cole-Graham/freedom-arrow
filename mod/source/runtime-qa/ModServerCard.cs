using System.Reflection;
using HarmonyLib;
using MelonLoader;
namespace FreedomArrow;
// The "Mod server · Freedom Arrow" card on the home screen (Lateralus 28 Dec 2026, thread Lateralus4). It is ArrowQueue's ModStatus card and spoke of ArrowQueue's
// own version. Two reports: "we have a player who gets this?? why is it showing v0.10.31" (that is ArrowQueue's number, its fallback without a connection) and
// "in dev build its saying I have the wrong build even though the build hash matches and version matches".
// 1. ArrowQueue compares its own version, 0.10.31, with the version our hub gives for the players, which is Freedom Arrow's (dev.12). Every 0.9.x was lower, so it
//    never showed; 1.0.0-dev.1 and everything after it is higher, so every player was told to update. It also reads "0.9.16c" as 0.9.0. Api.CompareVersions
//    now has Freedom Arrow's order (FaVersion.cs), and ArrowQueue's own number stands for the installed Freedom Arrow version.
// 2. The card's version and message are written here after ArrowQueue's Fill: always our version, and the real reason when there is no connection. On 28 Dec
//    four players had no Broken Arrow profile (the game's own servers had not signed them in): ArrowQueue then never tries to connect, and it said "The
//    mod's queue server does not answer".
// 3. The player of the first report was connected all the time (log of 28 Dec, 23:39:19 connected, card 23:39:43). ArrowQueue first asks a web address for who
//    is online (/api/online), which our server does not have, and waits 60 s before it asks the connection itself. So every player saw the red text for
//    up to a minute after each start. Signal._http = false is what ArrowQueue sets itself after the first refusal: it now asks the connection at once.
static partial class ModServerCard
{
    const string OwnVersion="0.10.31";
    static string version="";static bool off;static string said="";static int logs;static float firstAt=-1f;
    static FieldInfo fClock,fMsg;static MethodInfo pFresh,pMe;static FieldInfo fOnline,fError;
    public static void Install(HarmonyLib.Harmony h,string installed)
    {
        version=installed;
        try
        {
            var web=AccessTools.Field(AccessTools.TypeByName("ArrowQueue.Signal"),"_http");
            if(web==null||web.FieldType!=typeof(bool?))MelonLogger.Error("FREEDOM_ARROW_MOD_SERVER_LIST_FAILED: ArrowQueue Signal._http not found; the card shows no players in the first minute");
            else{web.SetValue(null,(bool?)false);MelonLogger.Msg("FREEDOM_ARROW_MOD_SERVER_LIST: who is online is asked over the connection from the start (no web list on our server)");}
            var api=AccessTools.TypeByName("ArrowQueue.Api");var status=AccessTools.TypeByName("ArrowQueue.ModStatus");var game=AccessTools.TypeByName("ArrowQueue.Game");
            var compare=api==null?null:AccessTools.Method(api,"CompareVersions",new[]{typeof(string),typeof(string)});
            if(compare==null)MelonLogger.Error("FREEDOM_ARROW_MOD_SERVER_VERSION_FAILED: ArrowQueue Api.CompareVersions not found; the card may ask to update a current build");
            else{h.Patch(compare,prefix:new HarmonyMethod(typeof(ModServerCard),nameof(Order)));MelonLogger.Msg("FREEDOM_ARROW_MOD_SERVER_VERSION installed: prefix on ArrowQueue.Api.CompareVersions (menu only): Freedom Arrow's version order");}
            var fill=status==null?null:AccessTools.Method(status,"Fill");
            fClock=status==null?null:AccessTools.Field(status,"_clock");fMsg=status==null?null:AccessTools.Field(status,"_msg");
            fOnline=AccessTools.Field(api,"Online");pFresh=AccessTools.PropertyGetter(api,"OnlineFresh");fError=AccessTools.Field(api,"LastError");pMe=AccessTools.PropertyGetter(game,"Me");
            if(fill==null||fClock==null||fMsg==null||fOnline==null||pFresh==null||fError==null||pMe==null){MelonLogger.Error("FREEDOM_ARROW_MOD_SERVER_TEXT_FAILED: an ArrowQueue member was not found; the card keeps ArrowQueue's text");return;}
            h.Patch(fill,postfix:new HarmonyMethod(typeof(ModServerCard),nameof(Fill)));
            MelonLogger.Msg("FREEDOM_ARROW_MOD_SERVER_TEXT installed: postfix on ArrowQueue.ModStatus.Fill (home screen card refresh)");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_MOD_SERVER_TEXT_FAILED: not installed. "+e.Message);}
    }
    static bool Order(string a,string b,ref int __result)
    {
        __result=FaVersion.Compare(a==OwnVersion?version:a,b==OwnVersion?version:b);return false;
    }
    static string Of(object o,string property)=>AccessTools.Property(o.GetType(),property)?.GetValue(o) as string??"";
    const string Green="#7CF29A",Amber="#FFC760",Red="#FF7A6A",Grey="#B8C0C6";
    static void Fill()
    {
        if(off)return;
        try
        {
            if(fClock.GetValue(null) is Il2CppTMPro.TMP_Text clock&&clock!=null&&!clock.WasCollected&&clock.text!="v"+version)clock.text="v"+version;
            if(fMsg.GetValue(null) is not Il2CppTMPro.TMP_Text msg||msg==null||msg.WasCollected)return;
            var online=fOnline.GetValue(null);bool fresh=online!=null&&pFresh.Invoke(null,null) is true;
            var (color,line,kind)=fresh?Connected(online):NotConnected();
            Modes(online,fresh,color,line);
            string text=$"<color={color}>{line}</color>";if(fresh)text=$"Freedom Arrow {version} · {Of(online,"myBuild")}\n"+text;
            if(msg.text!=text)msg.text=text;
            if(kind!=said){said=kind;if(logs++<12)MelonLogger.Msg($"FREEDOM_ARROW_MOD_SERVER_TEXT: {kind}{(fresh?$" (mine {version} {Of(online,"myBuild")}, most players {Of(online,"latest")} {Of(online,"latestBuild")})":$" (last error: {fError.GetValue(null) as string??"none"})")}");}
        }
        catch(Exception e){off=true;MelonLogger.Error("FREEDOM_ARROW_MOD_SERVER_TEXT_FAILED: off for this session. "+(e.InnerException??e).Message);}
    }
    static (string,string,string) Connected(object online)
    {
        string mine=Of(online,"myBuild"),theirs=Of(online,"latestBuild"),latest=Of(online,"latest");
        if(theirs==""||theirs==mine)return(Green,FaUi.T("Your build matches","你的版本一致"),"build matches");
        int order=latest==""?0:FaVersion.Compare(version,latest);
        if(order<0)return(Red,FaUi.T($"Most players are on {latest}. Update in the launcher",$"多数玩家使用 {latest}，请在启动器中更新"),"older than most players");
        if(order>0)return(Amber,FaUi.T($"You are on a newer version than most players ({latest})",$"你的版本比多数玩家（{latest}）更新"),"newer than most players");
        return(Red,FaUi.T($"Same version, but your mod files differ (others: {theirs})",$"版本相同，但你的模组文件不同（其他玩家：{theirs}）"),"same version, other files");
    }
    static (string,string,string) NotConnected()
    {
        float now=UnityEngine.Time.unscaledTime;if(firstAt<0f)firstAt=now;var error=fError.GetValue(null) as string;
        if((error??"").Contains("bound to another"))return(Red,FaUi.T("This Steam account is in use on another PC.\nYou will be let in within 20 minutes","此 Steam 账号正在另一台电脑上使用。\n20 分钟内会自动放行"),"account bound to another PC");
        if(error!=null)return(Red,FaUi.T("Can't reach the Freedom Arrow server, trying again.\nYour provider may block it: the free WARP app helps","无法连接 Freedom Arrow 服务器。\n正在自动重试"),"server not reached");
        bool profile;try{profile=pMe.Invoke(null,null)!=null;}catch{profile=false;}
        // the profile comes late for many: up to 88 s after the card in the logs of 28 Dec
        if(!profile&&now-firstAt<120f)return(Grey,FaUi.T("Waiting for Broken Arrow to sign you in…","正在等待 Broken Arrow 登录…"),"waiting for the Broken Arrow profile");
        return profile?(Grey,FaUi.T("Connecting…","正在连接…"),"connecting"):(Red,FaUi.T("Broken Arrow has not signed you in.\nCheck Steam and the game's own servers, then restart","Broken Arrow 尚未登录你的账号。\n请检查 Steam 和游戏服务器，然后重启游戏"),"no Broken Arrow profile");
    }
}
