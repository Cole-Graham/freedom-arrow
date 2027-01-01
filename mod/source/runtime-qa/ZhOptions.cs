using System.Collections;
using HarmonyLib;
using MelonLoader;
namespace FreedomArrow;
// Chinese for the Freedom Arrow settings tab (Lateralus 10 Dec 2026, thread Lateralus2: "make sure the entire Freedom Arrow options menu and
// all tabs within it has support for Chinese"). The tab is built by the ActualArrow DLLs: TeamVoice.SettingsPage (its own rows, the HudQuick,
// ArrowQueue, SteamAvatars and AirSalvo rows, the topic buttons, the mic test) and FlatIncomeMod.SettingsTab (the "Speer" list), which
// TeamVoice.SpeerTab translates. Both only know Russian and English; the DLLs are not changed. When the game language is Chinese:
// - TeamVoice.Lang.T(ru, en) prefix: returns the Chinese for en from Table (every TeamVoice row, description, title, topic and choice).
// - TeamVoice.SpeerTab.Language(ru) prefix: fills SpeerTab's Russian dictionary with the Chinese for its English keys and passes ru = true,
//   so SpeerTab's own code puts Chinese into FlatIncomeMod's labels, sections and choices. Any other language restores the Russian values.
//   SpeerTab._back (Russian -> English, used for topics and help) is cleared on each switch.
// - TeamVoice.SpeerTab.FixDrawn(ru) prefix: the same for its six drawn hints.
// - TeamVoice.SpeerTab+Wrapped.Call postfix: FlatIncomeMod button texts returned by code ("Reset to defaults", "Open editor").
// Missing entries stay English. The tab name stays "Freedom Arrow" (ThirdPartyOptions). None of these run per unit.
// Logs: one install line per hook, the first Chinese text, each language switch of the FlatIncomeMod list, the first error (then off).
// Russian labels in an English game (Osama 28 Dec 2026: "the mute buttons are in russian, should be all in english"): TeamVoice.Lang.Ru starts as
// true and is only set from the game language when the Settings screen opens (Lang.From), so the scoreboard's voice panel, the lobby mute tip and the
// talk hints were Russian until then. Install sets it to false, and T (which every such label calls) sets it from the game language: Russian only
// when the game itself is in Russian.
// HudQuick.Text.Ru is the same switch in HudQuick (the column headers DAMAGE DEALT / DAMAGE TAKEN / MISSILES INTERCEPTED after a match). It was set when HudQuick built its HUD button, which ThirdPartyOptions
// skips since 1.0.0, so the headers were Russian for everybody (Lateralus 29 Dec 2026: "why is there russian on the header titles of the post-game screen"). Set here with TeamVoice's.
// Every shipped DLL was read for the same fault (29 Dec 2026, docs/engine/hud-editor.md). ArrowQueue and HudQuick also turned Russian whenever the language could not be read. Now one answer counts for all three:
// Russian() below. It stands in for HudQuick.Text.Detect and ArrowQueue.Game.LangRu (prefixes; one is called on a language change, the other every 2 s).
static class ZhOptions
{
    static readonly List<System.Reflection.FieldInfo> ruFields=new();static bool saidLang;
    static string Code(){try{GameServices.TryGetService<Il2CppBrokenArrow.Shared.Ecs.Localization.LocalizationService>(out var loc,false);return (loc?.CurrentLanguage??"").Trim().ToLowerInvariant();}catch{return "";}}
    // the game's language; while it is not known, the language of Windows
    static bool Russian(string code)=>code==""?UnityEngine.Application.systemLanguage==UnityEngine.SystemLanguage.Russian:code.StartsWith("ru");
    static void Follow()
    {
        var c=Code();bool ru=Russian(c);
        foreach(var f in ruFields)if((bool)f.GetValue(null)!=ru)f.SetValue(null,ru);
        if(!saidLang&&c!=""&&ruFields.Count>0){saidLang=true;MelonLogger.Msg($"FREEDOM_ARROW_ZH_OPTIONS texts of {string.Join(", ",ruFields.Select(f=>f.DeclaringType!.Namespace))} follow the game language '{c}': {(ru?"Russian":"English")}");}
    }
    static bool Detect(){try{Follow();return false;}catch{return true;}}
    static bool LangRu(ref bool __result){try{__result=Russian(Code());return false;}catch{return true;}}
    static void Languages(HarmonyLib.Harmony h)
    {
        foreach(var t in new[]{"TeamVoice.Lang","HudQuick.Text","ArrowQueue.Text"})
        {
            var f=AccessTools.Field(AccessTools.TypeByName(t),"Ru");
            if(f==null||f.FieldType!=typeof(bool))MelonLogger.Warning($"FREEDOM_ARROW_ZH_OPTIONS {t}.Ru not found: its texts may be Russian");else ruFields.Add(f);
        }
        Follow();
        Patch(h,AccessTools.Method(AccessTools.TypeByName("HudQuick.Text"),"Detect"),nameof(Detect),null,"HudQuick takes our answer for the language");
        Patch(h,AccessTools.Method(AccessTools.TypeByName("ArrowQueue.Game"),"LangRu"),nameof(LangRu),null,"ArrowQueue takes our answer for the language");
    }
    static bool broken,saidT;static string applied="ru";static float nextLang=-1f;static bool zh;
    static Dictionary<string,string> ruDict,ruOrig;static Array drawn;static object[] drawnOrig;
    static System.Reflection.FieldInfo backF,langF;

