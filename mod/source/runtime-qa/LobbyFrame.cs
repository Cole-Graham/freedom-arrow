using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Lobby frame, proposal E (Lateralus 17 Dec 2026, thread Lateralus UI: "Keeps both team's flag rows on left side, but moves them up closer to
// the map card", "Move the ready panel to the left below the flag rows", "remove the freedom arrow version from the bottom middle (only from
// lobbies), and move the leave lobby button down", "create breathing space between both team columns, such as by moving everything on the
// left and right closer to the edge of the screen"; "E looks like a good start, queue it up"). Mock-up: work/lobby-redesign-1217/v3_E.png.
// Every pass (0.25 s, LobbyCards) each piece is measured in root-canvas units (1920 x 1080, origin at the centre, y up) and moved only when
// it is more than 1 unit off, so the game's own rebuilds are followed and nothing drifts:
// - LobbySettings (lobby name, map card, flag rows, settings): map card left edge at -940 (the screen edge + 20).
// - Flag rows (_forcesContainer): top 12 under the map card.
// - READY panel (NetworkStatusTopPanel, shared with other screens): left with the map card, top 14 under the flag rows' lowest element.
// - Chat (LobbyScreen._chat): right edge at 940, top at 422 (level with the team banners). Wait list / observers: right 940, 24 under the chat.
// - LEAVE LOBBY: bottom 10 above the screen edge. The FA version line is not drawn in a lobby (conquest/VersionLabel.cs).
// A piece inside a layout group is not moved (logged once), except the flag rows, which leave their parent's layout (ignoreLayout).
// Every moved piece goes back to where it was when the player leaves the lobby (RestoreFrame), so other screens keep their layout.
// Logs: FREEDOM_ARROW_LOBBY_LAYOUT frame ... once per piece and move; errors once (LobbyCards' Say).
static partial class RankedMenu
{
    static LobbyScreen lobbyScreen;
    static readonly Dictionary<IntPtr,(RectTransform rt,Vector2 pos,bool ignored)> frameMoved=new();
    static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> fc=new(4);
    // a piece's box in root-canvas units: (left, bottom, right, top)
    static bool FrameBox(RectTransform rt,RectTransform root,out Rect r)
    {
        r=default;if(rt==null||rt.WasCollected||!rt.gameObject.activeInHierarchy)return false;
        rt.GetWorldCorners(fc);var a=root.InverseTransformPoint(fc[0]);var b=root.InverseTransformPoint(fc[2]);var c=root.rect.center;
        r=Rect.MinMaxRect(a.x-c.x,a.y-c.y,b.x-c.x,b.y-c.y);return true;
    }
    // the map card of the lobby on the screen now: x and y from the top left corner of the canvas, y down
    internal static Sprite MapPicture(){var i=lobbyScreen==null||lobbyScreen.WasCollected?null:lobbyScreen._lobbySettings?._customGameMapPreview;return i==null?null:i.sprite;}
    internal static bool MapCard(out Rect r)
    {
        r=default;var ls=lobbyScreen;if(ls==null||ls.WasCollected||!ls.gameObject.activeInHierarchy)return false;
        var canvas=ls.GetComponentInParent<Canvas>();if(canvas==null)return false;var root=canvas.rootCanvas.GetComponent<RectTransform>();
        if(!FrameBox(ls._lobbySettings?._customGameMapPreview?.rectTransform,root,out var m)||m.width<50f)return false;
        r=new Rect(m.xMin+root.rect.width/2f,root.rect.height/2f-m.yMax,m.width,m.height);return true;
    }
    // a layer of ours inside the game's lobby screen, its origin in the top left corner of the canvas (y down): it shows, fades and hides with the screen, and the game's own windows lie over it
    internal static RectTransform LobbyLayer(string name)
    {
        var ls=lobbyScreen;if(ls==null||ls.WasCollected||!ls.gameObject.activeInHierarchy)return null;
        var canvas=ls.GetComponentInParent<Canvas>();if(canvas==null)return null;var root=canvas.rootCanvas.GetComponent<RectTransform>();
        var go=new GameObject(name);var rt=go.AddComponent<RectTransform>();rt.SetParent(ls.transform,false);go.AddComponent<LayoutElement>().ignoreLayout=true;
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0f,1f);rt.sizeDelta=Vector2.zero;rt.position=root.TransformPoint(new Vector3(root.rect.xMin,root.rect.yMax,0f));rt.SetAsLastSibling();return rt;
    }
    // the left column of the lobby screen while it shows (LobbyOptionsBox.cs)
    internal static LobbySettings LobbyPanel=>LobbyReady?lobbyScreen._lobbySettings:null;
    internal static bool LobbyReady=>lobbyScreen!=null&&!lobbyScreen.WasCollected&&lobbyScreen.gameObject.activeInHierarchy;
    static void Shift(string what,RectTransform rt,RectTransform root,float dx,float dy,bool leaveLayout=false)
    {
        if(Mathf.Abs(dx)<1f&&Mathf.Abs(dy)<1f)return;
        var lg=rt.parent==null?null:rt.parent.GetComponent<LayoutGroup>();
        var le=rt.GetComponent<LayoutElement>();
        if(lg!=null&&(le==null||!le.ignoreLayout))
        {
            if(!leaveLayout){Say("frame-lg-"+what,$"frame {what}: inside layout group {lg.GetIl2CppType().Name} on {rt.parent.name}, not moved");return;}
            le??=rt.gameObject.AddComponent<LayoutElement>();
            if(!frameMoved.ContainsKey(rt.Pointer))frameMoved[rt.Pointer]=(rt,rt.anchoredPosition,true);
            le.ignoreLayout=true;Say("frame-ig-"+what,$"frame {what}: left the layout of {rt.parent.name}");
        }
        if(!frameMoved.ContainsKey(rt.Pointer))frameMoved[rt.Pointer]=(rt,rt.anchoredPosition,false);
        var w=root.TransformVector(new Vector3(dx,dy,0f));var l=rt.parent==null?w:rt.parent.InverseTransformVector(w);
        rt.anchoredPosition+=new Vector2(l.x,l.y);
        Say("frame-mv-"+what,$"frame {what}: moved {dx:0},{dy:0} canvas units");
    }
    static void LobbyFrame()
    {
        if(lobbyScreen==null||lobbyScreen.WasCollected)lobbyScreen=UnityEngine.Object.FindObjectOfType<LobbyScreen>();
        var ls=lobbyScreen;if(ls==null||!ls.gameObject.activeInHierarchy)return;
        var canvas=ls.GetComponentInParent<Canvas>();if(canvas==null)return;var root=canvas.rootCanvas.GetComponent<RectTransform>();
        float H=root.rect.height/2f,Wd=root.rect.width/2f;
        // left column: the whole LobbySettings panel, so its pieces keep their order
        var set=ls._lobbySettings;var map=set?._customGameMapPreview?.rectTransform;
        if(set!=null&&FrameBox(map,root,out var m))
        {
            Shift("settings",Rt(set),root,(-Wd+20f)-m.xMin,0f);
            if(!FrameBox(map,root,out m))return;
            var fb=set._forcesContainer==null?null:set._forcesContainer.GetComponent<RectTransform>();
            if(FrameBox(fb,root,out var f))
            {
                // the flag rows' own top: the highest visible child (the container's rect can be larger than the rows)
                float top=float.MinValue,bot=float.MaxValue;
                foreach(var c in fb.GetComponentsInChildren<RectTransform>(false))
                    if(c!=fb&&FrameBox(c,root,out var cr)&&cr.height>1f&&cr.height<200f){top=Mathf.Max(top,cr.yMax);bot=Mathf.Min(bot,cr.yMin);}
                // under the map card, or under our "Show in Mod Lobbies list" box when it shows (host of a non-ranked lobby; dev.4 fix, Lateralus
                // 17 Dec: "we forgot to account for mod lobbies list button")
                float below=m.yMin;var mb=ModLobbyNoGroup.ShownBox;if(FrameBox(mb,root,out var mbr))below=Mathf.Min(below,mbr.yMin);
                if(top>float.MinValue)
                {
                    Shift("flags",fb,root,0f,(below-12f)-top,leaveLayout:true);
                    bot+=(below-12f)-top;
                    foreach(var tp in UnityEngine.Object.FindObjectsOfType<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.NetworkStatusTopPanel>())
                    {
                        // the panel's own rect is a full-width strip; its visible box is the union of its drawn children narrower than 800 units
                        // (dev.4 aligned the strip, so the box stayed in the middle)
                        var trt=Rt(tp);if(!FrameBox(trt,root,out _))continue;
                        float x0=float.MaxValue,y1=float.MinValue,x1=float.MinValue;
                        foreach(var g in tp.GetComponentsInChildren<Graphic>(false))
                            if(FrameBox(g.rectTransform,root,out var gr)&&gr.width>1f&&gr.width<800f&&g.color.a>0.01f){x0=Mathf.Min(x0,gr.xMin);x1=Mathf.Max(x1,gr.xMax);y1=Mathf.Max(y1,gr.yMax);}
                        if(x0==float.MaxValue)continue;
                        Say("frame-readybox",$"frame ready: visible box {x1-x0:0} wide, left {x0:0}, top {y1:0}");
                        Shift("ready",trt,root,m.xMin-x0,(bot-14f)-y1);break;
                    }
                }
            }
        }
        // right column
        var chat=Rt(ls._chat);
        if(FrameBox(chat,root,out var ch))
        {
            Shift("chat",chat,root,(Wd-20f)-ch.xMax,(H-118f)-ch.yMax);
            var wp=Rt(ls._teamWaitPanel);
            if(FrameBox(chat,root,out ch)&&FrameBox(wp,root,out var w))Shift("observers",wp,root,(Wd-20f)-w.xMax,(ch.yMin-24f)-w.yMax);
        }
        // LEAVE LOBBY at the bottom
        var leave=Rt(ls._leaveLobbyButton);
        if(FrameBox(leave,root,out var lv))Shift("leave",leave,root,0f,(-H+10f)-lv.yMin);
    }
    // the gap between the 40-unit banner and the first slot: 10 units (the averages strip that used it is now inside the bar)
    static void HeaderGap(TeamIdentifier id)
    {
        if(id==null||id.WasCollected||!id.gameObject.activeInHierarchy)return;
        var idRt=Rt(id);var box=idRt.parent==null?null:idRt.parent.GetComponent<RectTransform>();var vlg=box==null?null:box.GetComponent<VerticalLayoutGroup>();
        var slot=box==null?null:box.GetComponentInChildren<LobbySlotView>();
        var canvas=id.GetComponentInParent<Canvas>();if(vlg==null||slot==null||canvas==null)return;var root=canvas.rootCanvas.GetComponent<RectTransform>();
        if(!FrameBox(idRt,root,out var hb)||!FrameBox(Rt(slot),root,out var sb))return;
        float gap=hb.yMin-sb.yMax;if(Mathf.Abs(gap-10f)<1f)return;
        float ns=Mathf.Max(0f,vlg.spacing-(gap-10f));if(Mathf.Abs(ns-vlg.spacing)<0.5f)return;
        Say("gap-"+id.TeamSide,$"header gap {id.TeamSide}: {gap:0} units, {box.name} spacing {vlg.spacing:0} -> {ns:0}");
        vlg.spacing=ns;LayoutRebuilder.MarkLayoutForRebuild(box);
    }
    static void RestoreFrame()
    {
        if(frameMoved.Count==0)return;
        foreach(var kv in frameMoved)
            try{var (rt,pos,ig)=kv.Value;if(rt==null||rt.WasCollected)continue;rt.anchoredPosition=pos;if(ig){var le=rt.GetComponent<LayoutElement>();if(le!=null)le.ignoreLayout=false;}}catch{}
        MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_LAYOUT frame: {frameMoved.Count} pieces put back (left the lobby, or another menu is open)");
        frameMoved.Clear();lobbyScreen=null;
        foreach(var k in layoutSaid.Where(k=>k.StartsWith("frame-")).ToList())layoutSaid.Remove(k);
    }
}
