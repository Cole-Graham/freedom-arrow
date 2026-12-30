using Il2CppBrokenArrow.Client.Ecs.UI.Menu.BattleEnd;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.BattleEnd.Tabs.Scores;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The final score on the screen after a match (Lateralus 29 Dec 2026: "the final score is cut off with elipsis sometimes, that shouldn't happen"): the game cuts a text that is wider than its text field, so 148 shows and
// 300 becomes "3...". The two numbers may now use the whole coloured box; only when one is still too wide do both get the same smaller size. Native texts of EndMatchReasonPanel, no hook: looked at twice a second while
// the screen is up (live and from a replay). Logs FREEDOM_ARROW_END_SCORE: the first fit of a screen, the first error (then off).
static class EndScore
{
    const float Use=.92f;   // the part of the coloured box a number may fill
    static bool broken;static float next;static EndMatchReasonPanel panel;static float size;static string fitted="";
    public static void Tick()
    {
        if(broken||Time.unscaledTime<next)return;next=Time.unscaledTime+.5f;
        try
        {
            if(!BattleEndScreen.Active){panel=null;fitted="";return;}
            if(!FaUi.Alive(panel)){fitted="";panel=UnityEngine.Object.FindObjectOfType<EndMatchReasonPanel>();if(!FaUi.Alive(panel)){panel=null;return;}}
            var a=panel._playerTeamVictoryPointsText;var b=panel._enemyTeamVictoryPointsText;if(a==null||b==null)return;
            string now=a.text+"|"+b.text;if(now==fitted||string.IsNullOrEmpty(a.text)||string.IsNullOrEmpty(b.text))return;
            if(fitted=="")size=Mathf.Max(a.fontSize,b.fontSize);   // the game's size
            float scale=Mathf.Min(1f,Mathf.Min(Room(a,panel._playerTeamBackground,size),Room(b,panel._enemyTeamBackground,size)));
            foreach(var t in new[]{a,b}){t.enableAutoSizing=false;t.enableWordWrapping=false;t.overflowMode=TextOverflowModes.Overflow;t.fontSize=size*scale;}
            if(fitted=="")MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_END_SCORE {now}: size {size:0.#} x {scale:0.##}, text field {a.rectTransform.rect.width:0} wide, box {Box(a,panel._playerTeamBackground):0}"));
            fitted=now;
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_END_SCORE off: "+e.Message);}
    }
    // how much of its size a number may keep: 1 or more = it fits
    static float Room(TextMeshProUGUI t,UnityEngine.UI.Image box,float size)
    {
        t.enableAutoSizing=false;t.enableWordWrapping=false;t.fontSize=size;
        float want=t.GetPreferredValues(t.text).x;return want<=0f?1f:Box(t,box)*Use/want;
    }
    // the width of the coloured box in the units of the text
    static float Box(TextMeshProUGUI t,UnityEngine.UI.Image box)
    {
        float own=t.rectTransform.rect.width;if(box==null)return own;
        float s=t.transform.lossyScale.x;return s<=0f?own:Mathf.Max(own,box.rectTransform.rect.width*box.transform.lossyScale.x/s);
    }
}
