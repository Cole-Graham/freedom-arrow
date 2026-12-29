using Il2CppBrokenArrow.BrokenArrow.Client.Ecs.UI.Menu.PublicOptions;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppBrokenArrow.MissionEditor.Storage;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// The settings of a Freedom Arrow lobby, open in the left column under LAUNCH, in place of the game's ADDITIONAL SETTINGS button and its window (Lateralus 28 Dec 2026, thread 1568104480459722894: "I still want the slider to be
// somewhere outside of this additional settings menu, it should be something obvious in the mod lobby", "I like A", "We never want match time to be changed by users, and starting points should automatically be decided by the income %
// slider"). Mock-up: work/lobby-options-1228/A.png.
// - Player vs. AI lobbies: the BOT INCOME slider (conquest/BotIncome.cs): the flat income and the starting points of every bot on both teams.
// - Every map: the time of day (maps/scenarios/daytime.py), one row. A setting with a list of choices gets a row by itself; a lobby without any has no box.
// - Match time, starting points and the game's dead Income slider are in no lobby of ours any more: the maps' own numbers count (45 minutes, 1,500).
// - The host changes them, everybody else sees them. Ranked and DeepSeek lobbies have no box and no button. Workshop maps, and a map of ours with a kind of setting this box does not know, keep the game's button.
// Which settings the map has comes from the game's own window (PublicOptionsSelector: it is filled for the lobby's map also while it is closed), their values from the lobby (Value), and a change is sent with the call it makes itself
// (NetworkLobbyService.ChangeScenarioPublicOption), so other PCs, the match and the replay get them as before. When the host changes the map, the game puts every setting back; the bot income the host chose is then set again.
// No hook. Logs FREEDOM_ARROW_LOBBY_OPTIONS: what is shown, each value sent, the first error (then off: the game's button is back).
static class LobbyOptionsBox
{
    static readonly string[] Fixed={"ui_lobby_StartMoney_title","ui_lobby_Income_title","ui_lobby_Timer_title"};
    const float X=20,W=320,Side=18,UnderReady=162,RowH=34,IncomeH=118;   // canvas units; the READY panel is 162 high with its warning line
    static readonly Color Bg=new(0.055f,0.063f,0.075f,1f),Frame=new(0.24f,0.25f,0.27f),Blue=new(0.36f,0.48f,1f),Off=new(0.23f,0.245f,0.27f),TickOff=new(0.4f,0.41f,0.43f);
    static bool broken;static float nextLook;static int said;
    static LobbySettings settings;static bool hide;static RectTransform root;static string built="";
    static PublicOptionsSelectorItem income;static readonly List<PublicOptionsSelectorItem> rows=new();
    static Slider slider;static TextMeshProUGUI percent,each;static readonly List<Image> ticks=new();static readonly List<TextMeshProUGUI> marks=new();static int shown=-1;
    static int wish=-1;static float sendAt,giveUpAt;static long keepLobby;static int keep=-1,keepUid;   // wish = the percent on its way to the lobby; keep = what the host chose in this lobby
    static Sprite knob;
    static void Say(string s){if(said++<40)MelonLogger.Msg("FREEDOM_ARROW_LOBBY_OPTIONS "+s);}

