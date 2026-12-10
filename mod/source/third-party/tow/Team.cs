// Whose a unit is: the local player's, an ally's, an enemy's (0.4.0: an ally's immobilised vehicle can be towed).
//
// The game (1.2.2, read; note tow_recon_allies.md): UnitComponent.Owner is an IPlayerInfo, and its only class is
// PlayerInfo (UID, NetID, _isBotSlot, TeamData.TeamSide). The local player is GameSession.CurrentPlayer. The game's own
// rule for «friendly» (TeamsRelationship.GetRelation 0x7243E0, used for the labels' colours): the same player — myself;
// the same TeamSide — friendly. A unit's owner can change in the middle of a battle (a leaver's units go to a
// team-mate: NetworkUnitComponent.OnChangeOwner 0x66ED30), so the owner is read from the unit each time it is asked.
// Two different questions are kept apart:
//   Team.Owned(e)  — it is my player's unit: whose button it is, who may allow or forbid towing it;
//   Mod.Local(e)   — my client moves it (no NetworkUnitRemoteComponent): who sets it in place for everybody.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using UnityEngine;
using Entity = Il2CppDefaultEcs.Entity;
using GameController = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController;
using PlayerInfo = Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo;
using TeamSide = Il2CppNetworkCommon.Enums.TeamSide;

namespace Tow
{
    internal enum Side { Unknown, Mine, Ally, Enemy }

    static class Team
    {
        static readonly Dictionary<IntPtr, (TeamSide team, bool bot)> _owners = new Dictionary<IntPtr, (TeamSide, bool)>();
        static IntPtr _me; static int _meFrame = -1; static bool _failed;

        internal static void Reset() { _owners.Clear(); _me = IntPtr.Zero; _meFrame = -1; _failed = false; }

        // the local player (a pointer, only compared); zero when it cannot be had
        internal static IntPtr Me()
        {
            int frame = Time.frameCount;
            if (frame == _meFrame) return _me;
            _meFrame = frame; _me = IntPtr.Zero;
            if (_failed) return _me;
            try
            {
                if (!GameController.IsInstanceAlive) return _me;
                var me = GameController.Instance?.GameSession?.CurrentPlayer;
                _me = me == null ? IntPtr.Zero : me.Pointer;
            }
            catch (Exception e) { _failed = true; Mod.Error("the local player (allies cannot be towed in this battle)", e); }
            return _me;
        }

        static bool Info(IntPtr owner, out TeamSide team, out bool bot)
        {
            team = default; bot = false;
            if (owner == IntPtr.Zero) return false;
            if (_owners.TryGetValue(owner, out var c)) { team = c.team; bot = c.bot; return true; }
            try
            {
                // the only class behind IPlayerInfo; anything else is left alone
                if (Marshal.ReadIntPtr(owner) != Il2CppClassPointerStore<PlayerInfo>.NativeClassPtr) return false;
                var pi = new PlayerInfo(owner);
                var td = pi.TeamData;
                if (td == null) return false;
                team = td.TeamSide;
                bot = pi._isBotSlot && pi._NetID_k__BackingField == 0;         // PlayerInfo.get_IsBot 0x3006D0
                _owners[owner] = (team, bot);
                return true;
            }
            catch (Exception e) { Mod.Error("a player's team", e); return false; }
        }

        // my player's unit. When the local player cannot be had: «my client moves it», as before 0.4.0
        internal static bool Owned(Entity e)
        {
            IntPtr me = Me();
            if (me == IntPtr.Zero) return Mod.Local(e);
            return Raw.Owner(e) == me;
        }

        internal static Side SideOf(Entity e)
        {
            IntPtr me = Me(), o = Raw.Owner(e);
            if (o == IntPtr.Zero) return Side.Unknown;
            if (me == IntPtr.Zero) return Mod.Local(e) ? Side.Mine : Side.Unknown;
            if (o == me) return Side.Mine;
            if (!Info(o, out var t, out _) || !Info(me, out var mt, out _)) return Side.Unknown;
            if (mt == TeamSide.Spectators) return Side.Unknown;                // a spectator tows nothing
            return t == mt ? Side.Ally : Side.Enemy;
        }

        // the unit's owner is a bot (it cannot allow or forbid anything)
        internal static bool Bot(Entity e) => Info(Raw.Owner(e), out _, out bool bot) && bot;

        internal static bool SameTeam(Entity x, Entity y)
        {
            IntPtr a = Raw.Owner(x), b = Raw.Owner(y);
            if (a == IntPtr.Zero || b == IntPtr.Zero) return false;
            return a == b || (Info(a, out var ta, out _) && Info(b, out var tb, out _) && ta == tb);
        }
    }
}
