using System.IO.Compression;
using System.Text;
using HarmonyLib;
using Il2CppBrokenArrow.BrokenArrow.Client.Ecs.UI.Menu.Deck;
using Il2CppBrokenArrow.Client.Ecs.Decks;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.ArmyBuilder;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
namespace FreedomArrow;
// Deck codes (Osama 26 Nov 2026 21:5x PST, #Website thread: "can we make deck codes so we can have people send each other decks? like in
// wargame?"; 21:55 "can you build this please"). Read from GameAssembly 1.2.2.1: every deck-list entry (DeckListButton) has a ShareButton
// (UiButton +0x30) wired to DeckListPanel.OnShareDeckClick, and UrlListenerService.HandleImportDeck(json) exists, but both bodies are empty:
// their RVA 0x5730 is the shared empty-method stub of 11,479 methods, so they must never be patched. This adds our own click handler to
// the vanilla Share button (copies a code to the clipboard) and a native "Import deck code" button cloned from the deck list's
// Create-deck button (reads the clipboard). A code is "FA1-" + base64url(deflate(compact deck)): name, nation, 2 specs, and per card the
// unit, count, transport, skins and option IDs (a mod ID is the option's own ModificationId, so it is not stored). Import builds the deck
// through DeckService.CreateDeck, fills the slots, runs the game's own TryFixDeck (drops anything this build does not have) and SaveDeck.
// Decks stay in Decks/FreedomArrow (DeckFolder.cs). Menu-only: nothing here runs in a battle.
static class DeckCodes
{
    const string Prefix="FA1-";
    const string ImportName="FA Import Deck Code";
    static readonly HashSet<IntPtr> wired=new();
    static readonly List<Il2CppSystem.Action<GameObject,PointerEventData.InputButton>> keep=new();
    static DeckListPanel panel; static Il2CppTMPro.TextMeshProUGUI note; static float noteUntil;
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(DeckListButton),nameof(DeckListButton.Init)),postfix:new HarmonyMethod(typeof(DeckCodes),nameof(AfterButton)));
        h.Patch(AccessTools.Method(typeof(DeckListPanel),nameof(DeckListPanel.LoadDecks)),postfix:new HarmonyMethod(typeof(DeckCodes),nameof(AfterList)));
        MelonLogger.Msg("FREEDOM_ARROW_DECK_CODES installed: Share copies a deck code; 'Import deck code' opens a popup (code, deck name, Confirm)");
    }
    static Il2CppSystem.Action<GameObject,PointerEventData.InputButton> Click(Action a,string what)
    {
        var d=DelegateSupport.ConvertDelegate<Il2CppSystem.Action<GameObject,PointerEventData.InputButton>>(new Action<GameObject,PointerEventData.InputButton>((go,b)=>
        {
            if(b!=PointerEventData.InputButton.Left)return;
            try{a();}catch(Exception e){Say("Deck code failed: "+e.Message);MelonLogger.Error("FREEDOM_ARROW_DECK_CODES "+what+" failed: "+e);}
        }));
        keep.Add(d);return d;
    }
    // ---------------------------------------------------------------- UI
    static void AfterButton(DeckListButton __instance)
    {
        try
        {
            var share=__instance.ShareButton;if(share==null)return;
            share.gameObject.SetActive(true);
            // Osama 28 Nov 23:5x (rc.1, screenshot: the share icon greyed out, clicks did nothing, no share line in his log): the game leaves its
            // unused Share button non-interactable, so its ClickEvent never fires. Make it clickable.
            try{share.SetInteractable(true,true);}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_DECK_CODES share not interactable: "+e.Message);}
            if(!wired.Add(share.Pointer))return;
            var owner=__instance;
            share.add_ClickEvent(Click(()=>Export(owner),"share"));
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_DECK_CODES share button: "+e.Message);}
    }
    static void AfterList(DeckListPanel __instance)
    {
        try
        {
            panel=__instance;
            var create=__instance._createDeckButton;if(create==null)return;
            var parent=create.transform.parent;
            for(int i=0;i<parent.childCount;i++)if(parent.GetChild(i).name==ImportName)return;
            var go=UnityEngine.Object.Instantiate(create.gameObject,parent,false);go.name=ImportName;
            foreach(var tt in go.GetComponentsInChildren<Il2CppBrokenArrow.Shared.Ecs.Localization.TextTarget>(true))UnityEngine.Object.DestroyImmediate(tt);
            var label=go.GetComponentInChildren<Il2CppTMPro.TextMeshProUGUI>(true);
            if(label!=null)label.SetText(Chinese()?"导入卡组代码":"Import deck code");
            go.GetComponent<UiButton>()?.add_ClickEvent(Click(OpenPopup,"import"));
            go.transform.SetSiblingIndex(create.transform.GetSiblingIndex()+1);
            // Osama 27 Nov 2026 17:4x: "The import deck code is right over the new deck. I can't press either button." The header has no layout
            // group, so the copy sat exactly on the Create button. dev.8 split the place in half, but the two labels still ran into each other
            // (Lateralus's dev.8 screen). 21:2x "the import deck code needs to go above the new deck button": Create keeps its own place and
            // size; Import is the same size, one button height plus 6 px above it.
            var crt=create.GetComponent<RectTransform>();var irt=go.GetComponent<RectTransform>();
            if(crt!=null&&irt!=null)
            {
                irt.anchorMin=crt.anchorMin;irt.anchorMax=crt.anchorMax;irt.pivot=crt.pivot;irt.sizeDelta=crt.sizeDelta;
                irt.anchoredPosition=crt.anchoredPosition+new Vector2(0f,crt.rect.height+6f);
            }
            var nt=new GameObject("FA Deck Code Note");nt.layer=go.layer;
            var rt=nt.AddComponent<RectTransform>();rt.SetParent(go.transform,false);
            rt.anchorMin=new Vector2(0f,1f);rt.anchorMax=new Vector2(1f,1f);rt.pivot=new Vector2(0.5f,0f);rt.anchoredPosition=new Vector2(0f,4f);rt.sizeDelta=new Vector2(0f,40f);   // above Import, so it never covers Create
            note=nt.AddComponent<Il2CppTMPro.TextMeshProUGUI>();
            if(label!=null&&label.font!=null)note.font=label.font;
            note.fontSize=16;note.enableWordWrapping=true;note.alignment=Il2CppTMPro.TextAlignmentOptions.Bottom;note.raycastTarget=false;note.color=new Color(1f,0.85f,0.4f,1f);note.SetText("");
            MelonLogger.Msg($"FREEDOM_ARROW_DECK_CODES import button made from '{create.gameObject.name}' under '{parent.name}' (label {(label!=null?"set":"not found")})");
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_DECK_CODES import button: "+e.Message);}
    }
    public static void Tick(){ if(note!=null&&noteUntil>0f&&Time.unscaledTime>noteUntil){noteUntil=0f;try{note.SetText("");}catch{note=null;}} }
    static void Say(string s){MelonLogger.Msg("FREEDOM_ARROW_DECK_CODES: "+s);try{if(note!=null){note.SetText(s);noteUntil=Time.unscaledTime+6f;}}catch{note=null;}}
    static bool Chinese(){try{return Application.systemLanguage==SystemLanguage.Chinese||Application.systemLanguage==SystemLanguage.ChineseSimplified;}catch{return false;}}
    // ---------------------------------------------------------------- export
    static void Export(DeckListButton b)
    {
        var m=b.DeckDataModel?.TryCast<DeckDataModel>();
        if(m==null){Say("This deck can't be shared.");return;}
        var code=Encode(m,out int cards);
        try{GUIUtility.systemCopyBuffer=code;}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_DECK_CODES clipboard: "+e.Message);}
        Say(Chinese()?$"已复制卡组代码（{cards} 张卡，{code.Length} 字符）":$"Deck code copied: {cards} cards, {code.Length} characters. Paste it anywhere.");
        DiagnosticLog.Write("deck_code_export",new{deck=m.Name,cards,length=code.Length});
        ShowCode(m.Name,code,cards);
    }
    // Osama 28 Nov 23:5x: "we need the share button to export codes into our clipboard... or at least come up with a popup that shows the deck code
    // for us to copy". Share copies to the clipboard and also opens this popup: the deck name and its code in a read-only line you can select and
    // copy (Ctrl+A, Ctrl+C), COPY puts it on the clipboard again, CLOSE closes it. Built like the import popup.
    static GameObject sharePopup;static Il2CppTMPro.TMP_InputField shareCode;static Il2CppTMPro.TextMeshProUGUI shareTitle,shareStatus;static string shareText;
    static void ShowCode(string name,string code,int cards)
    {
        shareText=code;bool zh=Chinese();
        if(sharePopup==null)
        {
            var create=panel?._createDeckButton;var searchUi=panel?._nameFilterField;
            var canvas=panel?.GetComponentInParent<Canvas>()?.rootCanvas;if(create==null||searchUi==null||canvas==null)return;
            var font=create.GetComponentInChildren<Il2CppTMPro.TextMeshProUGUI>(true);
            sharePopup=new GameObject("FA Deck Code Share Popup");sharePopup.layer=create.gameObject.layer;
            var root=sharePopup.AddComponent<RectTransform>();root.SetParent(canvas.transform,false);
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
            var dim=sharePopup.AddComponent<UnityEngine.UI.Image>();dim.color=new Color(0f,0f,0f,0.6f);dim.raycastTarget=true;
            var box=Node(root,"Box",new Vector2(0.5f,0.5f),Vector2.zero,new Vector2(720f,300f));
            var bg=box.gameObject.AddComponent<UnityEngine.UI.Image>();bg.color=new Color(0.07f,0.08f,0.10f,0.98f);bg.raycastTarget=true;
            Text(box,zh?"卡组代码":"DECK CODE",font,30f,new Vector2(0f,110f),new Vector2(660f,44f),Color.white,true);
            shareTitle=Text(box,"",font,18f,new Vector2(0f,64f),new Vector2(660f,26f),new Color(0.75f,0.77f,0.78f),false);
            shareCode=Input(box,searchUi.gameObject,new Vector2(0f,22f),"");shareCode.readOnly=true;
            shareStatus=Text(box,"",font,17f,new Vector2(0f,-28f),new Vector2(660f,30f),new Color(0.55f,0.85f,0.55f),false);
            Button(box,create.gameObject,zh?"复制":"COPY",new Vector2(-130f,-100f),()=>{GUIUtility.systemCopyBuffer=shareText;shareStatus.SetText(Chinese()?"已复制到剪贴板":"Copied to the clipboard");},"copy");
            Button(box,create.gameObject,zh?"关闭":"CLOSE",new Vector2(130f,-100f),()=>sharePopup.SetActive(false),"close");
            MelonLogger.Msg("FREEDOM_ARROW_DECK_CODES share popup built");
        }
        sharePopup.SetActive(true);sharePopup.transform.SetAsLastSibling();
        shareTitle.SetText(zh?$"“{name}”：{cards} 张卡":$"\"{name}\": {cards} cards");
        shareCode.text=code;shareStatus.SetText(zh?"已复制到剪贴板":"Copied to the clipboard");
        try{shareCode.ActivateInputField();shareCode.selectionAnchorPosition=0;shareCode.selectionFocusPosition=code.Length;}catch{}
    }
    static IEnumerable<UnitCategoryType> Cats()=>Enum.GetValues(typeof(UnitCategoryType)).Cast<UnitCategoryType>();
    public static string Encode(DeckDataModel m,out int cards)
    {
        var w=new MemoryStream();cards=0;
        void V(int x){uint u=(uint)Math.Max(0,x);while(u>=0x80){w.WriteByte((byte)(u|0x80));u>>=7;}w.WriteByte((byte)u);}
        V(1);V(m.CountryID);V(m.Spec1ID);V(m.Spec2ID);
        var nb=Encoding.UTF8.GetBytes((m.Name??"").Length>40?m.Name.Substring(0,40):(m.Name??""));V(nb.Length);w.Write(nb,0,nb.Length);
        var slots=m._slots;
        foreach(var cat in Cats())
        {
            if(slots==null||!slots.TryGetValue(cat,out var row)||row==null)continue;
            var used=new List<DeckSlotModel>();
            for(int i=0;i<row.Length;i++){var s=row[i];if(s!=null&&s.UnitID!=0&&s.Count>0)used.Add(s);}
            if(used.Count==0)continue;
            V((int)cat+1);V(used.Count);
            foreach(var s in used)
            {
                cards++;
                var mods=Opts(s.ModList);var tmods=s.TransportID!=0?Opts(s.TransportModList):new List<int>();
                int f=(s.TransportID!=0?1:0)|(s.UnitSkinId!=0?2:0)|(s.TransportSkinId!=0?4:0)|(mods.Count>0?8:0)|(tmods.Count>0?16:0);
                V(s.UnitID);V(s.Count);V(f);
                if((f&1)!=0){V(s.TransportID);V(s.TransportCount);}
                if((f&2)!=0)V(s.UnitSkinId);
                if((f&4)!=0)V(s.TransportSkinId);
                if((f&8)!=0){V(mods.Count);foreach(var o in mods)V(o);}
                if((f&16)!=0){V(tmods.Count);foreach(var o in tmods)V(o);}
            }
        }
        V(0);
        var z=new MemoryStream();
        using(var d=new DeflateStream(z,System.IO.Compression.CompressionLevel.SmallestSize,true))d.Write(w.ToArray(),0,(int)w.Length);
        return Prefix+Convert.ToBase64String(z.ToArray()).TrimEnd('=').Replace('+','-').Replace('/','_');
    }
    static List<int> Opts(Il2CppSystem.Collections.Generic.List<DeckModData> l)
    {
        var r=new List<int>();if(l==null)return r;
        for(int i=0;i<l.Count;i++){var o=l[i];if(o!=null&&o.OptionID!=0)r.Add(o.OptionID);}
        return r;
    }
    // ---------------------------------------------------------------- import
    public sealed class Card{public UnitCategoryType Cat;public int Unit,Count,Transport,TransportCount,Skin,TransportSkin;public List<int> Mods=new(),TransportMods=new();}
    public sealed class Decoded{public int Country,Spec1,Spec2;public string Name="";public List<Card> Cards=new();}
    public static Decoded Decode(string text)
    {
        int at=text.IndexOf(Prefix,StringComparison.Ordinal);
        if(at<0)throw new FormatException(Chinese()?"请在上方粘贴卡组代码（以 FA1- 开头）。":"Paste a deck code (it starts with FA1-) into the code line.");
        var sb=new StringBuilder();
        for(int i=at+Prefix.Length;i<text.Length;i++){char c=text[i];if(char.IsLetterOrDigit(c)||c=='-'||c=='_')sb.Append(c);else if(!char.IsWhiteSpace(c))break;}
        var b64=sb.ToString().Replace('-','+').Replace('_','/');b64+=new string('=',(4-b64.Length%4)%4);
        var raw=new MemoryStream();
        using(var d=new DeflateStream(new MemoryStream(Convert.FromBase64String(b64)),CompressionMode.Decompress))d.CopyTo(raw);
        var buf=raw.ToArray();int p=0;
        int V(){int r=0,sh=0;while(true){if(p>=buf.Length)throw new FormatException("The deck code is cut short.");byte x=buf[p++];r|=(x&0x7F)<<sh;if((x&0x80)==0)return r;sh+=7;if(sh>28)throw new FormatException("Bad deck code.");}}
        if(V()!=1)throw new FormatException("This deck code is from a newer Freedom Arrow. Update the mod first.");
        var o=new Decoded{Country=V(),Spec1=V(),Spec2=V()};
        int n=V();if(n<0||n>200||p+n>buf.Length)throw new FormatException("Bad deck code.");o.Name=Encoding.UTF8.GetString(buf,p,n);p+=n;
        for(int c=V();c!=0;c=V())
        {
            int count=V();if(count>40)throw new FormatException("Bad deck code.");
            for(int i=0;i<count;i++)
            {
                var k=new Card{Cat=(UnitCategoryType)(c-1),Unit=V(),Count=V()};int f=V();
                if((f&1)!=0){k.Transport=V();k.TransportCount=V();}
                if((f&2)!=0)k.Skin=V();
                if((f&4)!=0)k.TransportSkin=V();
                if((f&8)!=0){int m=V();for(int j=0;j<m;j++)k.Mods.Add(V());}
                if((f&16)!=0){int m=V();for(int j=0;j<m;j++)k.TransportMods.Add(V());}
                o.Cards.Add(k);
            }
        }
        return o;
    }
    static DeckService Service()=>panel?._deckService;
    // Returns the message for the player; throws FormatException for a bad code (the popup shows it and stays open).
    static string Import(string code,string wantedName)
    {
        var svc=Service();if(svc==null)throw new FormatException(Chinese()?"请先打开卡组列表。":"Open the deck list first.");
        var db=svc._dbService;if(db==null||!db.IsLoaded)throw new FormatException(Chinese()?"单位数据尚未加载。":"Unit data is not loaded yet.");
        var d=Decode(code??"");
        // Name: the one typed in the popup, else the shared name; made unique among this player's decks.
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var all=svc.AllValidDecks;if(all!=null)foreach(var x in all)if(x?.Name!=null)names.Add(x.Name);
        string baseName=!string.IsNullOrWhiteSpace(wantedName)?wantedName.Trim():string.IsNullOrWhiteSpace(d.Name)?"Imported deck":d.Name.Trim(),name=baseName;
        for(int i=2;names.Contains(name);i++)name=$"{baseName} ({i})";
        int dropped=0;
        var m=svc.CreateDeck(name,d.Country,d.Spec1,d.Spec2);
        if(m==null)throw new FormatException(Chinese()?"游戏不接受这个国家或专精组合。":"The game refused this nation or specialization pair.");
        var slots=m._slots;
        if(slots==null){slots=new Il2CppSystem.Collections.Generic.Dictionary<UnitCategoryType,Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<DeckSlotModel>>();m._slots=slots;}
        foreach(var g in d.Cards.GroupBy(k=>k.Cat))
        {
            var list=g.ToList();
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<DeckSlotModel> row=null;
            if(slots.ContainsKey(g.Key))row=slots[g.Key];
            int len=Math.Max(row?.Length??0,list.Count);
            if(row==null||row.Length<len)
            {
                var nr=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<DeckSlotModel>(len);
                for(int i=0;i<len;i++)nr[i]=row!=null&&i<row.Length&&row[i]!=null?row[i]:new DeckSlotModel{Category=g.Key,SlotIndex=i};
                row=nr;slots[g.Key]=row;
            }
            for(int i=0;i<list.Count;i++)
            {
                var k=list[i];
                if(db.GetUnitById(k.Unit,false)==null){dropped++;continue;}
                var s=row[i]??new DeckSlotModel();row[i]=s;
                s.Category=g.Key;s.SlotIndex=i;s.UnitID=k.Unit;s.Count=k.Count;s.UnitSkinId=k.Skin;
                s.ModList=Mods(db,k.Mods,ref dropped);
                if(k.Transport!=0&&db.GetUnitById(k.Transport,false)!=null){s.TransportID=k.Transport;s.TransportCount=k.TransportCount;s.TransportSkinId=k.TransportSkin;s.TransportModList=Mods(db,k.TransportMods,ref dropped);}
                else{if(k.Transport!=0)dropped++;s.TransportID=0;s.TransportCount=0;s.TransportModList=new Il2CppSystem.Collections.Generic.List<DeckModData>();}
            }
        }
        svc.TryFixDeck(m.Cast<IDeckDataModel>(),false,out bool fixedOk);
        bool saved=svc.SaveDeck(m,m.Name);
        try{panel.LoadDecks();}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_DECK_CODES list refresh: "+e.Message);}
        DiagnosticLog.Write("deck_code_import",new{name,cards=d.Cards.Count,dropped,fixedOk,saved,country=d.Country,spec1=d.Spec1,spec2=d.Spec2});
        return Chinese()?$"已导入卡组“{name}”：{d.Cards.Count} 张卡"+(dropped>0?$"，{dropped} 项本版本没有，已移除":""):$"Imported \"{name}\": {d.Cards.Count} cards"+(dropped>0?$"; {dropped} item(s) not in this build were left out":"")+(saved?"":" (save failed, see log)");
    }

    // ---------------------------------------------------------------- import popup
    // Osama 28 Nov 2026 23:1x: "when we click the import deck code, a pop up with an empty text line should pop up, another text area for the
    // name of the deck, there should be a button to confirm to enter the deck. After that it adds the deck to your deck list". The popup is a
    // full-screen dim layer on the deck list's canvas with two input lines cloned from the deck list's own search box (their filter listeners
    // removed) and Confirm / Cancel cloned from the Create-deck button. Confirm imports and closes; a bad code keeps the popup open with the reason.
    static GameObject popup;static Il2CppTMPro.TMP_InputField codeIn,nameIn;static Il2CppTMPro.TextMeshProUGUI status;
    static void OpenPopup()
    {
        if(popup!=null){popup.SetActive(true);popup.transform.SetAsLastSibling();Reset();return;}
        var create=panel?._createDeckButton;var searchUi=panel?._nameFilterField;
        if(create==null||searchUi==null){Say("Open the deck list first.");return;}
        var canvas=panel.GetComponentInParent<Canvas>()?.rootCanvas;if(canvas==null){Say("Deck list not ready.");return;}
        bool zh=Chinese();
        var font=create.GetComponentInChildren<Il2CppTMPro.TextMeshProUGUI>(true);
        popup=new GameObject("FA Deck Code Popup");popup.layer=create.gameObject.layer;
        var root=popup.AddComponent<RectTransform>();root.SetParent(canvas.transform,false);
        root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;root.SetAsLastSibling();
        var dim=popup.AddComponent<UnityEngine.UI.Image>();dim.color=new Color(0f,0f,0f,0.6f);dim.raycastTarget=true;
        var box=Node(root,"Box",new Vector2(0.5f,0.5f),new Vector2(0f,0f),new Vector2(720f,360f));
        var bg=box.gameObject.AddComponent<UnityEngine.UI.Image>();bg.color=new Color(0.07f,0.08f,0.10f,0.98f);bg.raycastTarget=true;
        Text(box,zh?"导入卡组代码":"IMPORT DECK CODE",font,30f,new Vector2(0f,140f),new Vector2(660f,44f),Color.white,true);
        Text(box,zh?"卡组代码（以 FA1- 开头）":"Deck code (starts with FA1-)",font,18f,new Vector2(0f,92f),new Vector2(660f,26f),new Color(0.75f,0.77f,0.78f),false);
        codeIn=Input(box,searchUi.gameObject,new Vector2(0f,56f),zh?"在此粘贴代码":"Paste the code here");
        Text(box,zh?"卡组名称（留空则使用代码中的名称）":"Deck name (leave empty to keep the name in the code)",font,18f,new Vector2(0f,6f),new Vector2(660f,26f),new Color(0.75f,0.77f,0.78f),false);
        nameIn=Input(box,searchUi.gameObject,new Vector2(0f,-30f),zh?"卡组名称":"Deck name");
        status=Text(box,"",font,17f,new Vector2(0f,-78f),new Vector2(660f,40f),new Color(1f,0.55f,0.45f),false);status.enableWordWrapping=true;
        Button(box,create.gameObject,zh?"确认":"CONFIRM",new Vector2(-130f,-140f),Confirm,"confirm");
        Button(box,create.gameObject,zh?"取消":"CANCEL",new Vector2(130f,-140f),()=>popup.SetActive(false),"cancel");
        Reset();
        MelonLogger.Msg("FREEDOM_ARROW_DECK_CODES import popup built");
    }
    static void Reset(){try{codeIn.text="";nameIn.text="";status.SetText("");codeIn.ActivateInputField();}catch{}}
    static void Confirm()
    {
        try{var msg=Import(codeIn.text,nameIn.text);popup.SetActive(false);Say(msg);}
        catch(Exception e){var m=e is FormatException?e.Message:"Deck code failed: "+e.Message;status.SetText(m);MelonLogger.Msg("FREEDOM_ARROW_DECK_CODES: "+m);}
    }
    static RectTransform Node(Transform parent,string name,Vector2 anchor,Vector2 pos,Vector2 size)
    {
        var go=new GameObject(name);go.layer=parent.gameObject.layer;var rt=go.AddComponent<RectTransform>();rt.SetParent(parent,false);
        rt.anchorMin=rt.anchorMax=anchor;rt.pivot=new Vector2(0.5f,0.5f);rt.anchoredPosition=pos;rt.sizeDelta=size;return rt;
    }
    static Il2CppTMPro.TextMeshProUGUI Text(Transform parent,string text,Il2CppTMPro.TextMeshProUGUI like,float size,Vector2 pos,Vector2 box,Color c,bool bold)
    {
        var t=Node(parent,"Text",new Vector2(0.5f,0.5f),pos,box).gameObject.AddComponent<Il2CppTMPro.TextMeshProUGUI>();
        if(like?.font!=null)t.font=like.font;
        t.fontSize=size;t.color=c;t.alignment=Il2CppTMPro.TextAlignmentOptions.MidlineLeft;t.raycastTarget=false;t.enableWordWrapping=false;
        if(bold)t.fontStyle=Il2CppTMPro.FontStyles.Bold;t.SetText(text);return t;
    }
    static Il2CppTMPro.TMP_InputField Input(Transform parent,GameObject template,Vector2 pos,string hint)
    {
        var go=UnityEngine.Object.Instantiate(template,parent,false);go.name="FA Deck Code Input";go.SetActive(true);
        foreach(var tt in go.GetComponentsInChildren<Il2CppBrokenArrow.Shared.Ecs.Localization.TextTarget>(true))UnityEngine.Object.DestroyImmediate(tt);
        var rt=go.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=new Vector2(0.5f,0.5f);rt.pivot=new Vector2(0.5f,0.5f);rt.anchoredPosition=pos;rt.sizeDelta=new Vector2(660f,Mathf.Max(rt.rect.height,40f));
        var inp=go.GetComponentInChildren<Il2CppTMPro.TMP_InputField>(true);
        // The clone carries the search box's filter listeners; fresh events keep typing here from filtering the deck list.
        inp.onValueChanged=new Il2CppTMPro.TMP_InputField.OnChangeEvent();inp.onEndEdit=new Il2CppTMPro.TMP_InputField.SubmitEvent();
        inp.onSubmit=new Il2CppTMPro.TMP_InputField.SubmitEvent();inp.onSelect=new Il2CppTMPro.TMP_InputField.SelectionEvent();inp.onDeselect=new Il2CppTMPro.TMP_InputField.SelectionEvent();
        inp.characterLimit=0;inp.lineType=Il2CppTMPro.TMP_InputField.LineType.SingleLine;inp.text="";
        if(inp.placeholder!=null){var ph=inp.placeholder.TryCast<Il2CppTMPro.TMP_Text>();if(ph!=null)ph.SetText(hint);}
        return inp;
    }
    static void Button(Transform parent,GameObject template,string label,Vector2 pos,Action a,string what)
    {
        var go=UnityEngine.Object.Instantiate(template,parent,false);go.name="FA Deck Code "+what;go.SetActive(true);
        foreach(var tt in go.GetComponentsInChildren<Il2CppBrokenArrow.Shared.Ecs.Localization.TextTarget>(true))UnityEngine.Object.DestroyImmediate(tt);
        go.GetComponentInChildren<Il2CppTMPro.TextMeshProUGUI>(true)?.SetText(label);
        var rt=go.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=new Vector2(0.5f,0.5f);rt.pivot=new Vector2(0.5f,0.5f);rt.anchoredPosition=pos;rt.sizeDelta=new Vector2(220f,Mathf.Max(rt.rect.height,44f));
        go.GetComponent<UiButton>()?.add_ClickEvent(Click(a,what));
    }
    static Il2CppSystem.Collections.Generic.List<DeckModData> Mods(Il2CppBrokenArrow.Shared.Ecs.DataBaseService db,List<int> opts,ref int dropped)
    {
        var l=new Il2CppSystem.Collections.Generic.List<DeckModData>();
        foreach(var id in opts)
        {
            var o=db.GetOptionById(id);var mod=o!=null?db.GetModificationById(o.ModificationId):null;
            if(o==null||mod==null){dropped++;continue;}
            l.Add(new DeckModData(mod,o));
        }
        return l;
    }
}