    public static void Tick(float now)
    {
        if(broken)return;
        try
        {
            var ls=RankedMenu.LobbyPanel;if(ls==null){Drop();settings=null;hide=false;return;}
            if(now>=nextLook||settings==null||settings.Pointer!=ls.Pointer){nextLook=now+0.25f;settings=ls;Look(ls);}
            if(hide)HideButton(ls);   // every frame: the game shows its button again with each change of the lobby
            if(root!=null)Follow(now);
        }
        catch(Exception e)
        {
            broken=true;hide=false;MelonLogger.Error("FREEDOM_ARROW_LOBBY_OPTIONS_FAILED: the lobby keeps the game's Additional settings from now on. "+e);
            try{Drop();var b=settings?._publicOptionsButton;if(b!=null)b.gameObject.SetActive(true);}catch{}
        }
    }
    static NetworkLobbyService Lobby(){GameServices.TryGetService<NetworkLobbyService>(out var l,false);return l;}
    // What the lobby holds: the list the game's window fills itself from and the match reads. PublicOptionsSelectorItem.CurrentValue, used here up to 1.0.0-rc.2, never changes on the host's PC (LobbySettings.OnChangeScenarioPublicOption
    // returns at once for the host), so the host's box stood at the first value (Lateralus's log of 29 Dec 2026: every click "ui_lobby_Daytime_Title 1 -> ...").
    static int Value(PublicOptionsSelectorItem it)
    {
        var set=Lobby()?.State?.Options?.ScenarioPublicOptions;
        return set!=null&&set.TryGetValue(it.Option.Uid,out var v)&&v!=null?v.Value:it.CurrentValue;
    }
    static void HideButton(LobbySettings ls)
    {
        var b=ls._publicOptionsButton;if(b!=null&&b.gameObject.activeSelf)b.gameObject.SetActive(false);
        var w=ls._publicOptionsWindow;if(w!=null&&w.gameObject!=b?.gameObject&&w.gameObject.activeSelf)w.gameObject.SetActive(false);
    }
    static void Look(LobbySettings ls)
    {
        var l=Lobby();string map=l?.State?.ScenarioMeta?.Name??"";bool was=hide;income=null;rows.Clear();
        if(l==null||l.LobbyId==0||!map.StartsWith("[FA]",StringComparison.Ordinal)){Back(ls,was);return;}
        var items=ls._publicOptionsWindow?.PublicOptionsSelector?._options;string strange=null;
        for(int i=0;items!=null&&i<items.Count;i++)
        {
            var it=items[i];var o=it?.Option;if(o==null)continue;
            if(o.Name==Conquest.BotIncome.Title)income=it;
            else if(Array.IndexOf(Fixed,o.Name)>=0)continue;
            else if(o.DropdownValues!=null&&o.DropdownValues.Count>1)rows.Add(it);
            else strange=o.Name;
        }
        if(strange!=null){if(was||said==0)Say($"{map} has a setting this box does not know ({strange}): the game's button stays");Back(ls,was);return;}
        hide=true;
        if(RankedMenu.InRankedLobby||DeepSeekLobby.Here||income==null&&rows.Count==0){Drop();return;}
        bool host=l.IsHost;float top=(ModLobbyNoGroup.ShownBox!=null?666f:602f)+UnderReady;
        string key=$"{l.LobbyId}|{map}|{host}|{top}|{FaUi.Chinese()}|{income?.Option.Uid}|{string.Join(",",rows.Select(r=>r.Option.Uid+"="+Value(r)))}";
        if(key==built&&FaUi.Alive(root))return;
        Build(top,host);built=key;
        Say($"{map}: {(income!=null?$"bot income {Value(income)} %":"no bot income")}, {rows.Count} other setting(s), {(host?"host":"guest")}");
    }
    static void Back(LobbySettings ls,bool was)
    {
        Drop();hide=false;var b=ls._publicOptionsButton;var items=ls._publicOptionsWindow?.PublicOptionsSelector?._options;
        if(was&&b!=null&&items!=null&&items.Count>0)b.gameObject.SetActive(true);
    }
    static void Drop(){if(FaUi.Alive(root))UnityEngine.Object.Destroy(root.gameObject);root=null;slider=null;built="";shown=-1;wish=-1;ticks.Clear();marks.Clear();}

