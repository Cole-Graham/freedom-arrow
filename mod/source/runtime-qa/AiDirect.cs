// FA Commander: the direct orders of the server (Osama 27 Dec 2026, 22:21, in his own match: "basically I want you to be able to override and control everything down to individual unit micro if needed"; Virgil, NOTE139). They come in the answer the
// general's server gives, over the connection he already uses, and only for the side he leads. This file reads them; CommanderDirect.cs carries them out. Without one nothing here does anything. No game types: "ai-sim ... jobs-test" checks it.
//   "units": true/false           every state from then on lists each unit ("units") and each enemy that is seen ("enemy_units")
//   "direct": [{"id", "units": [uid] | "group": "9A" | "bot": 9 | "all": true, "do", "x", "z" | "zone" | "target": uid, "to": "high"/"low", "for": seconds}]
//      Since 29 Dec 2026 also by what it is, for units outside the general's groups (Virgil, V290): "kind": "supply", with "bot" or "group" or alone for the whole team; the names are WordRules.Kinds. "fire" and "strike" on a zone take the dearest enemy known there
//   "wave": {"id", "group", "share"}, "assign": {"id", "units": [uid], "group"}: one, or a list
//   "direct_beat": 1 to 5         as long as each answer says so, a short question every so many seconds
// x and z are the game's units (1 = 2 m). An id counts once: the same order sent again is not a new one
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
namespace FreedomArrow;

internal sealed class DirectOrder { public string Id = "", Do = "", Group = "", Zone = "", To = "", Kind = ""; public readonly List<int> Units = new(); public int Bot = -1, Target = -1; public bool All, Point, Smoke, Wall; public float X, Z, X2, Z2, For = 60f; public string Salvo = ""; }   // Smoke, Wall, Salvo: "fire" with "shells": "smoke", a second point "x2", "z2" for a wall, "salvo": "medium" or "long" (V791)
internal sealed class DirectWave { public string Id = "", Group = ""; public float Share = 1f; }
internal sealed class DirectAssign { public string Id = "", Group = ""; public readonly List<int> Units = new(); }
internal sealed class DirectBox
{
    internal static readonly HashSet<string> Verbs = new() { "move", "move_fast", "attack_move", "reverse", "stop", "unload", "board", "smoke", "repair", "capture", "fire", "strike", "attack", "fly", "altitude", "home", "refund", "hold_fire", "free_fire", "release" };
    static readonly HashSet<string> Places = new() { "move", "move_fast", "attack_move", "reverse", "fire", "strike", "fly" };   // need a point, a zone or a target
    internal readonly List<DirectOrder> Orders = new(); internal readonly List<DirectWave> Waves = new(); internal readonly List<DirectAssign> Assigns = new(); internal bool Units; internal float Beat; internal string LastId = "";
    readonly HashSet<string> seen = new(); int none;
    static string Text(JsonElement o, string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString().Trim() : "";
    static bool Num(JsonElement o, string k, out float n) { n = 0f; if (!o.TryGetProperty(k, out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out double d) || !double.IsFinite(d) || Math.Abs(d) > 1e9) return false; n = (float)d; return true; }
    static int Uid(JsonElement o, string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : -1;
    static IEnumerable<int> Uids(JsonElement o) => o.TryGetProperty("units", out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _)).Select(x => x.GetInt32()).Distinct().Take(200) : Enumerable.Empty<int>();
    static IEnumerable<JsonElement> Rows(JsonElement o, string k) => !o.TryGetProperty(k, out var v) ? Enumerable.Empty<JsonElement>() : v.ValueKind == JsonValueKind.Object ? new[] { v } : v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).Take(100) : Enumerable.Empty<JsonElement>();
    // an order without an id gets one, so that its result can be told
    bool New(JsonElement o, out string id) { id = Text(o, "id"); if (id.Length > 40) id = id[..40]; if (id == "") { id = "n" + ++none; return true; } if (!seen.Add(id)) return false; LastId = id; return true; }
    internal bool New(string id) => id == "" || seen.Add(id);

