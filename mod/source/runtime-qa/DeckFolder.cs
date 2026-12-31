using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Decks;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using MelonLoader;
namespace FreedomArrow;
// 0.9.0-dev.3 (Osama, 14 November 2026: "make sure that we don't touch vanilla folder, automatically").
// The game keeps decks as .dek files in <persistentDataPath>/Decks. At start, DeckService.Initialize (RVA 0x6E8F90) loads
// every file, runs TryFixDeck against the loaded tables and saves each deck it fixed (GetDataModel, 0x6ECDB0). With our
// tables loaded, that rewrote vanilla decks for good. The ctor (0x6EE010) sets DecksFolderPath (+0x10) =
// persistentDataPath + separator + "Decks" and _deckTrashPath (+0x48) = DecksFolderPath + a fixed suffix; every load,
// save, rename and delete reads those two fields. Before Initialize, both point into Decks/FreedomArrow. The deck list
// (GetDeckFileNames, 0x6E81A0) reads only the top folder, so vanilla never loads mod decks. On first run the vanilla
// decks are copied in; the mod then edits only the copies. Steam Cloud already syncs Decks subfolders.
static class DeckFolder
{
    public const string Sub="FreedomArrow";
    const string Marker="freedom-arrow-import.txt";
    public static string Folder {get;private set;}   // Decks/FreedomArrow, once the game has read the decks
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(DeckService),nameof(DeckService.Initialize)),prefix:new HarmonyMethod(typeof(DeckFolder),nameof(Before)){priority=Priority.First});
        // Osama 28 Nov 2026 16:0x "every time I put a new build I feel like my deck is losing units": InitAllDeckDataModels runs TryFixDeck on every
        // deck at start and SAVES each deck it fixed, so a unit the running build hides, moves to another spec or does not have yet is cut from the
        // file for good. While the decks load, the fix stays in memory only (the deck plays as this build allows) and the file keeps every unit,
        // so they come back in a build that has them. Saves the player makes later are not touched.
        h.Patch(AccessTools.Method(typeof(DeckService),nameof(DeckService.InitAllDeckDataModels)),prefix:new HarmonyMethod(typeof(DeckFolder),nameof(LoadStart)),finalizer:new HarmonyMethod(typeof(DeckFolder),nameof(LoadEnd)));
        h.Patch(AccessTools.Method(typeof(DeckService),nameof(DeckService.SaveDeck)),prefix:new HarmonyMethod(typeof(DeckFolder),nameof(NoSaveWhileLoading)));
        MelonLogger.Msg("FREEDOM_ARROW_DECK_FOLDER: hook installed; mod decks live in Decks/"+Sub);
    }
    static bool loading;static int kept;
    static void LoadStart(){loading=true;kept=0;}
    static Exception LoadEnd(Exception __exception)
    {
        loading=false;
        if(kept>0)MelonLogger.Msg($"FREEDOM_ARROW_DECK_FOLDER: {kept} deck(s) needed changes for this build; changed in memory only, the files keep every unit");
        return __exception;
    }
    static bool NoSaveWhileLoading(DeckDataModel deckModel,ref bool __result)
    {
        if(!loading)return true;
        kept++;__result=true;
        try{MelonLogger.Msg($"FREEDOM_ARROW_DECK_FOLDER: deck '{deckModel?.Name}' not re-saved at load (units this build lacks stay in the file)");}catch{}
        return false;
    }
    // A copy of every mod deck before the game loads them, in Decks/FreedomArrow/backup/<UTC time>, only when a deck changed since the last copy.
    // Lateralus 31 Dec 2026 15:47 ("Yes"): Steam Cloud takes every *.dek under Decks, with subfolders, and at most 1,000 files per account; the copies
    // filled that up. A copy is now "name.dek.bak" (to put one back: copy it to Decks/FreedomArrow without .bak). Older copies are renamed.
    const string CopyEnd=".bak";
    static void RenameOldCopies(string root)
    {
        if(!Directory.Exists(root))return;
        int done=0,failed=0;string error=null;
        foreach(var f in Directory.GetFiles(root,"*.dek",SearchOption.AllDirectories))
        {
            if(!f.EndsWith(".dek",StringComparison.OrdinalIgnoreCase))continue;
            try{File.Move(f,f+CopyEnd,true);done++;}catch(Exception e){failed++;error??=e.Message;}
        }
        if(done+failed>0)MelonLogger.Msg($"FREEDOM_ARROW_DECK_FOLDER: {done} older deck copies renamed to .dek{CopyEnd}, so Steam Cloud no longer counts them"+(failed>0?$"; {failed} not renamed: {error}":""));
    }
    // Lateralus 31 Dec 2026 15:50: "we don't want backups saved forever, limit it to like 5 sets". Newest by the UTC time in the folder's name: Steam gives
    // the folders new dates at an account change, and can leave them empty (an empty one is no set). Only our own copies in our own folders are deleted.
    const int KeepSets=5;
    static void DropOldSets(string root)
    {
        if(!Directory.Exists(root))return;
        int kept=0,dropped=0;string error=null;
        foreach(var d in Directory.GetDirectories(root).Where(d=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(d),@"^\d{8}-\d{6}$")).OrderByDescending(d=>Path.GetFileName(d),StringComparer.Ordinal))
        {
            try
            {
                var copies=Directory.GetFiles(d).Where(f=>f.EndsWith(".dek"+CopyEnd,StringComparison.OrdinalIgnoreCase)||f.EndsWith(".dek",StringComparison.OrdinalIgnoreCase)).ToArray();
                if(copies.Length>0&&kept<KeepSets){kept++;continue;}
                foreach(var f in copies)File.Delete(f);
                bool empty=Directory.GetFileSystemEntries(d).Length==0;   // a file the player put there stays
                if(empty)Directory.Delete(d);
                if(empty||copies.Length>0)dropped++;
            }
            catch(Exception e){error??=e.Message;}
        }
        if(dropped>0||error!=null)MelonLogger.Msg($"FREEDOM_ARROW_DECK_FOLDER: {dropped} old backup sets deleted, the newest {kept} kept"+(error!=null?"; "+error:""));
    }
    static void Snapshot(string mod)
    {
        try
        {
            RenameOldCopies(Path.Combine(mod,"backup"));
            var files=Directory.GetFiles(mod,"*.dek",SearchOption.TopDirectoryOnly).OrderBy(f=>f,StringComparer.Ordinal).ToArray();
            if(files.Length==0)return;
            string sig=string.Join("|",files.Select(f=>Path.GetFileName(f)+":"+new FileInfo(f).Length+":"+File.GetLastWriteTimeUtc(f).Ticks));
            string root=Path.Combine(mod,"backup"),last=Path.Combine(root,"last.txt");
            Directory.CreateDirectory(root);
            if(File.Exists(last)&&File.ReadAllText(last)==sig)return;
            string to=Path.Combine(root,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(to);
            foreach(var f in files)File.Copy(f,Path.Combine(to,Path.GetFileName(f)+CopyEnd),true);
            File.WriteAllText(last,sig);
            MelonLogger.Msg($"FREEDOM_ARROW_DECK_FOLDER: {files.Length} deck(s) backed up to {to}");
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_DECK_FOLDER backup: "+e.Message);}
    }
    static void Before(DeckService __instance)
    {
        BotDecks.Service=__instance;
        string vanilla=__instance.DecksFolderPath,trash=__instance._deckTrashPath;
        if(string.IsNullOrEmpty(vanilla)||Path.GetFileName(vanilla.TrimEnd('/','\\'))==Sub)return;
        string mod=Path.Combine(vanilla,Sub);
        // Paths first: if anything below fails, the game still never reads or writes the vanilla folder.
        __instance.DecksFolderPath=mod;Folder=mod;
        __instance._deckTrashPath=trash!=null&&trash.StartsWith(vanilla,StringComparison.Ordinal)?mod+trash.Substring(vanilla.Length):Path.Combine(mod,"deleted");
        try
        {
            Directory.CreateDirectory(mod);
            int copied=0;
            if(!File.Exists(Path.Combine(mod,Marker))&&Directory.Exists(vanilla))
            {
                foreach(var f in Directory.GetFiles(vanilla,"*.dek",SearchOption.TopDirectoryOnly))
                {
                    var to=Path.Combine(mod,Path.GetFileName(f));
                    if(File.Exists(to))continue;
                    File.Copy(f,to);copied++;
                }
                File.WriteAllText(Path.Combine(mod,Marker),$"Freedom Arrow copied {copied} vanilla decks here on {DateTime.UtcNow:O}. Delete this file to copy missing vanilla decks again.\n");
            }
            Snapshot(mod);
            try{DropOldSets(Path.Combine(mod,"backup"));}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_DECK_FOLDER old backups: "+e.Message);}
            int have=Directory.GetFiles(mod,"*.dek",SearchOption.TopDirectoryOnly).Length;
            MelonLogger.Msg($"FREEDOM_ARROW_DECK_FOLDER: decks={mod}; trash={__instance._deckTrashPath}; imported={copied}; mod_decks={have}; vanilla folder not used");
            DiagnosticLog.Write("deck_folder",new{mod,trash=__instance._deckTrashPath,imported=copied,mod_decks=have});
        }
        catch(Exception e)
        {
            MelonLogger.Error("FREEDOM_ARROW_DECK_FOLDER_IMPORT_FAILED: mod decks still use Decks/"+Sub+"; vanilla decks not copied. "+e.Message);
            DiagnosticLog.Write("deck_folder_failed",new{mod,error=e.ToString()});
        }
    }
}
