// FA Commander: the general sets a rule of the staff aside. Osama 29 Dec 2026, 00:03, 00:13 and 00:16: "the commander and fixed rules are the default but if deepseek says something, his words are treated like a command", "hard rules are there to
// guide him but he should be able to override when he needs to", "deepseek shouldn't try to micro everything, he should still let the commander do a bulk of the micro" (Virgil, V290 and V291).
//   "rules": [{"group": "9A" | "bot": 9 | "kind": "plane" (with "bot": that bot's only) | nothing: the whole team, "off": ["fall_back"], "for": 120, "on": ["repair"]}]
// Off for 120 s when he names no time, 600 at most, then the default holds again. "on" gives a rule back before that, "on": ["all"] every one. While it is off it does not act on those units, and he is told what it would have done (events, one line in 45 s
// for a rule and a group). Behind his_word_rules. The server switches the same rules without a word of his: "tune": {"rule_<name>": 0} (Osama 00:16: "I do want to be able to tune it more server side"; Virgil, V292); that is counted, not told to him. No game type: "ai-sim ... jobs-test" checks it. A new rule of the staff gets a line in All and asks Off or Commander.Aside where it acts
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
namespace FreedomArrow;

internal sealed class WordRules
{
    // Of: whom it can be named for. g: a group, a bot, the team or a kind on the ground; k: a kind (or a bot, or the team); t: a bot or the team
    internal static readonly (string name, string of, string what, string file)[] All =
    {
        ("fall_back", "g", "a beaten wave goes back", "AiOps"), ("alone", "g", "the last unit of a wave goes back, and none sets out alone", "AiOps"), ("gather", "g", "a group gathers until it is strong enough", "AiOps"),
        ("wait_squads", "g", "tanks wait for their squads, and fire from range while those go in", "AiOps, CommanderGround"), ("wait_group", "g", "two groups for one zone wait for each other", "AiOps"), ("wait_shells", "g", "an attack waits for shells that are on their way", "AiOps"), ("stand_off", "g", "a wave stops at firing range before it goes in", "AiOps"),
        ("leave_guard", "g", "squads stay on a middle zone when the group goes on", "AiOps"), ("small_guard", "g", "a group on a quiet zone leaves only a small guard, the others join the other group of the bot", "CommanderGuard"), ("hold_stays", "g", "squads on foot hold a zone of ours to the end", "AiOps"), ("small_group", "g", "a small group B, C or D joins A", "AiGeneral"), ("not_free", "t", "units on watch, in a fight or in repair do not join a new group, and A keeps three", "CommanderForces, AiForces"),
        ("guard_job", "g", "infantry that holds a middle zone gets no other job", "AiGeneral"), ("guard_refused", "g", "a group stays on its zone when the guard for it is refused", "AiGeneral"), ("no_answer", "g", "a group decides for itself after 45 s without an answer", "AiGeneral"), ("fires_3", "t", "three zones for shells in an answer", "AiGeneral"),
        ("repair", "gk", "smoke and back to repair at low health", "Commander.Retreats"), ("tow", "gk", "a free tank tows a vehicle with a red engine to the supply", "CommanderTow"), ("rearm", "gk", "back for ammunition when it is nearly out", "Commander.Retreats"), ("back_off", "g", "a vehicle under deadly fire backs into cover", "CommanderSave"), ("cappers", "g", "single units leave the group for empty zones on our side", "Commander.Cappers, CommanderCaps"),
        ("watch_posts", "g", "anti-tank teams and scouts go on watch in houses", "CommanderWatch"), ("stay_behind", "g", "squads on foot too far from the zone stay in a house", "CommanderGround"), ("fetch", "g", "rides go back for squads left behind", "CommanderForces"), ("creep", "g", "squads go ahead of a group that gathers, and idle ones push up", "CommanderGround, CommanderScout"), ("press", "g", "squads go on into the houses behind the zone", "CommanderPress"), ("dismount", "g", "squads get out as soon as an enemy is near the way", "CommanderGround"),
        ("lane", "g", "new and repaired tanks join the group in their lane", "CommanderLanes"), ("sell_rides", "t", "rides without a squad are sold", "CommanderForces"),
        ("aa_escort", "k", "short-range AA follows the groups", "CommanderScout"), ("aa_hunt", "k", "short-range AA goes for helicopters", "CommanderScout"), ("air_alert", "k", "AA on the road stops and sets up when a plane comes", "CommanderAirAlert"), ("aa_place", "k", "long-range SAMs and parked AA are moved to a place behind the army", "Commander.Orders"),
        ("scout_lead", "k", "scouts drive ahead of the groups", "CommanderScout"), ("aa_heli", "k", "a helicopter with air-to-air missiles stays with the strongest group, away from the enemy", "CommanderScout"), ("heli_post", "k", "attack helicopters stay behind the zone we defend", "Commander.Air"), ("gun_place", "k", "artillery drives to its places", "Commander.Artillery"), ("staff_shells", "t", "guns and mortars fire without an order", "CommanderForces.Fires"), ("mortar_smoke", "t", "mortars lay smoke on anti-tank teams and for vehicles that go back", "CommanderSmoke"), ("push_wall", "k", "a mortar may lay its smoke before an attack as a wall over the known enemy positions, not as one cloud", "CommanderAdvance"), ("supply_run", "k", "trucks bring supply to the dump", "Commander.SupplyRun"),
        ("plane_hit_home", "k", "a plane goes home at the first hit", "CommanderBomb, Commander"), ("plane_empty_home", "k", "a plane goes home without its missiles or bombs", "CommanderBomb, CommanderPlanes"), ("plane_idle_home", "k", "a plane without a target goes home and is paid back", "CommanderPlanes"), ("plane_aimed_home", "k", "a plane goes home when a SAM aims at it", "CommanderPlanes"), ("fight_over_home", "k", "a fighter goes home 8 s after its fight", "CommanderPlanes"),
        ("fighter_line", "k", "a fighter keeps its post and its line", "CommanderPlanes"), ("sam_keep", "k", "fighters and SEAD planes stay away from known long-range SAMs", "CommanderPlanes"), ("strike_sam", "t", "no strike near a known long-range SAM", "CommanderPlanes"), ("sead_escort", "k", "a strike plane waits for a SEAD plane, else it goes home", "CommanderPlanes"), ("heli_hunt", "k", "a fighter hunts helicopters in the opening", "CommanderFight"), ("plane_height", "k", "planes fly low and climb only to fire", "CommanderPlanes"),
        ("tank_share", "t", "the staff buys tanks up to a share of the army", "AiBuy"), ("squad_share", "t", "the staff buys two squads for a tank", "AiBuy"), ("direct_share", "t", "no more support while the fighting units are too few", "AiBuy"), ("staff_buys", "t", "the staff buys with the money he leaves", "AiBuy"),
    };
    // not in the list, because nobody can set them aside: a plane without fuel goes home (the game does it too, else it falls), the guard against flying into the ground, a squad aboard goes where its ride goes, the reach and the ammunition of a weapon
    internal static readonly string[] Kinds = { "tank", "ifv", "infantry", "anti_tank", "transport", "recon", "supply", "artillery", "aa", "sam", "helicopter", "plane", "fighter", "strike_plane", "sead_plane" };
    internal const float Usual = 120f, Most = 600f, TellEvery = 45f;
    sealed class Entry { public string Rule = "", Kind = "", Whom = ""; public int Bot = -1, Part = -1; public float Until; }
    readonly List<Entry> off = new(); readonly Dictionary<string, float> told = new(); internal readonly List<string> Said = new(); internal readonly Dictionary<string, int> Given = new();   // Given: how often he set each rule aside, for the counters (his_rule_off_<rule>)
    internal bool On, Server; internal bool Any => Server || On && off.Count > 0;   // Server: the server has switched a rule off
    internal void Look() => Server = Tune.Rules.Values.Any(n => n.Value < 0.5f || n.Bots.Count > 0); static bool ByServer(string rule, int bot) => Tune.Rules[rule].For(bot) < 0.5f;