    public static bool Zh()
    {
        if(UnityEngine.Time.unscaledTime>=nextLang){nextLang=UnityEngine.Time.unscaledTime+1f;zh=FaUi.Chinese();Follow();}
        return zh;
    }

    public static void Install(HarmonyLib.Harmony h)
    {
        try{Languages(h);}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_ZH_OPTIONS language of the third-party texts: "+e.Message);}
        var lang=AccessTools.TypeByName("TeamVoice.Lang");var speer=AccessTools.TypeByName("TeamVoice.SpeerTab");
        if(lang==null||speer==null){MelonLogger.Warning("FREEDOM_ARROW_ZH_OPTIONS TeamVoice not loaded: settings tab stays English/Russian");return;}
        ruDict=AccessTools.Field(speer,"Ru")?.GetValue(null) as Dictionary<string,string>;
        ruOrig=ruDict==null?null:new Dictionary<string,string>(ruDict);
        drawn=AccessTools.Field(speer,"Drawn")?.GetValue(null) as Array;
        drawnOrig=drawn==null?null:drawn.Cast<object>().ToArray();
        backF=AccessTools.Field(speer,"_back");langF=AccessTools.Field(speer,"_lang");
        Patch(h,AccessTools.Method(lang,"T"),nameof(T),null,"TeamVoice rows, titles, topics and choices");
        if(ruDict!=null&&langF!=null)Patch(h,AccessTools.Method(speer,"Language"),nameof(Language),null,"FlatIncomeMod list through SpeerTab's dictionary");
        else MelonLogger.Warning("FREEDOM_ARROW_ZH_OPTIONS SpeerTab.Ru/_lang not found: FlatIncomeMod list stays English");
        if(drawn!=null)Patch(h,AccessTools.Method(speer,"FixDrawn"),nameof(FixDrawn),null,"FlatIncomeMod drawn hints");
        Patch(h,AccessTools.Method(AccessTools.TypeByName("TeamVoice.SpeerTab+Wrapped"),"Call"),null,nameof(Wrapped),"FlatIncomeMod button texts");
    }
    static void Patch(HarmonyLib.Harmony h,System.Reflection.MethodInfo m,string pre,string post,string what)
    {
        if(m==null){MelonLogger.Warning($"FREEDOM_ARROW_ZH_OPTIONS hook target not found: {what} stays English");return;}
        h.Patch(m,prefix:pre==null?null:new HarmonyMethod(typeof(ZhOptions),pre),postfix:post==null?null:new HarmonyMethod(typeof(ZhOptions),post));
        MelonLogger.Msg($"FREEDOM_ARROW_ZH_OPTIONS installed: {m.DeclaringType?.FullName}.{m.Name} ({(pre!=null?"prefix":"postfix")}): {what}");
    }
    static void Fail(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_ZH_OPTIONS: "+e.Message+" (Chinese off, tab in English/Russian)");}

    static bool T(string en,ref string __result)
    {
        if(broken)return true;
        try
        {
            if(en==null||!Zh()||!Table.TryGetValue(en,out var z))return true;
            if(!saidT){saidT=true;MelonLogger.Msg($"FREEDOM_ARROW_ZH_OPTIONS first Chinese text: '{en}' -> '{z}'");}
            __result=z;return false;
        }
        catch(Exception e){Fail(e);return true;}
    }

    static void Apply(string target)
    {
        if(target==applied)return;
        foreach(var kv in ruOrig)ruDict[kv.Key]=target=="zh"&&Table.TryGetValue(kv.Key,out var z)?z:kv.Value;
        if(drawn!=null)for(int i=0;i<drawn.Length;i++)
        {
            var (en,ru)=((string,string))drawnOrig[i];
            drawn.SetValue((en,target=="zh"&&Table.TryGetValue(en,out var z)?z:ru),i);
        }
        backF?.SetValue(null,null);langF.SetValue(null,null);   // SpeerTab re-applies its list and rebuilds its reverse map
        MelonLogger.Msg($"FREEDOM_ARROW_ZH_OPTIONS FlatIncomeMod list: {(target=="zh"?"Chinese":"Russian/English")} ({ruOrig.Count} texts)");
        applied=target;
    }
    static void Language(ref bool ru)
    {
        if(broken)return;
        try{bool z=Zh();Apply(z?"zh":"ru");if(z)ru=true;}
        catch(Exception e){Fail(e);}
    }
    static void FixDrawn(ref bool ru)
    {
        if(broken||ruDict==null)return;
        try{if(Zh()&&applied=="zh")ru=true;}
        catch(Exception e){Fail(e);}
    }
    static void Wrapped(ref string __result)
    {
        if(broken||__result==null)return;
        try{if(Zh()&&Table.TryGetValue(__result,out var z))__result=z;}
        catch(Exception e){Fail(e);}
    }

    // English text in the ActualArrow DLLs (TeamVoice.SettingsPage, MicTest, SpeerTab; FlatIncomeMod labels via SpeerTab.Ru) -> Simplified Chinese.
    // Also the Freedom Arrow rows (FireMissionHotkey).
    public static readonly Dictionary<string,string> Table=new()
    {
        ["Mods"]="模组",
        ["HUD"]="界面",
        ["Map & camera"]="地图与镜头",
        ["Warnings"]="警告",
        ["Voice"]="语音",
        ["Search"]="匹配",
        ["Avatars"]="头像",
        ["Aircraft"]="飞机",
        ["Reset"]="重置",
        ["Other"]="其他",
        ["On"]="开",
        ["Off"]="关",
        ["Voice chat (TeamVoice)"]="语音聊天（TeamVoice）",
        ["Voice chat"]="语音聊天",
        ["Push-to-talk voice chat. In battle only allies hear you, in a lobby everyone in it does. Everyone needs the TeamVoice mod. It is off in the main menu outside a lobby. Off — the mod does not listen to the microphone and sends nothing."]="按键说话的语音聊天。战斗中只有队友能听到你，大厅里大厅内所有人都能听到。所有人都需要安装 TeamVoice 模组。在主菜单（不在大厅时）不工作。关：模组不监听麦克风，也不发送任何内容。",
        ["Push-to-talk"]="按键说话",
        ["Hold this button to talk to your allies. Click the row, then press a key or a mouse button (side buttons and the middle button work). Esc cancels. A key does not trigger while you are typing in the chat."]="按住此键与队友通话。点击这一行，然后按下一个键或鼠标按键（侧键和中键都可以）。Esc 取消。在聊天框打字时按键不会触发。",
        ["Microphone"]="麦克风",
        ["Which microphone to use. «Windows default» is the one chosen in Windows (Settings → Sound → Input). «Through Steam» uses the microphone and noise suppression of Steam → Settings → Voice; for some people Steam gives silence — then pick the microphone here."]="使用哪个麦克风。「Windows 默认」是 Windows 中选定的麦克风（设置 → 声音 → 输入）。「通过 Steam」使用 Steam → 设置 → 语音 中的麦克风和降噪；有些玩家通过 Steam 只有静音，这时请在这里直接选择麦克风。",
        ["Microphone auto gain"]="麦克风自动增益",
        ["A quiet microphone is brought up to a normal level (up to ×6), a loud one does not crackle — your allies hear you evenly. For a microphone from Windows; «Through Steam» has Steam's own gain."]="音量小的麦克风会被提升到正常音量（最多 ×6），音量大的不会爆音，队友听到的音量更均匀。适用于 Windows 麦克风；「通过 Steam」使用 Steam 自带的增益。",
        ["Microphone test"]="麦克风测试",
        ["Click and talk for 3 seconds, then you hear yourself as your allies hear you: with the gain and the codec, at their 100% volume. No push-to-talk needed, works in the main menu too."]="点击后说话 3 秒，随后你会听到队友听到的你的声音：包含增益和编码，按他们 100% 的音量播放。不需要按键说话，在主菜单也能用。",
        ["Voice volume"]="语音音量",
        ["Volume of other players' voices. 100% is as they speak, more is louder. One player's volume is changed with the mouse wheel over his microphone in the Tab scoreboard."]="其他玩家语音的音量。100% 为原始音量，更高则更响。单个玩家的音量可在 Tab 计分板中把鼠标放在其麦克风图标上，用滚轮调整。",
        ["Show who is talking"]="显示正在说话的人",
        ["In battle the right of the screen shows who is talking: Steam avatar, name and a microphone icon pulsing with the voice. In a lobby a green frame lights up around the talking player's avatar instead."]="战斗中屏幕右侧显示正在说话的人：Steam 头像、名字，以及随声音跳动的麦克风图标。在大厅中则改为在说话玩家的头像周围亮起绿色边框。",
        ["Speaker list size"]="说话列表大小",
        ["Size of the speaker list rows on the right. 100% is normal."]="右侧说话列表每行的大小。100% 为正常大小。",
        ["Speaker list height"]="说话列表高度",
        ["Where the speaker list starts on the screen: 100% is the very top, 50% the middle."]="说话列表在屏幕上的起始高度：100% 为最顶部，50% 为中间。",
        ["Spectator listens to"]="观战时收听",
        ["Whose voice you hear as a spectator in battle. The same as the «Listen» list above the speaker list."]="作为观战者时你能听到谁的声音。与说话列表上方的「收听」列表相同。",
        ["Both teams"]="双方队伍",
        ["Alpha only"]="仅 Alpha 队",
        ["Bravo only"]="仅 Bravo 队",
        ["Nobody"]="不收听",
        ["Spectator talks to"]="观战时对谁说话",
        ["Who hears you as a spectator in battle (spectators always hear each other). The same as the «Talk» list."]="作为观战者时谁能听到你（观战者之间总能互相听到）。与「说话」列表相同。",
        ["Spectators only"]="仅观战者",
        ["Team Alpha"]="Alpha 队",
        ["Team Bravo"]="Bravo 队",
        ["Voice after the match"]="赛后语音",
        ["Once the match has ended, both teams hear each other on the results screen, to say «gg». While the results screen is open, at most 5 minutes. In the battle itself, always only your own team."]="比赛结束后，双方在结算界面可以互相听到，方便说一声「gg」。仅在结算界面打开期间，最多 5 分钟。战斗中始终只有本队能听到。",
        ["Hear yourself (test)"]="听到自己（测试）",
        ["Your own voice comes back to you as your allies hear it, to test the microphone and the speaker list without a second player. Turn it off after the test."]="你自己的声音会按队友听到的效果回放给你，无需第二位玩家即可测试麦克风和说话列表。测试后请关闭。",
        ["Matchmaking (ArrowQueue)"]="匹配（ArrowQueue）",
        ["Search format"]="匹配模式",
        ["Which format «Find a game» in the «Mod game» tab looks for, until you change it there."]="「模组游戏」页面中「寻找游戏」默认匹配的模式，直到你在那里更改。",
        ["Test (alone)"]="测试（单人）",
        ["Matchmaking sounds"]="匹配提示音",
        ["A sound for a group invite, «almost full» and when your lobby has filled up. With the game minimised: a soft chime and the taskbar button blinks."]="收到组队邀请、「快满了」以及你的大厅满员时播放提示音。游戏最小化时：轻柔提示音，任务栏按钮闪烁。",
        ["«Almost full»"]="「快满了」",
        ["In the hangar: a note and a sound when a mod lobby of your build is almost full (6 of 10, say)."]="在机库中：当与你版本相同的模组大厅快满时（例如 10 人中已有 6 人），显示提示并播放声音。",
        ["Own lobby open to the search"]="自建大厅开放匹配",
        ["«Create your own lobby»: the new lobby is in the mod search at once and players come to you. Off — the lobby is closed; the button in the lobby block opens it."]="「创建自己的大厅」：新大厅立即出现在模组匹配中，玩家会加入你。关：大厅为关闭状态，可用大厅栏中的按钮开放。",
        ["Battle HUD (HudQuick)"]="战斗界面（HudQuick）",
        ["HUD button in battle"]="战斗中的界面按钮",
        ["In battle, top right between the chat and the menu: the HUD button to move and hide panels, the compact score."]="战斗中右上角聊天与菜单之间的「界面」按钮：用于移动和隐藏面板、紧凑比分。",
        ["Economy bar"]="经济条",
        ["Right of the points, top left: what you spent (yellow), have on hand (blue), lost at the points cap (red) and what is still to come until the end of the match (grey). Off: the game's classic look; the button right of the bar does the same in battle."]="左上角点数右侧：已花费（黄色）、现有（蓝色）、因点数上限损失（红色）以及到比赛结束还将获得的（灰色）。关：游戏原版外观；战斗中经济条右侧的按钮作用相同。",
        ["Keep the cursor in the game"]="光标不离开游戏画面",
        ["While the game's window is in front the cursor does not slide onto a second monitor, so the camera scrolls at the screen edge. Alt+Tab frees it."]="游戏窗口在前台时，光标不会滑到第二台显示器上，因此在屏幕边缘可以正常移动镜头。Alt+Tab 释放光标。",
        ["Steam avatars: more"]="Steam 头像：更多",
        ["Steam avatars (SteamAvatars)"]="Steam 头像（SteamAvatars）",
        ["Steam avatars"]="Steam 头像",
        ["Steam profile avatars instead of the game's. Only you see them; other players need nothing."]="用 Steam 个人资料头像代替游戏头像。只有你能看到；其他玩家无需安装任何东西。",
        ["Not only in battle"]="不仅在战斗中",
        ["Also in the Tab table and after the battle, in the lobby, on the profile button, in friends and the profile. Off — only the battle's top panel."]="同样显示在 Tab 计分表、战后、大厅、个人资料按钮、好友和个人资料中。关：仅显示在战斗顶部面板。",
        ["Animated avatars"]="动态头像",
        ["An animated Steam avatar moves. Off — a still picture."]="动态 Steam 头像会动。关：静态图片。",
        ["Friend badge"]="好友标记",
        ["Steam friends get a small blue badge on the avatar."]="Steam 好友的头像上会有一个蓝色小标记。",
        ["Steam profile on click"]="点击打开 Steam 个人资料",
        ["How to open a player's profile in the Steam overlay: Ctrl + left click on the avatar, or a middle click."]="如何在 Steam 覆盖界面中打开玩家资料：在头像上 Ctrl + 左键，或按鼠标中键。",
        ["Ctrl + click"]="Ctrl + 点击",
        ["Middle click"]="中键点击",
        ["Show for"]="显示对象",
        ["Whose avatars become Steam ones: all players, only Steam friends and yours, or only yours."]="哪些人的头像换成 Steam 头像：所有玩家、仅 Steam 好友和你自己，或仅你自己。",
        ["Everyone"]="所有人",
        ["Friends and me"]="好友和我",
        ["Only me"]="仅我",
        ["Steam website fallback"]="Steam 网站备用来源",
        ["If the Steam client gives no avatar in 5 seconds, take it from the public steamcommunity.com profile (no keys)."]="如果 Steam 客户端 5 秒内没有提供头像，就从公开的 steamcommunity.com 个人资料获取（无需密钥）。",
        ["History tab after the battle"]="战后历史页面",
        ["Avatars in the History tab after the battle too. The game crashed there for some players, so it is off by default. Takes effect after a restart."]="战后的历史页面也显示头像。部分玩家在那里出现过游戏崩溃，因此默认关闭。重启游戏后生效。",
        ["Plane salvos (AirSalvo)"]="飞机齐射（AirSalvo）",
        ["Salvo choice"]="齐射选择",
        ["On the weapons of a selected plane a «by N» tag: a click picks how many rockets go at once."]="选中飞机的武器上显示「每次 N 发」标签：点击可选择一次发射多少枚火箭。",
        ["Helicopters too"]="直升机同样适用",
        ["The same tag on helicopters."]="直升机上也显示同样的标签。",
        ["Windows default"]="Windows 默认",
        ["Through Steam"]="通过 Steam",
        ["Press a key…"]="请按一个键…",
        ["Mouse 4"]="鼠标 4",
        ["Mouse 5"]="鼠标 5",
        ["Mouse 3"]="鼠标 3",
        ["TALK… "]="请说话… ",
        ["LISTEN…"]="回放中…",
        ["TEST"]="测试",
        ["NO SOUND — ANOTHER MICROPHONE?"]="没有声音——换一个麦克风？",
        ["SILENCE — ANOTHER MICROPHONE?"]="只有静音——换一个麦克风？",
        ["AGAIN"]="再试一次",
        ["Camera"]="镜头",
        ["Extra zoom-out height"]="额外镜头拉远高度",
        [" m"]=" 米",
        ["Aircraft / missile warnings"]="飞机 / 导弹警告",
        ["Enemy aircraft warning"]="敌机警告",
        ["Ballistic missile warning"]="弹道导弹警告",
        ["Ballistic missile alarm sound"]="弹道导弹警报声",
        ["Alarm sound volume"]="警报音量",
        ["Warning style"]="警告样式",
        ["Banner"]="横幅",
        ["Compact"]="紧凑",
        ["Compact warning position"]="紧凑警告位置",
        ["Under the menu icon"]="菜单图标下方",
        ["Left of the top right buttons"]="右上角按钮左侧",
        ["Warning visible for"]="警告显示时长",
        [" s"]=" 秒",
        ["Warning fade out"]="警告淡出时间",
        ["Note markers"]="地图笔记",
        ["Note lifetime"]="笔记持续时间",
        ["Marker sounds"]="标记音效",
        ["Share notes with team"]="与队友共享笔记",
        ["Unit icons"]="单位图标",
        ["Aircraft icon perspective"]="飞机图标透视",
        ["Aircraft icon: biggest at"]="飞机图标：最大时的高度",
        ["Aircraft icon: smallest at"]="飞机图标：最小时的高度",
        ["Aircraft icon: smallest size"]="飞机图标：最小尺寸",
        ["Aircraft icon: biggest size"]="飞机图标：最大尺寸",
        ["Show Steam avatars of"]="显示谁的 Steam 头像",
        ["All players"]="所有玩家",
        ["Steam friends and me"]="Steam 好友和我",
        ["Also in Tab, lobby and profile"]="Tab、大厅和个人资料中也显示",
        ["HUD layout"]="界面布局",
        ["Move HUD panels"]="移动界面面板",
        ["Reset all moved HUD panels"]="重置所有移动过的面板",
        ["Score panel"]="比分面板",
        ["Compact score panel"]="紧凑比分面板",
        ["Compact timer and phase panel"]="紧凑计时和阶段面板",
        ["Compact buttons"]="紧凑按钮",
        ["Compact score panel size"]="紧凑比分面板大小",
        ["Phase start and ending messages"]="阶段开始和结束提示",
        ["Show"]="显示",
        ["Hide"]="隐藏",
        ["Game version panel"]="游戏版本面板",
        ["All INTERFACE settings"]="本页所有界面设置",
        ["Click again to reset"]="再次点击以重置",
        ["Needs compact score panel"]="需要开启紧凑比分面板",
        ["Reset to defaults"]="恢复默认",
        ["Open editor"]="打开编辑器",
        ["How much higher than usual the battle camera can zoom out (above the game's 700 m)."]="战斗镜头可以比平时多拉远多少（在游戏原有 700 米之上）。",
        ["A warning on screen when an enemy aircraft is spotted."]="发现敌机时在屏幕上显示警告。",
        ["A warning when an enemy ballistic missile is in the air."]="敌方弹道导弹在空中时显示警告。",
        ["An alarm sound with the ballistic missile warning."]="弹道导弹警告时播放警报声。",
        ["How loud that alarm is."]="该警报的音量。",
        ["Banner: a big text in the middle of the screen; compact: a small sign by the top right buttons."]="横幅：屏幕中央的大字；紧凑：右上角按钮旁的小提示。",
        ["Where the compact warning goes: under the menu icon or left of the top right buttons."]="紧凑警告的位置：菜单图标下方，或右上角按钮左侧。",
        ["How many seconds a warning stays on screen."]="警告在屏幕上停留多少秒。",
        ["How many seconds a warning takes to fade out."]="警告淡出需要多少秒。",
        ["Map notes: a marker with a text for you and your team. Takes effect after a restart."]="地图笔记：给自己和队友看的带文字标记。重启游戏后生效。",
        ["How many seconds a note stays on the map."]="笔记在地图上停留多少秒。",
        ["A sound when a marker or a note is placed."]="放置标记或笔记时播放音效。",
        ["Allies with the mod see your notes."]="安装了该模组的队友能看到你的笔记。",
        ["Aircraft icons shrink when the plane is far from the camera and grow when it is near."]="飞机离镜头远时图标变小，近时变大。",
        ["At what camera height an aircraft icon is the biggest."]="镜头在什么高度时飞机图标最大。",
        ["At what camera height an aircraft icon is the smallest."]="镜头在什么高度时飞机图标最小。",
        ["The smallest size of an aircraft icon."]="飞机图标的最小尺寸。",
        ["The biggest size of an aircraft icon."]="飞机图标的最大尺寸。",
        ["Whose avatars become Steam ones: all players, Steam friends and yours, or only yours."]="哪些人的头像换成 Steam 头像：所有玩家、Steam 好友和你自己，或仅你自己。",
        ["Steam avatars not only in battle but in the Tab table, the lobby and the profile too."]="Steam 头像不仅在战斗中显示，也显示在 Tab 表、大厅和个人资料中。",
        ["An animated Steam avatar moves. Off: a still picture."]="动态 Steam 头像会动。关：静态图片。",
        ["The HUD editor: drag a panel with the mouse, right click puts it back."]="界面编辑器：用鼠标拖动面板，右键将其复位。",
        ["Put every moved HUD panel back where the game has it."]="把所有移动过的界面面板放回游戏默认位置。",
        ["A smaller score panel without the players' portraits."]="更小的比分面板，不显示玩家头像。",
        ["The timer and the phase as a small block in the corner."]="计时和阶段显示为角落里的小方块。",
        ["The top right buttons as a smaller square."]="右上角按钮缩成更小的方块。",
        ["The size of the compact score panel."]="紧凑比分面板的大小。",
        ["The phase start and «1 minute left» messages."]="阶段开始和「剩余 1 分钟」提示。",
        ["The game version line in the corner of the screen."]="屏幕角落的游戏版本文字。",
        ["Put all of Speer's settings on this tab back to their defaults (click again to confirm)."]="将本页 Speer 的所有设置恢复为默认值（再次点击确认）。",
        ["Click a setting to choose a value   -   (restart) = after restarting the game"]="点击设置项选择数值   -   （重启）= 重启游戏后生效",
        ["(restart)"]="（重启）",
        ["Play a match, then open the settings from the in-game menu - your HUD shows up here and you can move its panels."]="先进行一场比赛，然后从游戏内菜单打开设置——你的界面会显示在这里，可以移动其中的面板。",
        ["Open the settings during a match to see your HUD here."]="在比赛中打开设置，即可在这里看到你的界面。",
        ["Drag a panel to move it  -  right-click a panel to put it back"]="拖动面板即可移动  -  右键面板将其复位",
        ["Ranked search notice"]="排位搜索提示",
        ["A small notice above the menu tabs while somebody is searching for a ranked match. No sound."]="有人正在搜索排位赛时，在菜单标签上方显示小提示。无声音。",
        ["Camera follows units"]="镜头跟随单位",
        ["Zooming in with the mouse wheel over a unit makes the camera follow it (the game's own behaviour). Off: the wheel only zooms. Double-clicking a unit follows it either way."]="在单位上用滚轮拉近时，镜头会跟随该单位（游戏原版行为）。关：滚轮只缩放。无论开关，双击单位都会跟随。",
        ["Fire mission key changes ammo"]="火力任务键切换弹药",
        ["With the fire mission panel open, pressing the fire mission key again picks the next ammo type (the game's own behaviour). Off: the key only opens the panel; change the ammo with the panel's buttons."]="火力任务面板打开时，再次按下火力任务键会切换到下一种弹药（游戏原版行为）。关：该键只打开面板；请用面板上的按钮切换弹药。",
    };
}