    static void Build(float top,bool host)
    {
        int kept=wish;float at=sendAt,until=giveUpAt;Drop();wish=kept;sendAt=at;giveUpAt=until;   // a change on its way survives a rebuild
        root=RankedMenu.LobbyLayer("FA Lobby Options");if(root==null)return;
        var prev=FaUi.Cur;
        try
        {
            FaUi.Cur=root;float h=(income!=null?IncomeH:8)+rows.Count*RowH+(rows.Count>0?8:0),x=Side,w=W-2*Side+2;
            var box=FaUi.Node("Box",X,top,W,h);FaUi.Cur=box;
            FaUi.Img(0,0,W,h,Bg,true);FaUi.Frm(0,0,W,h,Frame,1.5f);if(income!=null)FaUi.Img(0,0,5,h,Blue);
            float y=8;
            if(income!=null)
            {
                FaUi.Txt(x,y,200,28,FaUi.T("BOT INCOME","AI收入"),18,FaUi.Main,true);
                percent=FaUi.Txt(x+w-90,y,90,28,"",20,Blue,true,TextAlignmentOptions.MidlineRight);
                Bar(box,x+10,y+30,w-20,host);
                each=FaUi.Txt(x,y+78,w,24,"",13,FaUi.Dim);each.enableAutoSizing=true;each.fontSizeMax=13;each.fontSizeMin=9;
                y=IncomeH;if(rows.Count>0)FaUi.Img(x,y-6,w,1,FaUi.Line);
            }
            foreach(var r in rows){Row(r,x,y,w,host);y+=RowH;}
        }
        finally{FaUi.Cur=prev;}
    }
    // Unity's own slider, five steps: 100, 125, 150, 175, 200 %
    static void Bar(RectTransform box,float x,float y,float w,bool host)
    {
        int steps=(Conquest.TeamIncomeRule.Highest-Conquest.TeamIncomeRule.Lowest)/Conquest.TeamIncomeRule.Step;
        for(int i=0;i<=steps;i++)marks.Add(FaUi.Txt(x+w*i/steps-30,y+26,60,18,(Conquest.TeamIncomeRule.Lowest+i*Conquest.TeamIncomeRule.Step)+"%",11.5f,FaUi.Dim,false,TextAlignmentOptions.Center));
        var area=FaUi.Node("Slider",x,y,w,28);FaUi.Cur=area;
        FaUi.Img(-10,0,w+20,28,new Color(0,0,0,0),true);FaUi.Img(0,11.5f,w,5,Off);
        for(int i=0;i<=steps;i++)ticks.Add(FaUi.Img(w*i/steps-1,8,2,12,TickOff));
        RectTransform Stretch(string name,float top,float height){FaUi.Cur=area;var hold=FaUi.Node(name,0,top,w,height);FaUi.Cur=hold;var i=FaUi.Img(0,0,0,0,Color.white).rectTransform;i.anchorMin=Vector2.zero;i.anchorMax=Vector2.one;i.pivot=new Vector2(0.5f,0.5f);i.anchoredPosition=i.sizeDelta=Vector2.zero;return i;}
        var fill=Stretch("Fill",11.5f,5);fill.GetComponent<Image>().color=Blue;
        var handle=Stretch("Handle",5,18);handle.sizeDelta=new Vector2(18,0);var hi=handle.GetComponent<Image>();
        if(!FaUi.Alive(knob))knob=RefundRings.Circle(36,0,17.5f);hi.sprite=knob;hi.color=host?FaUi.Main:new Color(0.55f,0.57f,0.6f);
        slider=area.gameObject.AddComponent<Slider>();slider.transition=Selectable.Transition.None;slider.direction=Slider.Direction.LeftToRight;
        slider.minValue=0;slider.maxValue=steps;slider.wholeNumbers=true;slider.fillRect=fill;slider.handleRect=handle;slider.interactable=host;
        slider.value=Step(wish>=0?wish:Value(income));FaUi.Cur=box;
    }
    static int Percent(int step)=>Conquest.TeamIncomeRule.Lowest+step*Conquest.TeamIncomeRule.Step;
    static int Step(int value)=>Mathf.RoundToInt((Conquest.TeamIncomeRule.BotFactor(value)*100f-Conquest.TeamIncomeRule.Lowest)/Conquest.TeamIncomeRule.Step);
    // every frame: the slider follows the lobby, the lobby follows the host's slider
    static void Follow(float now)
    {
        if(slider==null||income?.Option==null)return;
        var l=Lobby();if(l==null)return;int have=Value(income),at=Mathf.RoundToInt(slider.value);
        if(l.IsHost)
        {
            if(shown>=0&&at!=shown){wish=Percent(at);sendAt=now+0.3f;giveUpAt=0;keepLobby=l.LobbyId;keep=wish;keepUid=income.Option.Uid;}   // sent when the knob rests
            else if(wish<0&&keep>=0&&keepLobby==l.LobbyId&&have!=keep&&built!=keptFor){keptFor=built;wish=keep;sendAt=now+1f;giveUpAt=0;slider.value=at=Step(keep);Say($"another map: bot income back to the host's {keep} %");}
            if(wish>=0&&giveUpAt==0&&now>=sendAt)
            {
                if(have!=wish){l.ChangeScenarioPublicOption(income.Option,wish);Say($"bot income {have} -> {wish} %");}
                giveUpAt=now+3f;
            }
            if(wish>=0&&giveUpAt>0){if(have==wish)wish=-1;else if(now>=giveUpAt){Say($"the lobby kept {have} %, not {wish} %");wish=-1;keep=have;}}
        }
        else wish=-1;
        if(wish<0&&at!=Step(have))slider.value=at=Step(have);
        if(at==shown)return;shown=at;
        percent.text=Percent(at)+"%";for(int i=0;i<ticks.Count;i++){ticks[i].color=i<=at?Blue:TickOff;marks[i].color=i==at?FaUi.Main:FaUi.Dim;}
        float f=Conquest.TeamIncomeRule.BotFactor(Percent(at)),income1=Conquest.Prototype.FlatPerMinute*f,start=Conquest.BotIncome.StartPoints*f;
        each.text=FaUi.T(FormattableString.Invariant($"Each bot: {income1:0} a minute, {start:#,0} to start"),FormattableString.Invariant($"每个AI：每分钟{income1:0}，初始{start:#,0}"));
    }
    static string keptFor="";
    // time of day: < value >
    static void Row(PublicOptionsSelectorItem item,float x,float y,float w,bool host)
    {
        var o=item.Option;var keys=new List<int>();foreach(var kv in o.DropdownValues)keys.Add(kv.Key);keys.Sort();
        var name=FaUi.Txt(x,y,120,RowH,Words(o.Name),14,FaUi.Main);name.enableAutoSizing=true;name.fontSizeMax=14;name.fontSizeMin=9;
        int has=Value(item);string value=o.DropdownValues.TryGetValue(has,out var v)?Words(v):has.ToString();
        float left=x+124,right=x+w-26;var t=FaUi.Txt(left+(host?26:0),y,right-left-(host?26:-26),RowH,value,14,FaUi.Main,true,host?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineRight);
        t.enableAutoSizing=true;t.fontSizeMax=14;t.fontSizeMin=9;if(!host)return;
        void Turn(int by)
        {
            var l=Lobby();if(l==null||!l.IsHost)return;int from=Value(item),i=keys.IndexOf(from),to=keys[((i<0?0:i)+by+keys.Count)%keys.Count];
            l.ChangeScenarioPublicOption(o,to);Say($"{o.Name} {from} -> {to}");nextLook=0;
        }
        FaUi.TextButton(left,y+5,24,24,"<",15,FaUi.Main,true,()=>Turn(-1),"lobby option back");
        FaUi.TextButton(right,y+5,24,24,">",15,FaUi.Main,true,()=>Turn(1),"lobby option on");
    }
    // The game's text of a key, in the player's language; else ours. TryResolveSimpleKey looks a key up. GetLocalizedStringPart, used here up to 1.0.0-rc.2, only cuts one language out of a text that holds
    // several, so the box showed the keys (Lateralus 29 Dec 2026: "why does this say ui_lobby_dayti...").
    static string Words(string key)
    {
        try{if(GameServices.TryGetService<Il2CppBrokenArrow.Shared.Ecs.Localization.LocalizationService>(out var loc,false)&&loc!=null&&loc.TryResolveSimpleKey(key,out var s)&&!string.IsNullOrEmpty(s)&&!s.StartsWith("ui_",StringComparison.OrdinalIgnoreCase))return s;}
        catch(Exception e){if(!wordsSaid){wordsSaid=true;Say("the game's text lookup failed, our words are used: "+e.Message);}}
        return key.ToLowerInvariant() switch
        {
            "ui_lobby_daytime_title"=>FaUi.T("Time of day","时间段"),"ui_set_hangar_morning"=>FaUi.T("Morning","早晨"),"ui_set_hangar_day"=>FaUi.T("Day","白天"),
            "ui_set_hangar_day_overcast"=>FaUi.T("Overcast","阴天"),"ui_set_hangar_evening"=>FaUi.T("Evening","傍晚"),"ui_set_hangar_night"=>FaUi.T("Night","夜晚"),_=>key
        };
    }
    static bool wordsSaid;
}
