using System.Text.Json.Nodes;
using MelonLoader;
namespace FreedomArrow;
// Out-of-date notice (Osama 21 Nov 2026: "in game we should have a notification in the main menu that alerts the player their version is out
// of date" / "Yes, let the launcher update them"). One request at startup to the live manifest; if its "current" release is newer than the
// installed package_version, the main menu shows Text above the version label (conquest/VersionLabel.cs). Offline, a failed request or a
// dev/test build (version with a suffix) shows nothing.
public static class UpdateNotice
{
    public static string Text { get; private set; }
    static bool gameUpdated;
    // Lateralus 17 Dec 2026 (Steam build 27471703 turned the mod off with only a log line): when the game binary no longer matches the
    // package, the main menu says so. This notice wins over the out-of-date notice. Called from Runtime.Apply's GameAssembly check.
    // 31 Dec 2026 (Lateralus "Yes I want both", thread 1568104480459722894): the game's own version number is compared with "game_version" in
    // compatibility.json. The list of older game files that stood here missed 1.5.0.1, so its players were told to wait for our patch.
    public static void GameUpdated(string gameHash,string wanted)
    {
        if(gameUpdated)return;
        gameUpdated=true;
        string have=UnityEngine.Application.version;
        var h=Parse(have);var w=Parse(wanted);
        string kind;
        if(h!=null&&w!=null&&Newer(w,h))
        {
            kind="older game, update-in-Steam";
            Text=$"Your Broken Arrow is out of date ({have}, Freedom Arrow needs {wanted}). Close the game and update Broken Arrow in Steam.\n你的 Broken Arrow 版本过旧（{have}，Freedom Arrow 需要 {wanted}）。请关闭游戏，在 Steam 中更新 Broken Arrow。";
        }
        else if(h!=null&&w!=null&&Newer(h,w))
        {
            kind="newer game, wait-for-patch";
            Text="Vanilla game updated. Freedom Arrow will not function until the FA developers release a compatibility patch.\n原版游戏已更新。在 FA 开发者发布兼容补丁之前，Freedom Arrow 无法运行。";
        }
        else
        {
            kind="same or unknown version, check-the-files";
            Text="Your Broken Arrow files are not the ones Freedom Arrow needs. Close the game and use Verify integrity of game files in Steam. If this stays, wait for a Freedom Arrow patch.\n你的 Broken Arrow 文件与 Freedom Arrow 所需的不一致。请关闭游戏，在 Steam 中验证游戏文件的完整性。如果仍然出现此提示，请等待 Freedom Arrow 补丁。";
        }
        MelonLogger.Warning($"FREEDOM_ARROW_GAME_UPDATED_NOTICE: GameAssembly.dll ({gameHash[..8]}) does not match this package; game {have}, needed {wanted}: {kind} notice shown in the main menu");
    }
    public static void Start(string installed)
    {
        var have=Parse(installed);if(have==null)return;
        _=Check(installed,have);
    }
    static async Task Check(string installed,int[] have)
    {
        {
            try
            {
                using var http=FaSite.Http(TimeSpan.FromSeconds(15));string json=null;
                // asked at the start, before the lobby connection has found its address: so each is tried here
                foreach(var root in FaSite.Roots)try{json=await http.GetStringAsync(root+"/manifest/live.json");break;}catch when(root!=FaSite.Roots[^1]){}
                var current=JsonNode.Parse(json)?["current"]?.GetValue<string>();
                var live=Parse(current);
                if(gameUpdated)MelonLogger.Msg($"FREEDOM_ARROW_UPDATE_NOTICE installed {installed}, live {current}: game-updated notice shown instead");
                else if(live!=null&&Newer(live,have))
                {
                    Text=$"Freedom Arrow {current} is available. Close the game and press PLAY in the launcher to update.\nFreedom Arrow {current} 已发布。请关闭游戏，在启动器中点击 PLAY 更新。";
                    MelonLogger.Msg($"FREEDOM_ARROW_UPDATE_NOTICE installed {installed}, live {current}: notice shown in the main menu");
                }
                else MelonLogger.Msg($"FREEDOM_ARROW_UPDATE_NOTICE installed {installed}, live {current}: up to date");
            }
            catch(Exception e){MelonLogger.Msg("FREEDOM_ARROW_UPDATE_NOTICE live version not read: "+e.GetType().Name);}
        }
    }
    // "0.9.4", "0.9.4.1" or a lettered hotfix "0.9.4b" (Lateralus 22 Nov 2026: hotfixes are 0.9.4b, 0.9.4c, ...; the letter is compared as
    // one more number, b = 1, c = 2, so 0.9.4 < 0.9.4b < 0.9.4c < 0.9.5). Anything else (0.9.4-dev.3, -test10) is not compared.
    static int[] Parse(string v)
    {
        if(string.IsNullOrEmpty(v))return null;
        var parts=v.Split('.');int letter=0;
        var last=parts[^1];
        if(last.Length>1&&last[^1]>='b'&&last[^1]<='z'&&char.IsDigit(last[^2])){letter=last[^1]-'a';parts[^1]=last[..^1];}
        var n=new int[parts.Length+(letter>0?1:0)];
        for(int i=0;i<parts.Length;i++)if(!int.TryParse(parts[i],out n[i]))return null;
        if(letter>0)n[^1]=letter;
        return n;
    }
    // false too when one of them is no release version (LobbyVersion.cs)
    internal static bool Newer(string a,string b)=>Parse(a) is {} x&&Parse(b) is {} y&&Newer(x,y);
    static bool Newer(int[] a,int[] b)
    {
        for(int i=0;i<Math.Max(a.Length,b.Length);i++)
        {
            int x=i<a.Length?a[i]:0,y=i<b.Length?b[i]:0;
            if(x!=y)return x>y;
        }
        return false;
    }
}
