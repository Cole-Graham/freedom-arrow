using System.Text.Json;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.MainMenu;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Notice "RANKED  ● 1v1 1  ● TEAM 2" at the top edge of the screen, above the menu tabs, while somebody searches ranked (Lateralus 31 Dec 2026 16:45, thread Lateralus2: "I would like some kind of notification when
// someone is searching ranked, when either of the ranked queues goes from 0 players searching to at least 1 player searching. The notification should appear in all menus, so it needs to be small", "it shouldn't have a
// sound though", and on the mock-up: "I like 3, but the word RANKED should display as well"). Live hub, 25 to 31 Dec: 65 searches, 2 matches, about 23 others online each time.
// - It is a child of the tab row: seen in every menu that shows the tabs, covered by whatever covers the tabs, never in a battle. Left edge = the first tab's text, top edge = the screen's, 26 of 1080 high.
// - The numbers are the hub's (GetRanked.searching, as on the Ranked page; no change of the hub). Asked every 10 s while the tabs are on screen. A queue shows when it is still above 0 after 5 s (a search that is cancelled at
//   once shows nothing) and goes when the hub says 0. Only numbers, no names. Not shown to a player who searches himself.
// - Click: the Ranked page with that queue. In a lobby it only informs: a search is refused there.
// - Option "Ranked search notice" in the matchmaking part of the Freedom Arrow settings (Options.cfg RankedSearchNotice), on by default.
// Hook: TeamVoice.SettingsPage.Matchmaking (postfix, settings row only). Log: FREEDOM_ARROW_RANKED_NOTICE; the first error turns it off for the session.
static partial class RankedMenu
{
    internal static void InstallNotice(HarmonyLib.Harmony h)=>Notice.Install(h);
    static class Notice
    {
        static MelonPreferences_Entry<bool> entry;static System.Reflection.MethodInfo ext,toggle;static System.Reflection.FieldInfo ru;
        static bool off;static int logs;
        static volatile int got1=-1,gotT=-1;static volatile bool news;          // from the hub answer's thread
        static int show1,showT,wait1,waitT;static float next,playAt,scanAt;static MainMenuButtonControling tabs;
        static GameObject bar;static RectTransform rt;static string drawn="";static float width,slide;static bool up;
        static MelonPreferences_Entry<bool> Entry
        {
            get
            {
                if(entry!=null)return entry;
                var cat=MelonPreferences.CreateCategory("FreedomArrow");cat.SetFilePath("UserData/FreedomArrow/Options.cfg");
                return entry=cat.CreateEntry("RankedSearchNotice",true,description:"Small notice above the menu tabs while somebody searches a ranked match");
            }
        }
        internal static void Install(HarmonyLib.Harmony h)
        {
            var page=AccessTools.TypeByName("TeamVoice.SettingsPage");var part=page==null?null:AccessTools.Method(page,"Matchmaking");
            ext=page==null?null:AccessTools.Method(page,"Ext");toggle=page==null?null:AccessTools.Method(page,"Toggle");ru=AccessTools.Field(AccessTools.TypeByName("TeamVoice.Lang"),"Ru");
            bool row=part!=null&&ext!=null&&toggle!=null;
            if(row)h.Patch(part,postfix:new HarmonyMethod(typeof(Notice),nameof(Row)));
            MelonLogger.Msg($"FREEDOM_ARROW_RANKED_NOTICE installed: settings row {(row?"in TeamVoice.SettingsPage.Matchmaking (postfix)":"missing, Options.cfg still works")}, option {(Entry.Value?"on":"off")}");
        }
        const string En="Ranked search notice",EnDesc="A small notice above the menu tabs while somebody is searching for a ranked match. No sound.";
        static void Row(object s,object content,object holder)
        {
            try
            {
                var key=(string)ext.Invoke(null,new object[]{"FreedomArrow","RankedSearchNotice",true});bool r=ru?.GetValue(null) is true,z=ZhOptions.Zh();
                toggle.Invoke(null,new object[]{s,content,holder,key,z?ZhOptions.Table[En]:r?"Уведомление о поиске рейтинга":En,
                    z?ZhOptions.Table[EnDesc]:r?"Небольшая строка над вкладками меню, пока кто-то ищет рейтинговый матч. Без звука.":EnDesc});
            }
            catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_RANKED_NOTICE settings row: "+(e.InnerException??e).Message);}
        }

        // every frame in the menus, from RankedMenu.Tick
        internal static void Tick(float now)
        {
            if(off)return;
            try
            {
                if(playAt>0&&now>=playAt){playAt=0;if(PlaySelected())Open();else Log("the Play tab did not open (the game asks something first): Ranked page not opened");}
                bool seen=Tabs(now);
                if(seen&&Entry.Value&&now>=next){next=now+10f;Ask();}
                if(news){news=false;Count(now,got1,ref show1,ref wait1,"1v1");Count(now,gotT,ref showT,ref waitT,"team");}
                bool self=false;try{self=pActive.GetValue(null) is true;}catch{}
                bool want=seen&&Entry.Value&&!self&&(show1>0||showT>0);
                if(want)Draw();
                if(!FaUi.Alive(bar))return;
                slide=Mathf.MoveTowards(slide,want?1:0,Time.unscaledDeltaTime*4f);
                if(slide<=0){if(bar.activeSelf)bar.SetActive(false);up=false;return;}
                if(!bar.activeSelf)bar.SetActive(true);
                Place();
                if(want&&!up){up=true;Log($"shown: 1v1 {show1}, team {showT}");}
            }
            catch(Exception e){off=true;try{if(FaUi.Alive(bar))bar.SetActive(false);}catch{}MelonLogger.Error("FREEDOM_ARROW_RANKED_NOTICE first error, off for this session: "+e);}
        }
        static void Log(string s){if(logs++<20)MelonLogger.Msg("FREEDOM_ARROW_RANKED_NOTICE "+s);}
        static bool Tabs(float now)
        {
            if(!FaUi.Alive(tabs)){if(now<scanAt)return false;scanAt=now+2f;tabs=UnityEngine.Object.FindObjectOfType<MainMenuButtonControling>();if(tabs==null)return false;}
            var b=First();return b!=null&&b.gameObject.activeInHierarchy;
        }
        static MainMenuButton First(){var b=tabs._buttons;for(int i=0;b!=null&&i<b.Length;i++)if(b[i]!=null&&b[i]._buttonText!=null)return b[i];return null;}
        static void Ask()=>HubCall("GetRanked",j=>
        {
            try{using var d=JsonDocument.Parse(j);var q=d.RootElement.GetProperty("searching");got1=q.GetProperty("r1v1").GetInt32();gotT=q.GetProperty("rteam").GetInt32();news=true;}catch{}   // a hub without the numbers: nothing to show
        });
        // 0 -> 1: asked again after 5 s and shown if it is still there
        static void Count(float now,int got,ref int show,ref int wait,string what)
        {
            if(got<=0){if(show>0)Log(what+": nobody searches any more");show=wait=0;return;}
            if(show>0){show=got;return;}
            if(wait==0){wait=1;next=Mathf.Min(next,now+5f);return;}
            show=got;wait=0;
        }

        static void Draw()
        {
            bool click=!InGameLobby();string sig=$"{show1}|{showT}|{click}|{FaUi.Chinese()}";var parent=First().transform.parent;
            if(FaUi.Alive(bar)&&drawn==sig&&bar.transform.parent==parent)return;
            if(FaUi.Alive(bar))UnityEngine.Object.Destroy(bar);
            drawn=sig;bar=new GameObject("FA_RankedNotice");bar.SetActive(false);rt=bar.AddComponent<RectTransform>();rt.SetParent(parent,false);
            bar.AddComponent<LayoutElement>().ignoreLayout=true;rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
            var was=FaUi.Cur;FaUi.Cur=rt;
            try
            {
                const float h=26,pad=10;float x=pad;var back=FaUi.Img(0,0,10,h,new Color(0.05f,0.06f,0.07f,0.9f),click);var spots=new List<(float x,float w,string q)>();
                float Word(string s,float size,Color c,bool bold){var t=FaUi.Txt(x,0,300,h,s,size,c,bold);float w=Mathf.Ceil(t.preferredWidth)+1;t.rectTransform.sizeDelta=new Vector2(w,h);x+=w;return w;}
                Word(FaUi.T("RANKED","排位"),14,FaUi.Main,true);
                void Queue(int n,string name,string q)
                {
                    if(n<=0)return;x+=12;float from=x;var dot=FaUi.Img(x,(h-8)/2,8,8,Color.white);dot.sprite=PreviewDots.Picture();x+=13;Word(name,14,FaUi.Main,true);x+=6;Word(n.ToString(),14,FaUi.Green,true);spots.Add((from-6,x-from+12,q));
                }
                Queue(show1,"1v1","r1v1");Queue(showT,FaUi.T("TEAM","组队"),"rteam");
                width=x+pad;back.rectTransform.sizeDelta=new Vector2(width,h);rt.sizeDelta=new Vector2(width,h);
                var line=new Color(1,1,1,0.25f);FaUi.Img(0,h-1,width,1,line);FaUi.Img(0,0,1,h,line);FaUi.Img(width-1,0,1,h,line);
                if(click){FaUi.Click(0,0,spots[0].x,h,()=>Go(spots[0].q),null,"ranked notice");foreach(var s in spots)FaUi.Click(s.x,0,s.w,h,()=>Go(s.q),null,"ranked notice");}
            }
            finally{FaUi.Cur=was;}
        }
        // top edge of the screen, left edge of the first tab's text; measured each time because the tab row moves with the screen size
        static void Place()
        {
            var first=First();var canvas=first.GetComponentInParent<Canvas>();if(canvas==null)return;
            var c=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);canvas.rootCanvas.GetComponent<RectTransform>().GetWorldCorners(c);
            var text=first._buttonText;var tb=text.textBounds;float left=text.transform.TransformPoint(tb.size.x>1&&tb.size.x<2000?tb.min:new Vector3(text.rectTransform.rect.xMin,0,0)).x,top=c[1].y,tall=c[1].y-c[0].y;if(tall<=0)return;   // no bounds before the text is drawn
            float one=tall/1080f;rt.localScale=Vector3.one*(one/Mathf.Max(1e-6f,rt.parent.lossyScale.y));
            rt.position=new Vector3(left,top+(1-slide)*26*one,first.transform.position.z);rt.SetAsLastSibling();
        }
        static void Go(string q)
        {
            Log("clicked: "+q);if(InGameLobby())return;
            try{if(!(pActive.GetValue(null) is true))queue=q;}catch{}
            if(pageShown){tab=0;sig="";return;}
            if(PlaySelected()||playButton==null){Open();return;}
            playButton.InvokeClick();playAt=Time.unscaledTime+0.4f;   // from Home, Arsenal or Editor: first the Play tab, as a click on it would do
        }
    }
}
