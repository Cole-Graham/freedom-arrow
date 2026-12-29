using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Il2CppTMPro;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
namespace FreedomArrow.Conquest;
// Deployment panel (Lateralus 3 Dec 2026 18:2x-18:3x, thread Lateralus UI: "deployment timer and ready button are kind of generic looking ...
// match the vanilla UI style"; "should go at the bottom of the screen where it doesn't get in the way"; "I like design C, but with the circles in
// design A, and yes keep the patch"). Replaces the IMGUI DEPLOYMENT banner and READY button of an online deployment:
// - a dark HUD panel at the bottom centre with cut corners: DEPLOYMENT + timer on the left (cyan; BATTLE STARTS + countdown in yellow once
//   everyone is ready), PLAYERS READY n / N with one circle per human player in two team groups (blue | red, filled = ready) in the middle,
//   and the READY button with the FA patch on the right (green with a check while this player is ready; observers and replays get no button).
// - It is a uGUI element inside the game's own HUD canvas (the canvas of the unit card) as its first child, so the buy-menu unit card and the
//   rest of the HUD draw over it (the IMGUI banner covered the card). If that canvas is not found, its own canvas below the game's.
// - Per-team ready counts come from the hub's DeployReady3 (readyA / readyB). They are -1 while the hub does not know the team of a ready player
//   (a client up to 1.0.0-dev.10); then the circles fill in order from the total. Replays fill from the recorded total too.
public sealed partial class Prototype
{
    const float PW=700,PH=84;   // design units at 1080p
    static RectTransform dpRoot;static IntPtr dpSession;static bool dpFailed,dpLogged;
    static TextMeshProUGUI dpLabel,dpClock,dpCount;static Image dpAccent,dpBtn,dpBtnFrameT,dpCheck;static RectTransform dpBtnRoot;
    static readonly List<Image> dpCircles=new();static int dpCirclesA=-1,dpCirclesB=-1;
    static Sprite dpDot,dpRing,dpCorner;static Texture2D dpPatch;
    internal static bool DeployPanelBuilt=>!dpFailed&&dpRoot!=null&&!dpRoot.WasCollected;
    internal static bool DeployPanelShown=>dpRoot!=null&&!dpRoot.WasCollected&&dpRoot.gameObject.activeSelf;
    static readonly Color Cyan=new(0.25f,0.88f,1f),Amber=new(1f,0.82f,0.24f),TeamA=new(0.16f,0.45f,0.78f),TeamB=new(0.75f,0.19f,0.19f),
        PanelBg=new(0.065f,0.07f,0.08f,0.88f),Edge=new(1,1,1,0.32f),ReadyGreen=new(0.2f,0.56f,0.29f,0.96f),ReadyEdge=new(0.45f,0.88f,0.53f,1f);

