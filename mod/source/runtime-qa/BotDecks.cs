using Il2CppBrokenArrow.Client.Ecs.Decks;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Utils;
using Il2CppBrokenArrow.BrokenArrow.Client.Ecs.UI.BaseElements.DropDown;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Tooltip;
using Il2CppInterop.Runtime;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The host of a Player vs. AI lobby chooses the deck of each bot (Osama 31 Dec 2026, 08:21, #Osama: "I want the players to be able to choose their own decks for the AI if they want"; 1 Jan 2027, 14:24: "I just wanted the host to be able to set decks
// for the AI in a player like drop down menu that uses his decks"). Every bot card has the game's own deck dropdown, a copy of the one on a player's card: automatic first (a drawn deck, as before), then the host's own decks. As in a player's list the decks
// of a nation that side may not play are not there; a deck no bot can play stands in it greyed out, with the reason. A deck from a code: "Import deck code" in the deck list. The host's PC plays the bots, so the choice stays on it; other players see nothing.
// A choice is kept as a deck code, by lobby and bot slot, until the lobby is left. Commander.BuildDeck reads it at the start of the match (AiDeck.FromDeck). No hook. Log: FREEDOM_ARROW_BOT_DECKS.
internal static class BotDecks
{
    static long lobby;static readonly bool on=BotDeckPicks.On(Runtime.DllVersion);   // dev builds only, see BotDeckPicks.cs
    internal static DeckService Service;   // set by DeckFolder when the game starts its deck service
    static void Say(string s)=>MelonLogger.Msg("FREEDOM_ARROW_BOT_DECKS "+s);
    static string Key(TeamSide s,int i)=>$"{s}|{i}";
    // what Commander asks for, "Bravo|0"; null = automatic
    internal static string Of(string slot)=>BotDeckPicks.Of(slot,Runtime.DllVersion);
    internal static void InLobby(long id){if(id==lobby)return;if(id!=0)BotDeckPicks.Clear();if(id!=0)lobby=id;}
    internal static void Forget(TeamSide s,int i){if(BotDeckPicks.Remove(Key(s,i)))Say($"{s} slot {i}: bot removed, its deck choice is forgotten");}

    // ---- the dropdown on a bot card (VsAiLobby.Slots, host only, five times a second) ----
    sealed class Drop{public GameObject Go;public UiDropDown Box;public TeamSide Side;public int Idx;public string Has="";public List<(string code,string name)> Rows=new();public Il2CppSystem.Action<int> Picked;}
    static readonly Dictionary<IntPtr,Drop> drops=new();static bool broken;static float readAt=-99;static List<(DeckDataModel d,string code,string why)> mine=new();static string mineKey="";
    static readonly Dictionary<string,string> problems=new();
    internal static void Button(LobbySlotView v,TeamSide side,int idx)
    {
        if(broken||!on)return;
        try
        {
            if(!drops.TryGetValue(v.Pointer,out var b)||!FaUi.Alive(b.Go)){b=Make(v);if(b==null)return;drops[v.Pointer]=b;}
            if(b.Side!=side||b.Idx!=idx){b.Side=side;b.Idx=idx;b.Has="";}
            if(!b.Go.activeSelf)b.Go.SetActive(true);
            if(b.Box._opened)return;   // never under his mouse
            Place(b,v);Read();var ok=VsAiLobby.LaunchNations(side);string want=side+"|"+idx+"|"+string.Join("+",ok)+"|"+mineKey;if(want!=b.Has){Fill(b,ok);b.Has=want;}
        }
        catch(Exception e){broken=true;Say("the deck list on the bot cards is off: "+e);HideAll();}
    }
    internal static void Hide(LobbySlotView v){if(drops.TryGetValue(v.Pointer,out var b))Off(b);}
    internal static void HideAll(){foreach(var b in drops.Values)Off(b);}
    static void Off(Drop b){if(!FaUi.Alive(b.Go)||!b.Go.activeSelf)return;if(b.Box._opened)b.Box.CloseDropdownArea();b.Go.SetActive(false);}
    // a copy of the deck dropdown every slot carries for the player who may sit in it
    static Drop Make(LobbySlotView v)
    {
        var from=v.PlayerInfo?._decksDropdown;if(from==null)return null;
        var go=UnityEngine.Object.Instantiate(from.gameObject,v.transform,false);go.name="FA_BotDeck";var box=go.GetComponent<UiDropDown>();if(box==null){UnityEngine.Object.Destroy(go);return null;}
        (go.GetComponent<UnityEngine.UI.LayoutElement>()??go.AddComponent<UnityEngine.UI.LayoutElement>()).ignoreLayout=true;
        foreach(var t in go.GetComponentsInChildren<UiTooltip>(true))if(box._dropdownItemTemplate==null||!t.transform.IsChildOf(box._dropdownItemTemplate.transform))t.enabled=false;   // the player's own hint ("deck of another nation")
        go.SetActive(true);
        var b=new Drop{Go=go,Box=box};b.Picked=DelegateSupport.ConvertDelegate<Il2CppSystem.Action<int>>(new Action<int>(n=>Picked(b,n)));box.DropdownValueChangedEvent=b.Picked;box.SetInteractable(true,true);
        if(!said){said=true;Say("deck list on the bot cards: a copy of the player card's dropdown");}return b;
    }
    static bool said;static Vector2 at=new(0,-32),size=new(495,32);static float scale=1f;static bool measured;
    // where it stands on a player's card of this lobby (the host has one), so that both look the same; until one is seen: flush under the card
    static void Place(Drop b,LobbySlotView v)
    {
        foreach(var s in LobbyParts.Slots())
        {
            if(s==null||s.Status!=LobbySlotStatus.Occupied||!s.isActiveAndEnabled||s.PlayerInfo?._decksDropdown is not {} dd||!dd.gameObject.activeInHierarchy)continue;
            var r=dd.transform.TryCast<RectTransform>();var root=s.transform.TryCast<RectTransform>();if(r==null||root==null||r.rect.width<50f||root.lossyScale.x<=0f)continue;
            var p=root.InverseTransformPoint(r.TransformPoint(new Vector3(r.rect.xMin,r.rect.yMin,0)));at=new Vector2(p.x-root.rect.xMin,p.y-root.rect.yMin);size=r.rect.size;scale=r.lossyScale.x/root.lossyScale.x;
            if(!measured){measured=true;Say($"as on a player's card: {at.x:0},{at.y:0}, {size.x:0} x {size.y:0}, scale {scale:0.##}");}break;
        }
        var t=b.Go.transform.TryCast<RectTransform>();var to=at+new Vector2(t.pivot.x*size.x,t.pivot.y*size.y)*scale;
        if(t.anchorMin!=Vector2.zero||t.anchorMax!=Vector2.zero){t.anchorMin=t.anchorMax=Vector2.zero;}
        if((t.anchoredPosition-to).sqrMagnitude>0.1f)t.anchoredPosition=to;if((t.sizeDelta-size).sqrMagnitude>0.1f)t.sizeDelta=size;if(Math.Abs(t.localScale.x-scale)>0.001f)t.localScale=new Vector3(scale,scale,1f);
        if(t.GetSiblingIndex()!=t.parent.childCount-1)t.SetAsLastSibling();
    }
    // the host's decks, read again every 3 s: he can change them while the lobby is open
    static void Read()
    {
        if(Time.unscaledTime-readAt<3f)return;readAt=Time.unscaledTime;var l=new List<(DeckDataModel,string,string)>();
        foreach(var d in Mine()){string code;try{code=DeckCodes.Encode(d,out _);}catch(Exception e){Say($"own deck '{d.Name}' left out: {e.Message}");continue;}if(!problems.TryGetValue(code,out var why))problems[code]=why=Commander.BotDeckProblem(code);l.Add((d,code,why));}
        mine=l;mineKey=string.Join(";",l.Select(x=>x.Item1.Name+"="+x.Item2));
    }
    static void Fill(Drop b,List<int> nations)
    {
        var info=LobbyParts.Slots().Where(s=>s!=null).Select(s=>s.PlayerInfo).FirstOrDefault(p=>p!=null&&p._dataBaseService!=null&&p._uiConfig!=null);if(info==null)throw new InvalidOperationException("no player card with the game's services");
        var list=new Il2CppSystem.Collections.Generic.List<DropDownItemContext>();b.Rows.Clear();
        var auto=new UiDropDownItem{Label=FaUi.T("Automatic deck","自动卡组"),Value=0};auto.InitializationCallback=noFlag;b.Rows.Add((null,""));list.Add(auto);
        foreach(var (d,code,why) in mine)
        {
            if(nations.Count>0&&!nations.Contains(d.CountryID))continue;int n=b.Rows.Count;string name=(d.Name??"").Trim();var x=UiDropDownItem.GetDeckDropdownItem(n,d.Cast<IDeckDataModel>(),info._dataBaseService,info._uiConfig);
            x.Value=n;x.Label=why==null?name:$"{name} ({why})";x.Disabled=why!=null;if(why!=null){var flags=x.InitializationCallback;x.InitializationCallback=DelegateSupport.ConvertDelegate<Il2CppSystem.Action<GameObject>>(new Action<GameObject>(go=>{flags?.Invoke(go);Dim(go,0.4f);}));}   // the game keeps its text white
            b.Rows.Add((why==null?code:null,name));list.Add(x);
        }
        b.Box.InitDropdown(list.Cast<Il2CppSystem.Collections.Generic.IEnumerable<DropDownItemContext>>(),false,true);b.Box.SetInteractable(true,true);
        // his choice: still there, or the deck was changed (the same name), or it is gone or its nation is not allowed any more: automatic
        int on=0;if(BotDeckPicks.Get(Key(b.Side,b.Idx),out var p)){on=b.Rows.FindIndex(r=>r.code==p.code);if(on<0)on=b.Rows.FindIndex(r=>r.code!=null&&r.name==p.name);if(on<0){on=0;Choose(b,0,"the chosen deck can not be used here any more");}else if(b.Rows[on].code!=p.code)Choose(b,on,"the deck was changed");}
        b.Box.SetValue(on,true);
    }
    static void Dim(GameObject go,float a)=>(go.GetComponent<CanvasGroup>()??go.AddComponent<CanvasGroup>()).alpha=a;
    // the first entry has no nation: its flag with the two specialization icons is not seen, but keeps its room, so that the name stands under the others (look of 1 Jan 2027)
    static readonly Il2CppSystem.Action<GameObject> noFlag=DelegateSupport.ConvertDelegate<Il2CppSystem.Action<GameObject>>(new Action<GameObject>(go=>{var f=go.transform.Find("Country");if(f!=null)Dim(f.gameObject,0f);}));
    static void Picked(Drop b,int n){try{if(VsAiLobby.Current)Choose(b,n,"");}catch(Exception e){Say("choice not taken: "+e.Message);}}
    static void Choose(Drop b,int n,string why)
    {
        if(n<0||n>=b.Rows.Count)return;var (code,name)=b.Rows[n];if(n>0&&code==null)return;
        if(code==null)BotDeckPicks.Remove(Key(b.Side,b.Idx));else BotDeckPicks.Put(Key(b.Side,b.Idx),code,name);
        Say($"{b.Side} slot {b.Idx}: {(code==null?"automatic deck":$"'{name}' {code}")}{(why==""?"":", "+why)}");
    }
    static List<DeckDataModel> Mine(){var l=new List<DeckDataModel>();try{var a=Service?.AllValidDecks;for(int i=0;a!=null&&i<a.Length;i++)if(a[i]?.TryCast<DeckDataModel>() is {} d)l.Add(d);}catch(Exception e){Say("own decks not readable: "+e.Message);}return l.OrderBy(d=>d.CountryID).ThenBy(d=>d.Name,StringComparer.OrdinalIgnoreCase).ToList();}
}
