using HarmonyLib;
using System.Text.Json;
using MelonLoader.Utils;
using Il2CppBrokenArrow.Client.Ecs.Decks_v2.UI;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.ArmyBuilder;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;

namespace FreedomArrow;

// PLA only. Let the game create its real buttons and callbacks; change capacity, ordering and sprites.
static class ChinaUi
{
    static readonly string[] Addresses=new[]{"FA_CHINA_FLAG","FA_CHINA_AIR_SF","FA_CHINA_ARMORED","FA_CHINA_ROCKET","FA_CHINA_NAVAL","FA_CHINA_MOTORIZED","FA_CHINA_LIGHT","FA_US_BLUE_DRAGON","FA_FRANCE","FA_EUROCORP_FLAG","FA_GERMANY","FA_UK","FA_UK_SAS","FA_ITALY","FA_NLDE","FA_PACIFIC_UNION_FLAG","FA_KR_MARINES","FA_KR_ARMORED","FA_JP_MECH","FA_JP_SOG","FA_SG_DIV"}
        .Concat(typeof(ChinaUi).Assembly.GetManifestResourceNames()
            .Where(n=>n.StartsWith("FreedomArrow.icons.FA_PLA_")&&n.EndsWith(".png")&&!n.EndsWith(SmallEnd))
            .Select(n=>n.Substring("FreedomArrow.icons.".Length,n.Length-"FreedomArrow.icons.".Length-4)))
        .Distinct().ToArray();
    static readonly Dictionary<string,byte[]> png=new();
    // Weapon icons on the 234 px grid come with a second, simpler drawing at half size (<name>_SMALL.png). It becomes mip level 1, so a small
    // box (weapon list) shows that drawing and not a thinned copy of the large one (Lateralus 28 Dec 2026, docs/engine/weapon-hud-icons.md).
    const string SmallEnd="_SMALL.png";
    static readonly Dictionary<string,byte[]> small=new();
    static int smallMade;
    static bool smallFailed;
    static readonly Dictionary<string,Sprite> made=new();
    // UnitOptionButton only rotates native WeaponIcon addresses. FA loadouts
    // need their own cache key. Both WeaponListButton images are mirrored.
    const string Mtl="FA_PLA_WP_MTL30";
    const string Loadout="FA_PLA_LOADOUT_MTL30";
    static int flipped;
    static bool facingFailed;
    static bool failed,plaOnly;
    static Type musicMenu;
    static bool flagLogged;
    static bool Ready=>!failed&&Runtime.IsApplied;
    public static void Install(HarmonyLib.Harmony harmony)
    {
        var config=Path.Combine(MelonEnvironment.UserDataDirectory,"FreedomArrow","pla-specializations.json");
        if(File.Exists(config))plaOnly=JsonDocument.Parse(File.ReadAllText(config)).RootElement.GetProperty("pla_only").GetBoolean();
        foreach(var address in Addresses)
        {
            using var s=typeof(ChinaUi).Assembly.GetManifestResourceStream("FreedomArrow.icons."+address+".png")??throw new InvalidDataException("Missing China UI sprite "+address);
            using var m=new MemoryStream();s.CopyTo(m);png[address]=m.ToArray();
            using var s2=typeof(ChinaUi).Assembly.GetManifestResourceStream("FreedomArrow.icons."+address+SmallEnd);
            if(s2==null)continue;
            using var m2=new MemoryStream();s2.CopyTo(m2);small[address]=m2.ToArray();
        }
        using(var stream=typeof(ChinaUi).Assembly.GetManifestResourceStream("FreedomArrow.InfantryIcons.txt")
            ?? throw new InvalidDataException("Missing infantry icon list"))
        using(var lines=new StreamReader(stream))
            while(lines.ReadLine() is string line)
                if(line.Length>0)Infantry.Add(line.Split(' ')[0]);
        png[Loadout]=png[Mtl];
        png[Loadout+"_OUTLINE"]=png[Mtl+"_OUTLINE"];
        foreach(var end in new[]{"","_OUTLINE"})if(small.TryGetValue(Mtl+end,out var half))small[Loadout+end]=half;
        MelonLogger.Msg($"FA_SMALL_ICONS {small.Count} weapon pictures have a drawing for small boxes (mip level 1, IconsLoader sprites)");
        MelonLogger.Msg($"FA_INFANTRY_ICONS {Infantry.Count} pairs registered in ChinaUi.Seed (IconsLoader.LoadSprite/LoadSpriteAsync/LoadSpecIcon)");
        var seed=new HarmonyMethod(typeof(ChinaUi),nameof(SeedFor));
        harmony.Patch(AccessTools.Method(typeof(IconsLoader),nameof(IconsLoader.LoadSprite)),prefix:seed);
        harmony.Patch(AccessTools.Method(typeof(IconsLoader),nameof(IconsLoader.LoadSpriteAsync)),prefix:seed);
        harmony.Patch(AccessTools.Method(typeof(IconsLoader),nameof(IconsLoader.LoadSpecIcon)),prefix:seed);
        harmony.Patch(AccessTools.Method(typeof(HangarUnitFilter),"Initialize"),prefix:new HarmonyMethod(typeof(ChinaUi),nameof(Capacity)),postfix:new HarmonyMethod(typeof(ChinaUi),nameof(FilterReady)));
        harmony.Patch(AccessTools.Method(typeof(CountryFilterButtonsGroup),"Initialize"),postfix:new HarmonyMethod(typeof(ChinaUi),nameof(CountryRow)));
        harmony.Patch(AccessTools.Method(typeof(DeckCreationPopup),"RenderCountries"),postfix:new HarmonyMethod(typeof(ChinaUi),nameof(DeckCountries)));
        // Reuse the same supplied flag for the shared music menu without modifying its audio DLL.
        musicMenu=AccessTools.TypeByName("FAMusic.MusicMenu");
        var refresh=musicMenu==null?null:AccessTools.Method(musicMenu,"Refresh");
        if(refresh!=null)harmony.Patch(refresh,prefix:new HarmonyMethod(typeof(ChinaUi),nameof(Seed)));
        TallIcons.Install(harmony);
        ArsenalSpecGroups.Install(harmony,plaOnly);
        MelonLogger.Msg("PLA_CHINA_UI hooks installed; native layout/click validation pending");
    }
    // Decode once per sprite. The source fills face right and the outlines left.
    // Leave vehicle-only pictures, legacy placeholders and native icons alone.
    static readonly HashSet<string> Infantry=new(StringComparer.Ordinal);
    static void Decode(Texture2D texture,string address)
    {
        bool flip=!facingFailed && (Infantry.Contains(address) || address==Loadout+"_OUTLINE");
        bool half=!smallFailed&&small.ContainsKey(address);
        if(!ImageConversion.LoadImage(texture,(Il2CppStructArray<byte>)png[address],!flip&&!half))throw new InvalidDataException(address);
        if(half)Small(texture,address,flip);
        if(!flip)return;
        try
        {
            var pixels=texture.GetPixels32();
            int width=texture.width,height=texture.height;
            var span=pixels.AsSpan();
            for(int y=0;y<height;y++)span.Slice(y*width,width).Reverse();
            texture.SetPixels32(pixels);
            texture.Apply(false,true);   // the lower mip levels are already mirrored (Small)
            if(++flipped<=3 || address==Loadout+"_OUTLINE")
                MelonLogger.Msg($"FA_INFANTRY_ICONS mirrored {address} ({flipped})");
        }
        catch(Exception error)
        {
            facingFailed=true;
            MelonLogger.Error($"FA_INFANTRY_ICONS disabled at {address}: {error.Message}");
        }
    }