    internal void Read(JsonElement r, Action<string, string, string> outcome)
    {
        if (r.TryGetProperty("units", out var u) && u.ValueKind is JsonValueKind.True or JsonValueKind.False) Units = u.ValueKind == JsonValueKind.True;
        Beat = Num(r, "direct_beat", out float beat) && beat > 0f ? Math.Clamp(beat, 1f, 5f) : 0f;
        foreach (var q in Rows(r, "direct"))
        {
            if (!New(q, out string id)) continue; var o = new DirectOrder { Id = id, Do = Text(q, "do").ToLowerInvariant(), Group = Text(q, "group").ToUpperInvariant(), Zone = Text(q, "zone"), To = Text(q, "to").ToLowerInvariant(), Kind = Text(q, "kind").ToLowerInvariant(), Bot = Uid(q, "bot"), Target = Uid(q, "target"), All = q.TryGetProperty("all", out var all) && all.ValueKind == JsonValueKind.True };
            o.Units.AddRange(Uids(q)); o.Point = Num(q, "x", out o.X) & Num(q, "z", out o.Z); o.Smoke = Text(q, "shells").ToLowerInvariant() == "smoke"; o.Wall = Num(q, "x2", out o.X2) & Num(q, "z2", out o.Z2); o.Salvo = Text(q, "salvo").ToLowerInvariant(); if (Num(q, "for", out float t)) o.For = Math.Clamp(t, 1f, 600f);
            string no = !Verbs.Contains(o.Do) ? $"unknown order '{o.Do}'" : o.Units.Count == 0 && o.Group == "" && o.Bot < 0 && !o.All && o.Kind == "" ? "no units named" : o.Kind != "" && !WordRules.Kinds.Contains(o.Kind) ? "no such kind" : Places.Contains(o.Do) && !o.Point && o.Zone == "" && o.Target < 0 ? "no place named" : o.Do is "board" or "attack" && o.Target < 0 ? "no target named" : o.Do == "capture" && o.Zone == "" ? "no zone named" : o.Do == "altitude" && o.To is not ("high" or "low") ? "to: high or low" : "";
            if (no != "") outcome(id, "refused", no); else Orders.Add(o);
        }
        foreach (var q in Rows(r, "wave")) if (New(q, out string id)) { string g = Text(q, "group").ToUpperInvariant(); if (g == "") outcome(id, "refused", "no group named"); else Waves.Add(new DirectWave { Id = id, Group = g, Share = Num(q, "share", out float s) ? Math.Clamp(s, 0f, 1f) : 1f }); }
        foreach (var q in Rows(r, "assign")) if (New(q, out string id)) { var a = new DirectAssign { Id = id, Group = Text(q, "group").ToUpperInvariant() }; a.Units.AddRange(Uids(q)); if (a.Group == "" || a.Units.Count == 0) outcome(id, "refused", "no units or no group named"); else Assigns.Add(a); }
    }
    // "9A" -> bot 9, part 0
    internal static bool Group(string s, out int bot, out int part) { bot = part = -1; if (s.Length < 2) return false; part = "ABCD".IndexOf(s[^1]); return part >= 0 && int.TryParse(s[..^1], out bot); }
}

// what became of one order over all its units
internal sealed class DirectJob
{
    internal string Id = "", Do = ""; internal int Total, Done, Late, Broke; internal readonly List<string> Not = new(); internal int Left => Total - Done - Late - Not.Count;   // Broke: how many of Not were given and then cut short (lost, released, another order)
    internal void Cut(string why) { Broke++; Not.Add(why); }
    internal string State => Left > 0 ? "running" : Done > 0 || Total == 0 && Not.Count == 0 ? "done" : Late + Broke > 0 ? "expired" : "refused";
    internal string Why { get { var l = new List<string>(); if (Total > 1 || Not.Count > 0 || Left > 0) l.Add($"{Done} of {Total} done"); if (Late > 0) l.Add($"{Late} out of time"); l.AddRange(Not.Distinct().Take(4)); if (Not.Distinct().Count() > 4) l.Add($"and {Not.Distinct().Count() - 4} more"); string s = string.Join("; ", l); return s.Length > 200 ? s[..200] : s; } }
}
