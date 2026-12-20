using System.Reflection;
using System.Text.Json.Nodes;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
namespace FreedomArrow;
// Lateralus 20 Nov 2026 (thread 1572962048705429598): "it would nice if the map selection in the create mod lobby menu, showed "New" and
// "Updated" when we add new maps or update the existing maps (with version change). Not in a new menu, but just marked with those labels
// either overlaid on the map picture or near it." The build writes UserData/FreedomArrow/map-labels.json: each map compared with the
// current playtest release on the live manifest (tools/pla-specs/map_labels.py). A name the release did not have is New when its name
// without the version number is also new, and Updated when only the version number differs. ArrowQueue's map window draws a picture card
// (Panels.Card, 6 maps or fewer) or a text row (Panels.RowItem) per map (decompiled ArrowQueue.dll 0ab2455b); a postfix puts the tag on
// the newest child of the parent: top right of the picture, or at the right end of the row (the name gets 100 px less room).
// Lateralus 27 Nov 2026: "I want the create a lobby menu to label ranked maps with \"ranked\", similar to the \"last map\", \"new\", and \"updated\"
// labels". A map in the ranked pool (maps.json, MapSizes.IsRanked) also gets RANKED; with two tags the second sits under the first on a picture
// card and to the left of it on a row (the name gets 100 px less room per tag).
static class MapLabels
{
    static readonly Dictionary<string,string> labels=new(StringComparer.OrdinalIgnoreCase);
    static MethodInfo box,label;static bool broken;
    public static void Install(HarmonyLib.Harmony h)
    {
        var path=Path.Combine(MelonEnvironment.GameRootDirectory,"UserData","FreedomArrow","map-labels.json");
        if(File.Exists(path))
            foreach(var (name,v) in JsonNode.Parse(File.ReadAllText(path))!["maps"]!.AsObject()){var s=v!.GetValue<string>();if(s=="new"||s=="updated")labels[name.Trim()]=s;}
        else MelonLogger.Msg("FREEDOM_ARROW_MAP_LABELS: no map-labels.json, so no New / Updated tags");
        var panels=AccessTools.TypeByName("ArrowQueue.Panels");var kit=AccessTools.TypeByName("ArrowQueue.UiKit");
        var card=panels==null?null:AccessTools.Method(panels,"Card");var row=panels==null?null:AccessTools.Method(panels,"RowItem");
        box=kit==null?null:AccessTools.Method(kit,"Box");label=panels==null?null:AccessTools.Method(panels,"Label");
        if(card==null||row==null||box==null||label==null||box.GetParameters().Length!=8||label.GetParameters().Length!=8)
        {MelonLogger.Error("FREEDOM_ARROW_MAP_LABELS: ArrowQueue map cards not found; no New / Updated / Ranked tags");return;}
        h.Patch(card,postfix:new HarmonyMethod(typeof(MapLabels),nameof(AfterCard)));
        h.Patch(row,postfix:new HarmonyMethod(typeof(MapLabels),nameof(AfterRow)));
        MelonLogger.Msg($"FREEDOM_ARROW_MAP_LABELS installed: {string.Join(", ",labels.Select(l=>l.Key+" = "+l.Value))}; ranked tags from maps.json");
    }
    static string NameOf(object m)=>(m?.GetType().GetProperty("Name")?.GetValue(m) as string)?.Trim();
    static void AfterCard(object[] __args){Author(__args);Tag(__args,true);}
    // Lateralus 20 Dec 2026 (thread Lateralus UI: "show me some proposals for putting the author tags on the map selection menu"; then "A",
    // "just keep it english"): a second line in the card's name bar, "by <author>", grey, under the map name. The author is the game's own
    // ScenarioSource.MetaFile.Author (meta.json "author"), so FA maps and Workshop maps both show theirs; no author, no line.
    // ArrowQueue's card (Panels.Card, 320 x 222): the picture sits at the top of a 320 x 180 box, as tall as its own shape needs (FA map
    // pictures: 166), and the name label is at y 190. The name moves up and the author goes under it, both placed from the picture's bottom
    // edge, so the two lines sit in the middle of the bar on FA cards and never cover a full-height (16:9) picture.
    static bool authorOff;static int authorLogs;
    static void Author(object[] a)
    {
        if(authorOff||broken||a[0] is not Transform parent||parent.childCount==0)return;
        try
        {
            var m=a[1] as Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource;
            string author=m?.MetaFile?.Author?.Trim();if(string.IsNullOrEmpty(author))return;
            var item=parent.GetChild(parent.childCount-1);
            if(item.Find("Text") is not RectTransform name)return;   // the card's own name label (the others are inside Preview / Tag)
            float bottom=PictureBottom(item,m),t=Mathf.Clamp((222f-bottom-42f)/14f,0f,1.5f);   // t 0 = 16:9 picture (42 high bar), 1 = FA picture (56)
            float nameY=bottom+2f+6.5f*t,authorY=nameY+19.5f+4f*t;
            name.anchoredPosition=new Vector2(name.anchoredPosition.x,-nameY);
            var text=label.Invoke(null,new object[]{item,11f,12f,authorY,296f,16f,new Color(0.77f,0.78f,0.78f),false}) as Il2CppTMPro.TMP_Text;
            if(text==null)return;
            text.gameObject.name="FaMapAuthor";text.enableWordWrapping=false;text.overflowMode=Il2CppTMPro.TextOverflowModes.Ellipsis;text.raycastTarget=false;
            text.text="<color=#969C9C>by</color> <b><noparse>"+author.Replace("</noparse>","")+"</noparse></b>";
            if(authorLogs++<3)MelonLogger.Msg($"FREEDOM_ARROW_MAP_LABELS author line: '{NameOf(a[1])}' by '{author}', picture bottom {bottom:0}, name at {nameY:0.#}, author at {authorY:0.#}");
        }
        catch(Exception x){authorOff=true;MelonLogger.Error("FREEDOM_ARROW_MAP_LABELS author line failed: no author lines from now on (tags unaffected). "+x.Message);}
    }
    // Where the picture ends inside the 320 x 180 preview box (it is fitted to the width and hangs from the top): from the sprite when the
    // card already has it (the game's own map pictures), else from the preview file's PNG header; unknown = 180, the full box.
    static readonly Dictionary<string,float> previewBottom=new();
    static float PictureBottom(Transform card,Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource m)
    {
        try
        {
            var sp=card.Find("Preview")?.GetComponent<UnityEngine.UI.Image>()?.sprite;
            if(sp!=null&&sp.rect.width>1f)return Mathf.Min(180f,320f*sp.rect.height/sp.rect.width);
            string path=m.PreviewPath;if(string.IsNullOrEmpty(path))return 180f;
            if(previewBottom.TryGetValue(path,out float known))return known;
            float b=180f;
            if(File.Exists(path))
            {
                var h=new byte[24];int n;using(var f=File.OpenRead(path))n=f.Read(h,0,24);
                if(n==24&&h[0]==0x89&&h[1]==0x50&&h[2]==0x4E&&h[3]==0x47)
                {
                    int w=(h[16]<<24)|(h[17]<<16)|(h[18]<<8)|h[19],ht=(h[20]<<24)|(h[21]<<16)|(h[22]<<8)|h[23];
                    if(w>0&&ht>0)b=Mathf.Min(180f,320f*ht/w);
                }
            }
            return previewBottom[path]=b;
        }
        catch{return 180f;}
    }
    static void AfterRow(object[] __args)=>Tag(__args,false);
    static readonly Color NewFill=new(0.19f,0.46f,0.26f,0.95f),UpdatedFill=new(0.24f,0.46f,0.68f,0.95f),RankedFill=new(0.62f,0.45f,0.10f,0.95f);
    static void Tag(object[] a,bool card)
    {
        if(broken||a[0] is not Transform parent||parent.childCount==0||NameOf(a[1]) is not {} name)return;
        var tags=new List<(string text,Color fill)>();
        if(labels.TryGetValue(name,out var kind))tags.Add(kind=="new"?("NEW",NewFill):("UPDATED",UpdatedFill));
        if(MapSizes.IsRanked(name))tags.Add(("RANKED",RankedFill));
        if(tags.Count==0)return;
        try
        {
            var item=parent.GetChild(parent.childCount-1);
            var corner=new Vector2(1f,1f);
            for(int i=0;i<tags.Count;i++)
            {
                var at=card?new Vector2(-10f,-10f-28f*i):new Vector2(-12f-104f*i,-14f);
                var tag=(GameObject)box.Invoke(null,new object[]{item,"FaMapLabel",corner,corner,at,new Vector2(96f,22f),tags[i].fill,false})!;
                var text=label.Invoke(null,new object[]{tag.transform,12f,0f,2f,96f,18f,Color.white,true})!;
                text.GetType().GetProperty("text")!.SetValue(text,tags[i].text);
                var align=text.GetType().GetProperty("alignment")!;align.SetValue(text,Enum.ToObject(align.PropertyType,514));   // centre, as ArrowQueue's own tag
            }
            if(!card&&item.Find("Bar/Text") is RectTransform bar)bar.sizeDelta=new Vector2(bar.sizeDelta.x-100f*tags.Count,bar.sizeDelta.y);
        }
        catch(Exception x){broken=true;MelonLogger.Error("FREEDOM_ARROW_MAP_LABELS_FAILED: no tags from now on. "+x.Message);}
    }
}
