// FA Commander, the LLM's team only: a squad in a building that is shot at from further away than it can shoot back leaves by the far side (Osama 24 Dec 2026, 02:41: "if they are leaving a building to flee an unfavorable
// engagement (getting shot at out of range) they can leave the OPPOSITE side to take cover, but that's NOT what I saw, I saw them running out front [...] and dying"). With an enemy in its own range it stays and fights
// (Contact, CommanderGate.cs). Match g66: 13 squads left their building with an enemy within 600, 4 of them ran towards him, one from 317 to 159.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.ScriptEngine.Data;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly Dictionary<int, (Vector3 from, float dist, float range, string by, bool foot)> aimFrom = new();   // squad -> the nearest ground weapon that aims at it now (ReadState)
    // a building the shooter cannot see, else any spot he cannot see: within 60 degrees of straight away from him, the nearest first
    static bool FarSide(Bot b, int u, Vector3 p, Vector3 from, out Vector3 spot, out bool house)
    {
        spot = p; house = false; var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return false; MenOf(u); var away = p - from; away.y = 0f; if (away.sqrMagnitude < 1f) return false; away = away.normalized; float was = Flat(p, from);
        var taken = new HashSet<long> { Cell(p) }; foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (k, c) in o.Cover) if (k != u) taken.Add(Cell(c.at));
        foreach (float d in new[] { 60f, 110f, 160f, 210f }) foreach (int deg in new[] { 0, 30, -30, 60, -60 })
        {
            var q = p + Quaternion.Euler(0f, deg, 0f) * away * d; if (!FindCover(q, 40f, taken, out var s, out string kind) || !kind.Contains("building") || Flat(s, p) < 30f || Flat(s, from) < was + 15f || Vector3.Dot(s - p, away) <= 0f || Sees(map, from, s)) continue; spot = s; house = true; return true;
        }
        for (float d = 20f; d <= 200f; d += 20f) foreach (int deg in new[] { 0, 30, -30, 60, -60 })
        {
            var q = p + Quaternion.Euler(0f, deg, 0f) * away * d; if ((int)Pixel(map, q).TerrainData is 3 or 5 || CrossesWater(p, q) || Sees(map, from, q)) continue; spot = q; return true;
        }
        return false;
    }
}
