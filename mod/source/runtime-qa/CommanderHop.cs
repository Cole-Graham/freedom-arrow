// FA Commander, the LLM's team only: what the squad rules read of a squad and of the way between covers (AiSquad.cs, CommanderSquad.cs).
using System.Collections.Generic;
using System.Linq;
using System;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppNetworkCommon.Enums.Common;
using UnityEngine;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static float HopEnemy(Bot b, Vector3 p, float now) { float d = 9999f; foreach (var e in Known2(b)) if (now - e.T < 60f) d = Math.Min(d, Flat(e.At, p)); return d; }
    static int StressOf(int u)
    {
        try { return entByUid.TryGetValue(u, out var e) && e.IsAlive && NativeEcs.Compiled<StressComponent>() && e.Has<StressComponent>() ? NativeEcs.Field<StressComponent, byte>(e, "CurrentStressLevel") : 0; } catch { return 0; }
    }
    static CoverPath paths; static IntPtr pathsMap;
}
