// FA (Osama 28 Dec 2026, 15:09: "let deepseek tow units that are imobilized back to fobs to repair, the red engine units"): the way in for a bot's tank. The FA Commander (mod/source/runtime-qa/CommanderTow.cs) calls these by
// reflection on the PC that runs the bots; nothing here does anything until it does, and towing by players is as it was. Tower and towed must both be units of bots of one side, and this client must move both.
// Nothing about such a pair is told over the units or heard on this PC: they are the enemy's for the player who sits here. The mark, the pull, the speed and the end of the pair are the same as for a player's.
using System;
using System.Collections.Generic;
using Entity = Il2CppDefaultEcs.Entity;

namespace Tow
{
    public static class Bots
    {
        internal static readonly HashSet<Entity> Towers = new HashSet<Entity>();
        internal static bool Tower(Entity e) => Towers.Count > 0 && Towers.Contains(e) && Team.Bot(e);
        internal static bool Pair(Entity tower, Entity towed) => Mod.Local(tower) && Mod.Local(towed) && Team.Bot(tower) && Team.Bot(towed) && Team.SameTeam(tower, towed);

        // is towing on, and are the game's layouts readable
        public static bool Ready() { try { return Mod.Set.Enabled && Mod.Ready(); } catch { return false; } }
        // the mobility crit of a unit: 0 none, 1 yellow, 2 red (it cannot move), -1 not a ground vehicle
        public static int Mobility(Entity e) => Mod.Alive(e) ? Mod.LevelOf(e) : -1;
        // null: this tank may tow that vehicle; else why not
        public static string WhyNot(Entity tower, Entity towed)
        {
            if (!Pair(tower, towed)) return "not two units of bots of one side that this PC moves";
            bool had = !Towers.Add(tower); string why = Mod.WhyNot(tower, towed); if (!had) Towers.Remove(tower);
            return why == "" ? "no ground vehicle" : why;
        }
        // the tank drives to the vehicle and hitches it. null: it is on its way
        public static string Start(Entity tower, Entity towed)
        {
            string why = WhyNot(tower, towed); if (why != null) return why; if (Mod.LevelOf(towed) != Mod.Red) return "it can move";
            Towers.Add(tower); Mod.StartTow(tower, towed, UnityEngine.Time.time); if (State(tower) != 0) return null;
            Towers.Remove(tower); return "it cannot get there";
        }
        // 0 nothing (over, or given up), 1 on its way to it, 2 hitching, 3 pulling
        public static int State(Entity tower) => Mod.StateOf(tower);
        // lets go, or gives the approach up
        public static void Stop(Entity tower) { Mod.StopTow(tower); Towers.Remove(tower); }
    }
}