    static string Text(JsonElement o, string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString().Trim() : "";
    static List<string> Names(JsonElement o, string k) => !o.TryGetProperty(k, out var v) ? new() : v.ValueKind == JsonValueKind.String ? new() { v.GetString().Trim().ToLowerInvariant() } : v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString().Trim().ToLowerInvariant()).Take(60).ToList() : new();
    internal void Read(JsonElement r, float age, ICollection<int> bots)
    {
        if (!On) { off.Clear(); return; } if (!r.TryGetProperty("rules", out var l) || l.ValueKind != JsonValueKind.Array) return;
        foreach (var q in l.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).Take(40))
        {
            string group = Text(q, "group").ToUpperInvariant(), kind = Text(q, "kind").ToLowerInvariant(); int bot = q.TryGetProperty("bot", out var bv) && bv.ValueKind == JsonValueKind.Number && bv.TryGetInt32(out int n) ? n : -1, part = -1;
            if (group != "" && !DirectBox.Group(group, out bot, out part) || bot >= 0 && !bots.Contains(bot)) { Said.Add($"rules: there is no {(group != "" ? "group " + Short(group) : "bot " + bot)}"); continue; }
            if (kind != "" && !Kinds.Contains(kind)) { Said.Add($"rules: there is no kind \"{Short(kind)}\""); continue; }
            string whom = group != "" ? group + (kind != "" ? " " + kind : "") : bot >= 0 ? $"bot {bot}{(kind != "" ? " " + kind : "")}" : kind != "" ? kind : "the team";
            foreach (string name in Names(q, "on")) { int had = off.RemoveAll(e => e.Whom == whom && (name == "all" || e.Rule == name)); if (had > 0) Said.Add($"{(name == "all" ? "every rule" : name)} holds again for {whom}"); }
            float time = q.TryGetProperty("for", out var f) && f.ValueKind == JsonValueKind.Number && f.TryGetDouble(out double d) && double.IsFinite(d) ? (float)Math.Clamp(d, 1.0, Most) : Usual;
            foreach (string name in Names(q, "off"))
            {
                if (!All.Any(x => x.name == name)) { Said.Add($"rules: there is no rule \"{Short(name)}\""); continue; }
                var e = off.FirstOrDefault(e => e.Rule == name && e.Whom == whom); if (e == null) { off.Add(e = new Entry { Rule = name, Kind = kind, Whom = whom, Bot = bot, Part = part }); Given[name] = Given.GetValueOrDefault(name) + 1; } e.Until = age + time;
            }
        }
    }
    static string Short(string s) => s.Length > 40 ? s[..40] : s;
    internal void Tick(float age) { foreach (var e in off.Where(e => age >= e.Until).ToList()) { off.Remove(e); Said.Add($"{e.Rule} holds again for {e.Whom}: its time is over"); } }
    // is this rule off for a unit or a group: its bot, the group it is in (-1: in none, a plane or a truck), what it is (null: a whole group is asked for, a word for one kind does not count then)
    internal bool Off(string rule, int bot, int part, ICollection<string> kinds, float age) => Any && (Server && ByServer(rule, bot) || On && off.Any(e => e.Rule == rule && age < e.Until && (e.Bot < 0 || e.Bot == bot) && (e.Part < 0 || e.Part == part) && (e.Kind == "" || kinds != null && kinds.Contains(e.Kind))));
    // for a rule of the whole bot or team: off for any part of it
    internal bool OffBot(string rule, int bot, float age) => Any && (Server && ByServer(rule, bot) || On && off.Any(e => e.Rule == rule && age < e.Until && (e.Bot < 0 || e.Bot == bot)));
    // what it would have done, for his next state. Always true, so that a caller can write: Off(...) && Would(...)
    internal bool Would(string rule, string whom, string what, float age) { if (what != null && On && off.Any(e => e.Rule == rule && age < e.Until)) { string k = rule + "|" + whom; if (!told.TryGetValue(k, out float t) || age - t >= TellEvery) { told[k] = age; string s = $"{rule} is off for {whom}: the staff would have {what}"; Said.Add(s.Length > 175 ? s[..175] : s); } } return true; }
    // for one state: the oldest lines first; when more pile up than he can read, the oldest go
    internal List<string> Tell(int most) { if (Said.Count > 60) Said.RemoveRange(0, Said.Count - 60); var l = Said.Take(most).ToList(); Said.RemoveRange(0, l.Count); return l; }
    internal List<(string rule, string whom, int seconds)> Now(float age) => off.Where(e => age < e.Until).Select(e => (e.Rule, e.Whom, (int)(e.Until - age))).Take(40).ToList();
}
