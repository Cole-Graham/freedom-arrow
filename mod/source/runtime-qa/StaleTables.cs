using System.Reflection;
using MelonLoader;
namespace FreedomArrow;

// Osama 29 Dec 2026 ("this is a BIG issue"), Virgil V378: in one session the bots of both teams stopped seeing and firing in the second match and stayed blind until the game was started anew.
// The cause is not known. World numbers, entity numbers and the uids of the bots' units (from 1000000) come back from battle to battle, so a table of ours that is keyed by one of
// them and never emptied can give a unit of this battle what was stored for another unit of an earlier one.
// These tables had no reset. They are emptied when a battle's scene loads, before the first unit exists, and one line says how many entries each one still held.
// Not here: tables by unit type, weapon or ammunition (they are the same in every battle) and tables that are emptied elsewhere. work/v365/statics3.py lists new ones.
static class StaleTables
{
    static readonly (Type type,string field)[] list=
    {
        // sight and fire
        (typeof(SpottingCap),"observerCaps"),(typeof(SpottingCap),"airTargets"),(typeof(SpottingCap),"spotNext"),
        (typeof(HeliRange),"fogUnits"),(typeof(HeliRange),"heliTargets"),(typeof(HeliRange),"radarUnits"),
        (typeof(TargetSearchGuard),"bad"),(typeof(MissileHitChance),"missiles"),(typeof(AaTargetKinds),"ballistic"),
        (typeof(NlosTrait),"laserLock"),(typeof(NlosTrait),"spotOnly"),(typeof(NlosTrait),"heldLogged"),(typeof(NlosTrait),"traces"),
        (typeof(FreedomArrow.Conquest.Prototype),"lastShot"),
        // orders and memory of the bots
        (typeof(Commander),"contacts"),(typeof(Commander),"depotGo"),(typeof(Commander),"depotPlain"),(typeof(Commander),"lastFuel"),(typeof(Commander),"lastRide"),(typeof(Commander),"strays"),
        (typeof(Commander),"mortared"),(typeof(Commander),"looked"),(typeof(Commander),"exposed"),(typeof(Commander),"lastOrder"),(typeof(Commander),"droveOn"),(typeof(Commander),"stood"),
        (typeof(Commander),"huntAt"),(typeof(Commander),"huntSeen"),(typeof(Commander),"firedAt"),
        // counts and sounds
        (typeof(PlaneSale),"PaidTo"),(typeof(InfantryGuard),"seen"),(typeof(AlertSounds),"seen"),(typeof(SpectatorStats),"serverDestr")
    };
    static readonly List<(string name,object table,PropertyInfo count,MethodInfo clear)> tables=new();
    static readonly HashSet<string> failed=new();static int battles;
    public static void Install()
    {
        var missing=new List<string>();
        foreach(var (type,field) in list.Append((HarmonyLib.AccessTools.TypeByName("Tow.Bots"),"Towers")))   // the towing mod is a DLL of its own
        {
            string name=(type?.Name??"Tow.Bots")+"."+field;
            try
            {
                var t=type?.GetField(field,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)?.GetValue(null);
                var count=t?.GetType().GetProperty("Count");var clear=t?.GetType().GetMethod("Clear",Type.EmptyTypes);
                if(count==null||clear==null)missing.Add(name);else tables.Add((name,t,count,clear));
            }
            catch(Exception e){missing.Add(name+" ("+(e.InnerException??e).Message+")");}
        }
        MelonLogger.Msg($"FREEDOM_ARROW_STALE_TABLES installed: {tables.Count} tables are emptied at the start of a battle; no hook");
        if(missing.Count>0)MelonLogger.Error("FREEDOM_ARROW_STALE_TABLES_FAILED: not found, stay as they are: "+string.Join(", ",missing));
    }
    // Runtime.OnSceneWasLoaded, battle scenes only
    public static void BattleStarts(string scene)
    {
        var held=new List<string>();battles++;
        foreach(var (name,table,count,clear) in tables)
        {
            if(failed.Contains(name))continue;
            try{int n=(int)count.GetValue(table);if(n==0)continue;clear.Invoke(table,null);held.Add(name+"="+n);}
            catch(Exception e){failed.Add(name);MelonLogger.Error($"FREEDOM_ARROW_STALE_TABLES_FAILED: {name} is not emptied any more in this session. "+(e.InnerException??e));}
        }
        MelonLogger.Msg($"FREEDOM_ARROW_STALE_TABLES battle scene {battles} of the session ({scene}): "+(held.Count==0?"nothing left from before":$"emptied {held.Count} tables that still held entries: "+string.Join(", ",held)));
    }
}
