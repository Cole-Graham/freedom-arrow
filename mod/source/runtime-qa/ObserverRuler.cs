using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services;
using Il2CppBrokenArrow.MissionEditor.Controling;
using Il2CppNetworkCommon.Enums;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
namespace FreedomArrow;
// Observer ruler (Lateralus 8 Dec 2026, thread Lateralus UI: "a measuring tool for observers watching a replay, and for spectators watching a
// live game ... similar to the measuring tool in the editor ... show in-game meters"; 13:3x "Like the editor", "right click a point on the map
// and drag ... no need for keyboard command", "go, queue it"). See docs/engine/measure-ruler.md.
// - Same as the editor's MeasurementRuler: right mouse button down on the map sets the start, dragging measures to the cursor, release clears.
//   The point under the cursor comes from the game's own Raycaster.DoWaterFirstOrTerrainRaycast + GetNearHit (what the editor's GetCursorOnMap
//   calls). The distance is the straight 3D line, like the editor, but shown in card metres: world units x 2 (the unit card shows every
//   stored range doubled).
// - Only for observers: a replay (NetworkRoomService.IsReplay) or a live spectator (local player on neither Alpha nor Bravo). Players in a
//   match never get it.
// - Drawn with IMGUI on this screen only (line, a range circle round the start point, the distance at the cursor); nothing is sent to the
//   server and no game method is hooked. Logs: one line when first available, the first 3 measurements, the first error (then it turns off).
static class ObserverRuler
{
    const float Scale=2f;   // world units -> card metres
    static bool broken,saidOn;static int said,errors;
    static float nextCheck;static bool observer;
    static Raycaster ray;static Camera rayCam;
    static bool measuring;static Vector3 from,to;static float worldDist;
    static Texture2D px;static GUIStyle label;

    internal static bool Observer()
    {
        if(Time.unscaledTime<nextCheck)return observer;
        nextCheck=Time.unscaledTime+1f;
        bool replay=false,spectator=false;
        try
        {
            Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService gm=null;
            GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out gm,false);
            replay=gm?._networkRoomService?.IsReplay??false;
            var me=Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession?.CurrentPlayer;
            spectator=me!=null&&me.TeamSide!=TeamSide.Alpha&&me.TeamSide!=TeamSide.Bravo;
        }
        catch{}
        observer=replay||spectator;
        if(observer&&!saidOn){saidOn=true;MelonLogger.Msg($"FREEDOM_ARROW_OBSERVER_RULER on ({(replay?"replay":"spectator")}): right-click and drag on the map to measure, card metres");}
        return observer;
    }

    static bool Ground(out Vector3 p)
    {
        p=default;
        var cam=Camera.main;if(cam==null)return false;
        if(ray==null||rayCam==null||rayCam.WasCollected||rayCam.Pointer!=cam.Pointer){ray=new Raycaster(cam);rayCam=cam;}
        if(!ray.DoWaterFirstOrTerrainRaycast(null))return false;
        p=ray.GetNearHit().point;return true;
    }

    // Runtime.OnUpdate, every frame.
    public static void Tick()
    {
        if(broken)return;
        if(!Runtime.InBattle){measuring=false;ray=null;rayCam=null;return;}
        try
        {
            var mouse=Mouse.current;if(mouse==null)return;
            if(!measuring&&!mouse.rightButton.wasPressedThisFrame)return;
            if(!Observer()){measuring=false;return;}
            if(mouse.rightButton.wasPressedThisFrame)
            {
                var es=UnityEngine.EventSystems.EventSystem.current;
                if(es!=null&&es.IsPointerOverGameObject())return;   // a click on the HUD, not the map
                if(Ground(out from)){measuring=true;to=from;worldDist=0f;}
                return;
            }
            if(!mouse.rightButton.isPressed)
            {
                if(worldDist*Scale>=1f&&said++<3)MelonLogger.Msg($"FREEDOM_ARROW_OBSERVER_RULER measured {worldDist*Scale:0} m (world {worldDist:0.0}, height difference {Math.Abs(to.y-from.y)*Scale:0} m)");
                measuring=false;return;
            }
            if(Ground(out var p)){to=p;worldDist=Vector3.Distance(from,to);}
        }
        catch(Exception x){measuring=false;if(errors++==0){broken=true;MelonLogger.Warning("FREEDOM_ARROW_OBSERVER_RULER off after an error: "+x);}}
    }

    // Runtime.OnGUI in battle.
    public static void OnGUI()
    {
        if(broken||!measuring||worldDist*Scale<1f||Event.current.type!=EventType.Repaint)return;
        try
        {
            var cam=Camera.main;if(cam==null)return;
            if(px==null){px=new Texture2D(1,1){hideFlags=HideFlags.HideAndDontSave};px.SetPixel(0,0,Color.white);px.Apply();}
            var ink=new Color(1f,.86f,.3f,.95f);var shade=new Color(0f,0f,0f,.55f);
            // range circle round the start point, flat at its height, radius = the measured 3D distance (as the editor's circle)
            const int N=72;Vector2? prev=null;
            for(int i=0;i<=N;i++)
            {
                float a=i*Mathf.PI*2f/N;
                var s=Screen(cam,from+new Vector3(Mathf.Cos(a),0f,Mathf.Sin(a))*worldDist);
                if(s!=null&&prev!=null){Line(prev.Value,s.Value,shade,4f);Line(prev.Value,s.Value,ink,2f);}
                prev=s;
            }
            var a0=Screen(cam,from);var b0=Screen(cam,to);
            if(a0!=null&&b0!=null){Line(a0.Value,b0.Value,shade,5f);Line(a0.Value,b0.Value,ink,3f);}
            if(b0==null)return;
            label??=new GUIStyle(GUI.skin.label){fontSize=Math.Max(14,UnityEngine.Screen.height/60),fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
            label.normal.textColor=Color.white;
            var text=$"{worldDist*Scale:N0} m";
            var size=label.CalcSize(new GUIContent(text));
            var r=new Rect(b0.Value.x+14f,b0.Value.y-size.y-10f,size.x+14f,size.y+6f);
            GUI.color=new Color(0f,0f,0f,.7f);GUI.DrawTexture(r,px);GUI.color=Color.white;
            GUI.Label(r,text,label);
        }
        catch(Exception x){measuring=false;if(errors++==0){broken=true;MelonLogger.Warning("FREEDOM_ARROW_OBSERVER_RULER off after a draw error: "+x);}}
    }

    static Vector2? Screen(Camera cam,Vector3 world)
    {
        var s=cam.WorldToScreenPoint(world);if(s.z<=0f)return null;
        return new Vector2(s.x,UnityEngine.Screen.height-s.y);
    }
    static void Line(Vector2 a,Vector2 b,Color c,float width)
    {
        var d=b-a;float len=d.magnitude;if(len<.5f)return;
        var m=GUI.matrix;GUI.color=c;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,a);
        GUI.DrawTexture(new Rect(a.x,a.y-width/2f,len,width),px);
        GUI.matrix=m;GUI.color=Color.white;
    }
}
