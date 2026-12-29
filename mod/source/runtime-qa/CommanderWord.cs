// FA Commander: a rule the general has set aside, for one unit or one bot (AiWord.cs has the list and why). A rule of the staff asks here where it is about to act; the answer false is the usual one and costs nothing. No hook.
// Counters: his_rule_off and his_rule_off_<rule> each time he sets one aside, rule_off_<rule> each time it did not act because of that
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static List<string> KindsOf(Bot b, int u)
    {
        var l = new List<string>(); if (!b.Units.TryGetValue(u, out var r)) return l; if (b.Scouts.ContainsKey(u) || r == Role.Recon) l.Add("recon");
        switch (r)
        {
            case Role.Armor: l.Add("tank"); break; case Role.Ifv: l.Add("ifv"); break; case Role.Transport: l.Add("transport"); break; case Role.Supply: l.Add("supply"); break; case Role.Arty: l.Add("artillery"); break; case Role.Inf: l.Add("infantry"); break; case Role.Heli: l.Add("helicopter"); break;
            case Role.AT: l.Add("anti_tank"); if (b.Infantry.Contains(u)) l.Add("infantry"); break; case Role.AA: l.Add(b.LrSam.Contains(u) ? "sam" : "aa"); break;
            case Role.Air: l.Add("plane"); l.Add(b.SeadPlanes.Contains(u) ? "sead_plane" : b.StrikePlanes.Contains(u) || b.GunPlanes.Contains(u) ? "strike_plane" : "fighter"); break;
        }
        return l;
    }
    // would: what the rule was about to do, null: not told (it is asked before that is known)
    static bool Aside(string rule, Bot b, int u, string would)
    {
        if (llm == null || !llm.Words.Any || b.Side != llmSide || !b.Units.TryGetValue(u, out var r)) return false; float age = Time.unscaledTime - b.BattleAt; var kinds = KindsOf(b, u); int part = BotForces.Kinds.Contains(r) || r == Role.Transport ? b.Army.Of(u) : -1;
        if (!llm.Words.Off(rule, b.Uid, part, kinds, age)) return false; if (would != null) S(b, "rule_off_" + rule); return llm.Words.Would(rule, part >= 0 ? b.Army.G[part].Id : $"{(kinds.Count > 0 ? kinds[^1] : "unit")} of bot {b.Uid}", would, age);
    }
    static bool AsideBot(string rule, Bot b, string would)
    {
        if (llm == null || !llm.Words.Any || b.Side != llmSide) return false; float age = Time.unscaledTime - b.BattleAt; if (!llm.Words.OffBot(rule, b.Uid, age)) return false; if (would != null) S(b, "rule_off_" + rule); return llm.Words.Would(rule, "bot " + b.Uid, would, age);
    }
}
