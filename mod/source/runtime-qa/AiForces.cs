// FA Commander, the LLM's team only: a bot's army in up to four groups (Osama 23 Dec 2026, thread 1567745029781454889: "this is basically almost no control over the battlefield?", "the issue
// we have now is armies blob, so he should be able to split armies into groups more than just 2 even", "he can request units to buy given the situation"; proposal v2: "ok this is fine").
// The general names groups B, C and D with what each gets ("2 tanks, 2 squads, 1 anti-tank"); A is the rest. A piece is a vehicle with the squads in it, or a squad on foot; it counts for
// every kind in it, so a group's count does not change when its squads get out. Only free pieces change group: not in a fight, in repair, saving themselves or on a post. A group is made
// with three units or more, is filled up after losses from the units of A that are not attacking, and joins A again when it is under three and A has none to spare, or when the general leaves it out.
// AiOps plans each group as it planned a bot's whole army before. No game types here: tools/ai-sim/general plays it.
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal sealed class ForcePiece { public int Id; public float X, Z, Reach = 99999f; public bool Free = true; public float Value; public bool House; public int Watches = -1; public string Why = ""; public readonly List<int> With = new(); public readonly Dictionary<AiRole, int> Count = new(); internal int Size => Count.Values.Sum(); internal void Add(AiRole r) => Count[r] = Count.GetValueOrDefault(r) + 1; }
// WaitAt: when an attack was first told to wait for it (one wait an attack); Told: what the log last said about it
internal sealed class FireOrder { public int Zone; public float At, Until, FiredAt = -1f, WaitAt = -1f; public bool Wait; public string Note = "ordered", Told = "", Target = ""; }   // Target: the name of a place in "targets" (AiTargets.cs), then Zone is the one nearest to it
internal sealed class BotForces
{
    internal const int Max = 4, Least = 3; internal int Min = Least; internal static readonly AiRole[] Kinds = { AiRole.Armor, AiRole.Ifv, AiRole.Inf, AiRole.AT, AiRole.Recon };
    internal readonly BattleGroup[] G = { new(), new(), new(), new() };
    readonly Dictionary<int, int> of = new();                                   // unit -> group
    internal readonly Dictionary<int, Dictionary<AiRole, int>> Want = new();    // group 1..3 -> what the general gives it
    internal BotForces() { for (int i = 0; i < Max; i++) G[i].Part = i; }
    internal void Init(int bot, bool plus) { foreach (var g in G) { g.Bot = bot; g.Plus = plus; } }
    internal int Of(int unit) => of.GetValueOrDefault(unit);
    internal void Set(int unit, int group) { if (group == 0) of.Remove(unit); else of[unit] = group; }
    internal bool Live(int n) => n == 0 || of.ContainsValue(n);
    internal IEnumerable<BattleGroup> Groups() { for (int i = 0; i < Max; i++) if (Live(i)) yield return G[i]; }
    // units bought for a group join it; when it has more than the general wanted there, he gets what he bought (Assign)
    internal void Join(int unit, int group) { if (group <= 0 || !Want.ContainsKey(group)) return; Set(unit, group); joined.Add(group); } readonly HashSet<int> joined = new();