    static Sprite Circle(bool ring)
    {
        const int n=64;var t=new Texture2D(n,n,TextureFormat.RGBA32,false){hideFlags=HideFlags.DontUnloadUnusedAsset,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            float d=Mathf.Sqrt((x-31.5f)*(x-31.5f)+(y-31.5f)*(y-31.5f));
            float a=Mathf.Clamp01(31.5f-d);if(ring)a=Mathf.Min(a,Mathf.Clamp01(d-(31.5f-9f)));
            t.SetPixel(x,y,new Color(1,1,1,a));
        }
        t.Apply();var s=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(0.5f,0.5f));s.hideFlags=HideFlags.DontUnloadUnusedAsset;return s;
    }
    // a white triangle filling the bottom-right half of a square; rotated copies cut the panel's four corners
    static Sprite Corner()
    {
        const int n=32;var t=new Texture2D(n,n,TextureFormat.RGBA32,false){hideFlags=HideFlags.DontUnloadUnusedAsset,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)t.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(x-y+0.5f)));   // bottom-right half (y up): the top-left corner is cut
        t.Apply();var s=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(0.5f,0.5f));s.hideFlags=HideFlags.DontUnloadUnusedAsset;return s;
    }
    static Texture2D LoadPatch()
    {
        try
        {
            var f=Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"FreedomArrow","ranked","patch.png");if(!File.Exists(f))return null;
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false){name="FA_deploy_patch",hideFlags=HideFlags.DontUnloadUnusedAsset};
            return ImageConversion.LoadImage(t,File.ReadAllBytes(f),true)?t:null;
        }
        catch{return null;}
    }
    // the game's HUD canvas: the root canvas of the unit card (also inactive), found once per battle
    static Canvas HudCanvas()
    {
        foreach(var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard.UnitInfoCard>()))
        {
            var card=o.TryCast<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard.UnitInfoCard>();if(card==null||!card.gameObject.scene.IsValid())continue;
            Canvas root=null;for(var tr=card.transform;tr!=null;tr=tr.parent){var c=tr.GetComponent<Canvas>();if(c!=null)root=c;}
            if(root!=null)return root;
        }
        return null;
    }
    static bool dpOwn;static Canvas dpCanvas;
    static void BuildPanel()
    {
        var canvas=dpOwn?null:HudCanvas();string where;
        if(canvas!=null)where=$"HUD canvas '{canvas.name}' ({canvas.renderMode})";
        else{canvas=FreedomArrow.FaUi.Overlay("FA_DeployHud",-10);where="own canvas";}
        dpCanvas=canvas;
        var go=new GameObject("FA_DeployPanel");dpRoot=go.AddComponent<RectTransform>();dpRoot.SetParent(canvas.transform,false);dpRoot.SetAsFirstSibling();
        dpRoot.anchorMin=dpRoot.anchorMax=new Vector2(0.5f,0f);dpRoot.pivot=new Vector2(0.5f,0f);
        var crt=canvas.GetComponent<RectTransform>();float k=crt!=null&&crt.rect.height>1?crt.rect.height/1080f:1f;   // design units are 1080p
        dpRoot.localScale=new Vector3(k,k,1);dpRoot.sizeDelta=new Vector2(PW,PH);dpRoot.anchoredPosition=new Vector2(0,18*k);
        dpDot??=Circle(false);dpRing??=Circle(true);dpCorner??=Corner();dpPatch??=LoadPatch();
        var keep=FreedomArrow.FaUi.Cur;FreedomArrow.FaUi.Cur=dpRoot;
        try
        {
            const float c=14;   // cut corner size
            FreedomArrow.FaUi.Img(c,0,PW-2*c,PH,PanelBg);FreedomArrow.FaUi.Img(0,c,c,PH-2*c,PanelBg);FreedomArrow.FaUi.Img(PW-c,c,c,PH-2*c,PanelBg);
            for(int i=0;i<4;i++)
            {
                float x=i%2==0?0:PW-c,y=i<2?0:PH-c;var im=FreedomArrow.FaUi.Img(x,y,c,c,PanelBg);im.sprite=dpCorner;
                im.rectTransform.localEulerAngles=new Vector3(0,0,i switch{0=>0,1=>-90,2=>90,_=>180});
                // rotate about the box centre
                im.rectTransform.pivot=new Vector2(0.5f,0.5f);im.rectTransform.anchoredPosition=new Vector2(x+c/2,-(y+c/2));
            }
            FreedomArrow.FaUi.Img(c,0,PW-2*c,1,Edge);FreedomArrow.FaUi.Img(c,PH-1,PW-2*c,1,Edge);
            dpAccent=FreedomArrow.FaUi.Img(c+6,0,150,3,Cyan);
            dpLabel=FreedomArrow.FaUi.Txt(26,10,150,18,"DEPLOYMENT",13,new Color(0.78f,0.8f,0.82f),true);
            dpClock=FreedomArrow.FaUi.Txt(24,28,150,44,"3:00",34,Cyan,true);
            dpCount=FreedomArrow.FaUi.Txt(190,12,300,18,"PLAYERS READY",13,new Color(0.86f,0.87f,0.88f),true);
            // READY button (its own node, hidden for observers and in replays)
            float bw=192,bh=52;dpBtnRoot=FreedomArrow.FaUi.Node("ReadyButton",PW-212,16,bw,bh);FreedomArrow.FaUi.Cur=dpBtnRoot;
            dpBtn=FreedomArrow.FaUi.Img(0,0,bw,bh,new Color(0.12f,0.13f,0.14f,0.95f),true);
            dpBtnFrameT=FreedomArrow.FaUi.Img(0,0,bw,2,new Color(1,1,1,0.55f));
            FreedomArrow.FaUi.Img(0,bh-2,bw,2,new Color(1,1,1,0.25f));FreedomArrow.FaUi.Img(0,0,2,bh,new Color(1,1,1,0.25f));FreedomArrow.FaUi.Img(bw-2,0,2,bh,new Color(1,1,1,0.25f));
            if(dpPatch!=null){var p=FreedomArrow.FaUi.Img(8,6,40,40,Color.white);p.sprite=Sprite.Create(dpPatch,new Rect(0,0,dpPatch.width,dpPatch.height),new Vector2(0.5f,0.5f));p.preserveAspect=true;}
            FreedomArrow.FaUi.Txt(52,0,bw-90,bh,"READY",22,Color.white,true,TextAlignmentOptions.Center);
            dpCheck=FreedomArrow.FaUi.Img(bw-38,14,24,24,Color.white);dpCheck.sprite=FreedomArrow.FaUi.Tick(true);
            FreedomArrow.FaUi.Click(0,0,bw,bh,()=>
            {
                if(setupEnds<0){if(InReplay()||joinedRunning||readyEnded)return;Humans(out bool me,out _);if(!me)return;}
                readyClick.Click();nextReadyPoll=0;
                MelonLogger.Msg("FREEDOM_ARROW_DEPLOY_READY "+(myReady?"ready":"not ready"));
            },dpBtn,"deploy ready");
        }
        finally{FreedomArrow.FaUi.Cur=keep;}
        dpCircles.Clear();dpLights.Clear();dpFrames[0]=dpFrames[1]=null;dpCirclesA=dpCirclesB=-1;
        if(!dpLogged){dpLogged=true;MelonLogger.Msg($"FREEDOM_ARROW_DEPLOY_PANEL on {where}, scale {k:0.##}");}
    }
    // circles: one per human player, team A then team B; rebuilt when the team sizes change
    static void Circles(int a,int b)
    {
        if(a==dpCirclesA&&b==dpCirclesB)return;
        foreach(var c in dpCircles)if(c!=null&&!c.WasCollected)UnityEngine.Object.Destroy(c.gameObject);
        foreach(var l in dpLights)if(l.Ring!=null&&!l.Ring.WasCollected)UnityEngine.Object.Destroy(l.Ring.gameObject);
        foreach(var g in dpFrames)if(g!=null&&!g.WasCollected)UnityEngine.Object.Destroy(g.gameObject);
        dpCircles.Clear();dpLights.Clear();dpFrames[0]=dpFrames[1]=null;dpCirclesA=a;dpCirclesB=b;
        var keep=FreedomArrow.FaUi.Cur;FreedomArrow.FaUi.Cur=dpRoot;
        try
        {
            const float d=16,gap=7,teamGap=22;float x=190,y=40;
            for(int i=0;i<a+b;i++)
            {
                if(i==a&&a>0)x+=teamGap-gap;
                var im=FreedomArrow.FaUi.Img(x,y,d,d,i<a?TeamA:TeamB);im.sprite=dpRing;dpCircles.Add(im);
                var ring=FreedomArrow.FaUi.Img(x,y,d,d,Color.white);ring.sprite=dpRing;dpLights.Add(new Light{Ring=ring});
                foreach(var c in new[]{im,ring}){c.rectTransform.pivot=new Vector2(0.5f,0.5f);c.rectTransform.anchoredPosition=new Vector2(x+d/2,-(y+d/2));}   // they grow about their centre
                ring.gameObject.SetActive(false);x+=d+gap;
            }
            for(int s=0;s<2;s++)
            {
                int n=s==0?a:b;if(n==0)continue;
                float w=n*(d+gap)-gap+12,fx=184+(s==1&&a>0?a*(d+gap)+teamGap-gap:0);
                var node=FreedomArrow.FaUi.Node("TeamFrame",fx,y-6,w,d+12);FreedomArrow.FaUi.Cur=node;FreedomArrow.FaUi.Frm(0,0,w,d+12,Bright(s==0?TeamA:TeamB),2);FreedomArrow.FaUi.Cur=dpRoot;
                var g=node.gameObject.AddComponent<CanvasGroup>();g.alpha=0;g.blocksRaycasts=false;dpFrames[s]=g;
            }
        }
        finally{FreedomArrow.FaUi.Cur=keep;}
    }
    static int TeamHumans(out int a,out int b)
    {
        a=b=0;
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm,false);
        var st=gm?._networkRoomService?.State;if(st?.Teams==null)return 0;
        foreach(var side in new[]{Il2CppNetworkCommon.Enums.TeamSide.Alpha,Il2CppNetworkCommon.Enums.TeamSide.Bravo})
        {
            if(!st.Teams.TryGetValue(side,out var t)||t?.Slots==null)continue;
            foreach(var sl in t.Slots){if(sl==null||sl.Status!=Il2CppNetworkCommon.Enums.LobbySlotStatus.Occupied||sl.IsBot)continue;if(side==Il2CppNetworkCommon.Enums.TeamSide.Alpha)a++;else b++;}
        }
        return a+b;
    }
    // every frame (OnUpdate): show, fill and hide the panel
    static void DeployPanelFrame()
    {
        if(dpFailed)return;
        try
        {
            var session=GameController.Instance?.GameSession;
            bool offline=setupEnds>=0;   // Skirmish on this PC
            double? left=session==null||leaving||readyEnded?null:offline?OfflineSetupLeft():OnlineSetupLeft();
            bool show=left!=null&&(readyHub||offline)||left!=null&&InReplay()&&replayNeed>0;
            if(show&&MenuOpen())show=false;
            if(session!=null&&session.Pointer!=dpSession){dpSession=session.Pointer;if(dpRoot!=null&&!dpRoot.WasCollected)UnityEngine.Object.Destroy(dpRoot.gameObject);dpRoot=null;}
            if(!show){if(DeployPanelShown)dpRoot.gameObject.SetActive(false);return;}
            if(dpRoot==null||dpRoot.WasCollected)BuildPanel();
            if(!dpRoot.gameObject.activeSelf)dpRoot.gameObject.SetActive(true);
            // the HUD canvas may be switched off while no unit card is open: then the panel moves to its own canvas (once)
            if(!dpOwn&&(!dpRoot.gameObject.activeInHierarchy||dpCanvas==null||dpCanvas.WasCollected||!dpCanvas.isActiveAndEnabled))
            {dpOwn=true;MelonLogger.Msg("FREEDOM_ARROW_DEPLOY_PANEL HUD canvas hidden: own canvas");UnityEngine.Object.Destroy(dpRoot.gameObject);BuildPanel();}
            bool replay=!offline&&InReplay();
            double count=replay?replayCountdown:goAtLocal>0?(goAtLocal-NowMs())/1000.0:-1;
            bool counting=count>=0;
            double shown=counting?Math.Max(0,count):Math.Max(0,left.Value);
            int sec=(int)Math.Ceiling(shown);string clock=$"{sec/60}:{sec%60:00}";
            var col=counting?Amber:Cyan;
            dpLabel.SetText(counting?"BATTLE STARTS":"DEPLOYMENT");if(dpClock.text!=clock)dpClock.SetText(clock);if(lightsOff)dpClock.color=col;dpAccent.color=col;
            int a,b;if(TeamHumans(out a,out b)==0){a=Math.Max(readyNeed,replayNeed);b=0;}
            Circles(a,b);
            int n=replay?replayN:readyCount,need=replay?replayNeed:Math.Max(readyNeed,a+b);
            dpCount.SetText($"PLAYERS READY  {n} / {need}");
            // filled: per team from the hub when it says (DeployReady3), else in order from the total
            int fa=readyA>=0&&!replay?Math.Min(readyA,a):Math.Min(n,a),fb=readyB>=0&&!replay?Math.Min(readyB,b):Math.Max(0,Math.Min(n-a,b));
            for(int i=0;i<dpCircles.Count;i++){var c=dpCircles[i];bool f=i<a?i<fa:i-a<fb;var s=f?dpDot:dpRing;if(c.sprite!=s)c.sprite=s;}
            Pulses(a,b,fa,fb,col);
            Humans(out bool me,out _);
            bool btn=offline||!replay&&me;
            if(dpBtnRoot.gameObject.activeSelf!=btn)dpBtnRoot.gameObject.SetActive(btn);dpCheck.gameObject.SetActive(myReady);
            if(btn){dpBtn.color=myReady?ReadyGreen:new Color(0.12f,0.13f,0.14f,0.95f);dpBtnFrameT.color=myReady?ReadyEdge:new Color(1,1,1,0.55f);}
        }
        catch(Exception e){dpFailed=true;MelonLogger.Error("FREEDOM_ARROW_DEPLOY_PANEL_FAILED: the old banner and button are used. "+e);}
    }
    // Lights up the part of the panel that made a sound (Lateralus 28 Dec 2026: "to help players learn to associate different sounds with what event they
    // represent", a bit longer than the sound): ready = the circle that filled flashes and a ring grows out of it; not ready = a ring closes on the circle that
    // emptied; entire enemy team ready = a frame around the enemy circles and two rings; countdown and timer beeps = the clock flashes. Started where the sound
    // starts, so a muted player lights up nothing. Each circle has its own light; a light ends at once when its circle does not show that state any more.
    // An error turns only the lights off.
    sealed class Light{public Image Ring;public float At=-9,Hold;public bool On;}
    static readonly List<Light> dpLights=new();static readonly CanvasGroup[] dpFrames=new CanvasGroup[2];
    const float ReadyLight=1.2f,EnemyLight=2f,ClockLight=0.4f;   // the sounds: 0.34 s, 1.0 s, 0.13 s
    static float clockAt=-9,enemyAt=-9;static ReadySounds.Sound pulse;static bool lightsOff;
    static Color Bright(Color c)=>Color.Lerp(c,Color.white,0.45f);
    static void PulseClock()=>clockAt=Time.unscaledTime;
    static void PulseReady(ReadySounds.Sound s)=>pulse=s;
    static void PulseEnemy()=>enemyAt=Time.unscaledTime;
    static void Pulses(int a,int b,int fa,int fb,Color clock)
    {
        if(lightsOff)return;
        try
        {
            float now=Time.unscaledTime,q=Mathf.Clamp01((now-clockAt)/ClockLight);
            dpClock.color=Color.Lerp(Color.white,clock,q);dpClock.rectTransform.localScale=Vector3.one*(1.08f-0.08f*q);dpAccent.rectTransform.sizeDelta=new Vector2(150,6-3*q);
            bool ownB=ownTeam=="B";int lo=ownB?a:0,size=ownB?b:a;
            if(pulse.Play!=0)
            {
                for(int i=0;i<pulse.Count;i++){int at=pulse.From+i;if(at>=0&&at<size){var l=dpLights[lo+at];l.At=now;l.On=pulse.Play>0;l.Hold=(float)pulse.Hold;}}
                pulse=default;
            }
            if((ownB?fa:fb)<(ownB?a:b))enemyAt=-9;   // the enemy team is not all ready any more
            float e=(now-enemyAt)/EnemyLight;
            for(int i=0;i<dpCircles.Count;i++)
            {
                var c=dpCircles[i];var l=dpLights[i];var team=i<a?TeamA:TeamB;bool full=i<a?i<fa:i-a<fb;
                // on and off between two answers: the circle shows the first state until the second sound
                if(now-l.At<l.Hold)c.sprite=l.On?dpDot:dpRing;else if(l.On!=full)l.At=-9;
                float p=(now-l.At)/ReadyLight;bool own=p<1,enemy=!own&&e<1&&i<a==ownB;
                if(l.Ring.gameObject.activeSelf!=(own||enemy))l.Ring.gameObject.SetActive(own||enemy);
                if(!own&&!enemy){c.color=team;c.rectTransform.localScale=Vector3.one;continue;}
                float t=own?p:e*2%1,grow=1-(1-t)*(1-t);bool open=enemy||l.On;
                c.color=Color.Lerp(Color.white,team,t);c.rectTransform.localScale=Vector3.one*(open?1.3f-0.3f*t:1);
                l.Ring.rectTransform.localScale=Vector3.one*(open?1+1.3f*grow:2.3f-1.3f*grow);
                var rc=open?Bright(team):new Color(0.85f,0.87f,0.9f);rc.a=1-t;l.Ring.color=rc;
            }
            for(int s=0;s<2;s++)if(dpFrames[s]!=null)dpFrames[s].alpha=s==0==ownB&&e<1?1-e*e:0;
        }
        catch(Exception x){lightsOff=true;MelonLogger.Error("FREEDOM_ARROW_DEPLOY_PANEL lights off: "+x);}
    }
    static int readyA=-1,readyB=-1;
}