    // Level 1 = the small drawing, mirrored like the large one. The texture stays readable when Decode still has to mirror level 0.
    static void Small(Texture2D texture,string address,bool flip)
    {
        Texture2D t=null;
        try
        {
            t=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(t,(Il2CppStructArray<byte>)small[address],false))throw new InvalidDataException(address+SmallEnd);
            if(texture.mipmapCount<2||t.width!=texture.width/2||t.height!=texture.height/2)
                throw new InvalidDataException($"{address}{SmallEnd}: {t.width}x{t.height} for {texture.width}x{texture.height}, {texture.mipmapCount} levels");
            var pixels=t.GetPixels32();
            if(flip){var span=pixels.AsSpan();for(int y=0;y<t.height;y++)span.Slice(y*t.width,t.width).Reverse();}
            texture.SetPixels32(pixels,1);
            texture.mipMapBias=-.2f;     // a box of 0.57 to 1 times the large drawing still shows the large one
            texture.Apply(false,!flip);
            if(++smallMade<=3)MelonLogger.Msg($"FA_SMALL_ICONS {address}: {t.width}x{t.height} drawing in level 1 of {texture.mipmapCount}");
        }
        catch(Exception error)
        {
            smallFailed=true;            // the game then shrinks the large drawing by itself
            MelonLogger.Error("FA_SMALL_ICONS off: "+error.Message);
        }
        finally{if(t!=null)UnityEngine.Object.Destroy(t);}
    }

    // Pictures on the tall grid (tripod weapons, 234 x 108): TallIcons gives them a box of their own height.
    public static float Tall(string address)
        =>address!=null&&made.TryGetValue(address,out var sprite)&&sprite!=null&&address.StartsWith("FA_PLA_")&&sprite.rect.height>sprite.rect.width*.45f&&sprite.rect.width==234
            ?sprite.rect.height/90f:1f;

    // On every picture the game loads (1,050 a second in an editor battle with 258 units): look only whether our pictures are still in the game's cache. The game never takes out single pictures, it empties the whole
    // cache (IconsLoader.ClearCache, Dispose), so the last picture written stands for all; the picture asked for is checked too. Writing all of them on every load took 33 s of a minute (rc.2 log, Lateralus 29 Dec 2026).
    static string last;static int refills;
    public static void SeedFor(string __0)
    {
        if(!Ready)return;
        try
        {
            var cache=IconsLoader._sprites;if(cache==null)return;
            if(last!=null&&Holds(cache,last)&&(__0==null||!png.ContainsKey(__0)||Holds(cache,__0)))return;
        }
        catch(Exception e){failed=true;MelonLogger.Error("PLA_CHINA_UI_FAILED: "+e);return;}
        Seed();
        if(++refills<=20)MelonLogger.Msg($"PLA_CHINA_UI {png.Count} pictures written to the game's picture cache ({refills}), asked for {__0}");
    }
    static bool Holds(Il2CppSystem.Collections.Generic.Dictionary<string,Sprite> cache,string address)
        =>made.TryGetValue(address,out var ours)&&ours!=null&&cache.TryGetValue(address,out var have)&&have!=null&&have.Pointer==ours.Pointer;
    public static void Seed()
    {
        if(!Ready)return;
        try
        {
            var cache=IconsLoader._sprites;if(cache==null)return;
            foreach(var address in png.Keys)
            {
                if(!made.TryGetValue(address,out var sprite)||sprite==null)
                {
                    var t=new Texture2D(2,2,TextureFormat.RGBA32,!smallFailed&&small.ContainsKey(address)){name=address,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
                    Decode(t,address);
                    sprite=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),100);sprite.name=address;sprite.hideFlags=HideFlags.HideAndDontSave;made[address]=sprite;
                }
                // Native flag and specialization callers use both plain and prefixed cache addresses.
                foreach(var prefix in new[]{"","outline\\","small\\"})cache[prefix+address]=sprite;
                last=address;
            }
            // Weapon outlines are separate sprites, after all plain aliases have been seeded.
            foreach(var address in png.Keys.Where(a=>a.StartsWith("FA_PLA_")&&a.EndsWith("_OUTLINE")))
                cache["outline\\"+address.Substring(0,address.Length-8)]=made[address];
            if(musicMenu!=null && made.TryGetValue("FA_CHINA_FLAG",out var chinaFlag))
            {
                var flags=AccessTools.Field(musicMenu,"sprites")?.GetValue(null) as System.Collections.IDictionary;
                if(flags!=null)flags["china"]=chinaFlag;
                if(AccessTools.Field(musicMenu,"shown")?.GetValue(null)?.ToString()=="China")
                {
                    var image=AccessTools.Field(musicMenu,"flag")?.GetValue(null) as UnityEngine.UI.Image;
                    if(image!=null)image.sprite=chinaFlag;
                }
                if(!flagLogged){flagLogged=true;MelonLogger.Msg("PLA_CHINA_FLAG canonical supplied image cached for country and music menus");}
            }
        }
        catch(Exception e){failed=true;MelonLogger.Error("PLA_CHINA_UI_FAILED: "+e);}
    }
    public static void Capacity(HangarUnitFilter __instance)
    {
        if(Ready)__instance._maxCountryGroupsCount=Math.Max(8,__instance._maxCountryGroupsCount);   // native cap on Arsenal nation groups; room for Eurocorp (Osama 23 Nov 2026)
    }
    public static void FilterReady(HangarUnitFilter __instance)
    {
        if(Ready)MelonLogger.Msg($"PLA_CHINA_UI_FILTER_READY initialized={__instance._isInitialized} countryGroups={__instance._countryFilterButtonsGroups?.Count} flags={__instance._filterFlagsMapping?.Count} buttons={__instance._flagToButtonMapping?.Count} reset={__instance._unitFilterResetFlag}");
        ArsenalSpecGroups.Apply(__instance);
    }
    public static void CountryRow(CountryFilterButtonsGroup __instance,Countries country)
    {
        if(!Ready)return;
        if(country.Id!=4)return;
        __instance.transform.SetAsLastSibling();
        MelonLogger.Msg("PLA_CHINA_UI Arsenal China row initialized after Russia and USA; next filter bit="+__instance.NextBitIndex);
    }
    public static void DeckCountries(DeckCreationPopup __instance)
    {
        if(!Ready)return;
        var countries=__instance._countries;var buttons=__instance._countryButtons;
        if(countries==null||buttons==null)return;
        int china=-1;
        for(int i=0;i<countries.Length&&i<buttons.Length;i++)
        {
            buttons[i].gameObject.SetActive(true);
            if(countries[i].Id==4){china=i;buttons[i].transform.SetAsLastSibling();}
        }
        if(plaOnly&&china>=0&&__instance._selectedCountryIdx!=china)__instance.OnCountrySelected(buttons[china].gameObject);
        MelonLogger.Msg($"PLA_CHINA_UI deck countries rendered; PLA-units-only={plaOnly}; China index={china}; native callbacks retained");
    }
}
