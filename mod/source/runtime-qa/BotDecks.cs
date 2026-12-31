using Il2CppBrokenArrow.Client.Ecs.Decks;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The host of a Player vs. AI lobby chooses the deck of each bot (Osama 31 Dec 2026, 08:21, #Osama: "I want the players to be able to choose their own decks for the AI if they want"). A small button on every bot card opens a list:
// automatic (a drawn deck, as before), one of the host's own decks, or a deck code from the clipboard (DeckCodes.cs). The host's PC plays the bots, so the choice stays on it; other players see no button.
// A choice is kept as a deck code, by lobby and bot slot, until the lobby is left. Commander.BuildDeck reads it at the start of the match (AiDeck.FromDeck). No hook. Log: FREEDOM_ARROW_BOT_DECKS.
internal static class BotDecks
{
    static readonly Dictionary<string,(string code,string name)> picks=new();static long lobby;static Canvas canvas;static string open="",note="";static int page;
    internal static DeckService Service;   // set by DeckFolder when the game starts its deck service
    static void Say(string s)=>MelonLogger.Msg("FREEDOM_ARROW_BOT_DECKS "+s);
    static string Key(TeamSide s,int i)=>$"{s}|{i}";
    // what Commander asks for, "Bravo|0"; null = automatic
    internal static string Of(string slot)=>picks.TryGetValue(slot,out var p)?p.code:null;
    internal static void InLobby(long id){if(id==lobby)return;if(id!=0&&picks.Count>0)picks.Clear();if(id!=0)lobby=id;Close();}
    internal static void Forget(TeamSide s,int i){if(picks.Remove(Key(s,i)))Say($"{s} slot {i}: bot removed, its deck choice is forgotten");}

    // ---- the button on a bot card (VsAiLobby.Slots, host only) ----
    static readonly Dictionary<IntPtr,(GameObject go,Il2CppTMPro.TextMeshProUGUI text)> buttons=new();static readonly Dictionary<int,(TeamSide s,int i)> at=new();
    internal static void Button(LobbySlotView v,TeamSide side,int idx)
    {
        var root=v.transform as RectTransform;if(root==null)return;string label=picks.TryGetValue(Key(side,idx),out var p)?p.name:FaUi.T("DECK: AUTO","卡组：自动");
        if(buttons.TryGetValue(v.Pointer,out var b)&&FaUi.Alive(b.go)){at[b.go.GetInstanceID()]=(side,idx);if(!b.go.activeSelf)b.go.SetActive(true);if(b.text.text!=label)b.text.text=label;b.go.transform.SetAsLastSibling();return;}
        var prev=FaUi.Cur;
        try
        {
            var go=new GameObject("FA_BotDeck");var r=go.AddComponent<RectTransform>();r.SetParent(root,false);r.anchorMin=r.anchorMax=new Vector2(1,0);r.pivot=new Vector2(1,0);r.anchoredPosition=new Vector2(-10,8);r.sizeDelta=new Vector2(190,28);
            go.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout=true;FaUi.Cur=r;int id=go.GetInstanceID();at[id]=(side,idx);
            var bg=FaUi.Img(0,0,190,28,new Color(0,0,0,0.6f),true);FaUi.Frm(0,0,190,28,new Color(FaUi.Green.r,FaUi.Green.g,FaUi.Green.b,0.7f));var t=FaUi.Txt(8,0,174,28,label,14,FaUi.Main,true,Il2CppTMPro.TextAlignmentOptions.Center);
            FaUi.Click(0,0,190,28,()=>{if(VsAiLobby.Current&&at.TryGetValue(id,out var w))Show(w.s,w.i);},bg,"bot deck");buttons[v.Pointer]=(go,t);
        }
        finally{FaUi.Cur=prev;}
    }
    internal static void Hide(LobbySlotView v){if(buttons.TryGetValue(v.Pointer,out var b)&&FaUi.Alive(b.go)&&b.go.activeSelf)b.go.SetActive(false);}

    // ---- the list ----
    static List<DeckDataModel> Mine(){var l=new List<DeckDataModel>();try{var a=Service?.AllValidDecks;for(int i=0;a!=null&&i<a.Length;i++)if(a[i]?.TryCast<DeckDataModel>() is {} d)l.Add(d);}catch(Exception e){Say("own decks not readable: "+e.Message);}return l.OrderBy(d=>d.CountryID).ThenBy(d=>d.Name,StringComparer.OrdinalIgnoreCase).ToList();}
    static string Nation(int c)=>c switch{1=>"RU",2=>"US",4=>"CN",5=>"EU",_=>"#"+c};
    static void Close(){open="";if(FaUi.Alive(canvas))UnityEngine.Object.Destroy(canvas.gameObject);canvas=null;}
    static void Pick(TeamSide s,int i,string code,string name)
    {
        if(code==null)picks.Remove(Key(s,i));else picks[Key(s,i)]=(code,name);
        Say($"{s} slot {i}: {(code==null?"automatic deck":$"'{name}' {code}")}");Close();
    }
    static void Show(TeamSide side,int idx,bool keep=false)
    {
        if(!keep){page=0;note="";}Close();open=Key(side,idx);canvas=FaUi.Overlay("FA Bot Deck",31000);var prev=FaUi.Cur;
        try
        {
            FaUi.Cur=canvas.transform;const float W=640,row=40;const int per=10;var decks=Mine();int pages=Math.Max(1,(decks.Count+per-1)/per);page=Math.Clamp(page,0,pages-1);float H=190+row*(per+1)+(note==""?0:30);
            var back=new GameObject("Back").AddComponent<RectTransform>();back.SetParent(canvas.transform,false);back.anchorMin=Vector2.zero;back.anchorMax=Vector2.one;back.offsetMin=back.offsetMax=Vector2.zero;var dim=back.gameObject.AddComponent<UnityEngine.UI.Image>();dim.color=new Color(0,0,0,0.6f);dim.raycastTarget=true;
            var box=new GameObject("Box").AddComponent<RectTransform>();box.SetParent(canvas.transform,false);box.anchorMin=box.anchorMax=box.pivot=new Vector2(0.5f,0.5f);box.sizeDelta=new Vector2(W,H);FaUi.Cur=box;
            FaUi.Img(0,0,W,H,new Color(0.06f,0.07f,0.08f,0.98f),true);FaUi.Frm(0,0,W,H,FaUi.Border);float y=20;
            FaUi.Txt(28,y,W-56,34,FaUi.T("DECK FOR ","卡组：")+VsAiLobby.BotName(side.ToString(),idx,$"AI {idx+1}"),24,FaUi.Main,true);y+=44;
            var now=Of(open);
            void Row(string text,bool on,Action a){var bg=FaUi.Img(28,y,W-56,row-6,on?new Color(FaUi.Green.r,FaUi.Green.g,FaUi.Green.b,0.18f):FaUi.Panel,true);FaUi.Txt(42,y,W-84,row-6,text,17,on?FaUi.Green:FaUi.Main);FaUi.Click(28,y,W-56,row-6,a,bg,"bot deck row");y+=row;}
            Row(FaUi.T("Automatic: a new random deck every match","自动：每场随机卡组"),now==null,()=>Pick(side,idx,null,""));
            foreach(var d in decks.Skip(page*per).Take(per)){string name=(d.Name??"").Trim(),code=DeckCodes.Encode(d,out int n);Row($"{Nation(d.CountryID)}   {name}   ({n})",now==code,()=>Pick(side,idx,code,name));}
            if(decks.Count==0){FaUi.Txt(42,y,W-84,row-6,FaUi.T("You have no decks of your own yet.","你还没有自己的卡组。"),17,FaUi.Dim);}
            y=64+row*(per+1)+10;
            if(note!=""){FaUi.Txt(28,y,W-56,26,note,16,FaUi.Red);y+=30;}
            if(pages>1){FaUi.TextButton(28,y,44,40,"<",20,FaUi.Main,page>0,()=>{page--;Show(side,idx,true);},"bot deck page");FaUi.Txt(76,y,70,40,$"{page+1} / {pages}",16,FaUi.Dim,false,Il2CppTMPro.TextAlignmentOptions.Center);FaUi.TextButton(150,y,44,40,">",20,FaUi.Main,page<pages-1,()=>{page++;Show(side,idx,true);},"bot deck page");}
            FaUi.TextButton(214,y,250,40,FaUi.T("PASTE DECK CODE","粘贴卡组代码"),17,FaUi.Main,true,()=>Paste(side,idx),"bot deck code");FaUi.TextButton(W-28-140,y,140,40,FaUi.T("CLOSE","关闭"),17,FaUi.Main,true,Close,"bot deck close");
        }
        finally{FaUi.Cur=prev;}
    }
    static void Paste(TeamSide side,int idx)
    {
        try{var d=DeckCodes.Decode(GUIUtility.systemCopyBuffer??"");if(d.Cards.Count==0)throw new FormatException(FaUi.T("This deck is empty.","卡组是空的。"));string c=GUIUtility.systemCopyBuffer;Pick(side,idx,c.Substring(c.IndexOf("FA1-",StringComparison.Ordinal)).Trim(),d.Name.Trim()==""?Nation(d.Country):d.Name.Trim());}
        catch(Exception e){note=e is FormatException?e.Message:FaUi.T("Copy a deck code first (it starts with FA1-).","请先复制卡组代码（以 FA1- 开头）。");Say($"code refused: {e.Message}");Show(side,idx,true);}
    }
}