    // the server puts a unit into a group (AiDirect.cs): the group wants one more of its kind, so Assign leaves it there
    internal void Put(int unit, AiRole kind, int group)
    {
        int was = Of(unit); if (was == group) return; if (was > 0 && Want.TryGetValue(was, out var old) && old.GetValueOrDefault(kind) > 0) old[kind]--; if (group > 0) { if (!Want.TryGetValue(group, out var w)) Want[group] = w = new(); w[kind] = w.GetValueOrDefault(kind) + 1; }
        Set(unit, group); foreach (var g in G) { g.Wave.Remove(unit); g.Last.Remove(unit); g.Post.Remove(unit); }
    }
    internal int Leaves = Least;   // so many units A keeps when a new group is made (0 with the rule not_free off)
    // zone: the one the group is for; a team that watches it comes too, without leaving its house (split_watch)
    // the pieces of A that group n would get for this wish, nearest to the place first. except: those that changed group in this pass
    internal List<ForcePiece> Picks(int n, Dictionary<AiRole, int> want, (float x, float z) place, List<ForcePiece> pieces, ICollection<int> except, int zone = -2)
    {
        var picks = new List<ForcePiece>(); int spare = pieces.Where(p => Of(p.Id) == 0).Sum(p => p.Size) - Leaves; int Need(AiRole k) => want.GetValueOrDefault(k); int Now(AiRole k) => pieces.Where(p => Of(p.Id) == n).Sum(p => p.Count.GetValueOrDefault(k)) + picks.Sum(p => p.Count.GetValueOrDefault(k));
        foreach (var k in Kinds)
            foreach (var p in pieces.Where(p => Of(p.Id) == 0 && (p.Free || p.Watches == zone) && !except.Contains(p.Id) && !(Live(n) && G[0].Wave.Contains(p.Id)) && p.Count.ContainsKey(k) && D(p, place) <= p.Reach).OrderBy(p => D(p, place)))
            {
                if (Now(k) >= Need(k)) break; if (picks.Contains(p) || picks.Sum(q => q.Size) + p.Size > spare || p.Count.Any(c => Now(c.Key) + c.Value > Need(c.Key) + 1)) continue; picks.Add(p);
            }
        return picks;
    }
    // what a group he has just named got, and why the others of A did not come
    string Got(int n, Dictionary<AiRole, int> want, (float x, float z) place, List<ForcePiece> pieces, string more)
    {
        int Has(int g, AiRole k) => pieces.Where(p => Of(p.Id) == g).Sum(p => p.Count.GetValueOrDefault(k)); int all = want.Values.Sum(), got = pieces.Where(p => Of(p.Id) == n).Sum(p => p.Size); var l = new List<string>();
        foreach (var k in Kinds)
        {
            int need = want.GetValueOrDefault(k), has = Has(n, k); if (need <= has) continue; var why = pieces.Where(p => Of(p.Id) == 0 && p.Count.ContainsKey(k)).GroupBy(p => !p.Free ? p.Why == "" ? "busy" : p.Why : D(p, place) > p.Reach ? "too far on foot" : Live(n) && G[0].Wave.Contains(p.Id) ? "attacking" : $"{G[0].Id} must keep {Least}").Select(g => $"{g.Sum(p => p.Count[k])} {g.Key}").ToList();
            l.Add($"{k} {has} of {need} ({(why.Count == 0 ? $"{G[0].Id} has no more" : string.Join(", ", why))})");
        }
        return $"{G[n].Id} got {got} of the {all} units you named{(l.Count > 0 ? ": " + string.Join("; ", l) : "")}{(got < Min && more == "" ? $"; under {Min}, so there is no {G[n].Id} yet" : "")}{more}; {G[0].Id} keeps {pieces.Where(p => Of(p.Id) == 0).Sum(p => p.Size)}";
    }
    static float D(ForcePiece p, (float x, float z) q) => MathF.Sqrt((p.X - q.x) * (p.X - q.x) + (p.Z - q.z) * (p.Z - q.z));
    internal List<ForcePiece> Seen = new();   // the pieces of the last pass (split_moves)
    // brings the groups to what the general wants. where: the place a group is going to. coming: units for it are on the shopping list, so it is neither filled from A nor given up
    // while it is small (the opener: its first unit drives to the group's own zone). Returns the pieces that changed group
    // holds (general_first): the group holds a zone of ours by his order; a guard of one team is still his guard (Virgil, NOTE192). Tell: groups he has just named; Said: what they got and why not more, and which group was given up
    // Min (general_first): 1, he may name a guard of two squads; the job "8B hold Golf, units Inf 2" was thrown away 21 times without a word, and after 45 s he read "no answer for 8B" (live match, 28 Dec 2026). Small: groups he made under the usual worth, not dissolved for it
    internal readonly HashSet<int> Small = new(), Trimmed = new();   // Trimmed: what stays of it is a small guard (CommanderGuard.cs)
    internal readonly HashSet<int> Tell = new(); internal readonly List<string> Said = new();
    internal Dictionary<int, int> Assign(List<ForcePiece> pieces, Func<int, (float x, float z)> where, Func<int, bool> coming = null, Func<int, bool> holds = null)
    {
        var moved = new Dictionary<int, int>(); var live = pieces.SelectMany(p => p.With.Append(p.Id)).ToHashSet(); foreach (var k in of.Keys.Where(k => !live.Contains(k)).ToList()) of.Remove(k);
        foreach (var p in pieces) foreach (var u in p.With) Set(u, Of(p.Id));
        Seen = pieces; void Move(ForcePiece p, int n) { moved[p.Id] = n; foreach (var u in p.With.Append(p.Id)) { Set(u, n); foreach (var g in G) { g.Wave.Remove(u); g.Last.Remove(u); g.Post.Remove(u); } } }
        int Size(int n) => pieces.Where(p => Of(p.Id) == n).Sum(p => p.Size);
        for (int n = 1; n < Max; n++)
        {
            Want.TryGetValue(n, out var want); if (want == null || want.Values.Sum() < Min) { foreach (var p in pieces.Where(p => Of(p.Id) == n && p.Free)) Move(p, 0); continue; }
            var place = where(n); int Has(AiRole k) => pieces.Where(p => Of(p.Id) == n).Sum(p => p.Count.GetValueOrDefault(k)); int Need(AiRole k) => want.GetValueOrDefault(k);
            if (joined.Remove(n)) foreach (var k in Kinds) if (Has(k) > Need(k)) want[k] = Has(k);
            foreach (var p in pieces.Where(p => Of(p.Id) == n && p.Free).OrderByDescending(p => D(p, place)).ToList()) if (p.Count.All(c => Has(c.Key) - c.Value >= Need(c.Key))) Move(p, 0);
            if (coming?.Invoke(n) == true) { if (Tell.Remove(n) && holds != null) Said.Add(Got(n, want, place, pieces, "; the rest is being bought")); continue; } var picks = Picks(n, want, place, pieces, moved.Keys, G[n].Command?.Zone ?? G[n].Zone);
            if (Live(n) || picks.Sum(p => p.Size) >= Min) foreach (var p in picks) Move(p, n);
            if (Tell.Remove(n) && holds != null) Said.Add(Got(n, want, place, pieces, ""));
            if (Live(n) && Size(n) < Min && holds?.Invoke(n) == true) continue;
            if (Live(n) && Size(n) < Min && holds != null) { Said.Add($"{G[n].Id} joined {G[0].Id}: {Size(n)} unit(s) left, a group needs {Min}"); G[n].Had = false; }
            if (Live(n) && Size(n) < Min) foreach (var p in pieces.Where(p => Of(p.Id) == n && p.Free)) Move(p, 0);
        }
        for (int n = 1; n < Max; n++) if (!Live(n) && G[n].Zone != -1) { var g = G[n]; g.Zone = g.Camp = -1; g.Command = null; g.Wave.Clear(); g.Last.Clear(); g.Post.Clear(); g.Slot.Clear(); g.Avoid.Clear(); g.Left.Clear(); g.Value = g.Ready = g.WaveValue = g.Peak = g.MusterX = g.MusterZ = 0f; g.QuietSince = g.WaitSince = -1f; g.Committed = g.Promised = g.WaitFire = false; g.Side = 0; g.OrderAt = g.SideAt = -999f; g.State = ""; }
        return moved;
    }
}
