// What the gun code of the Commander asks the game for, as plain tables (after TARS's harness for #920). Extracted beside it: Actual.cs
using Role = FreedomArrow.AiRole;
namespace Il2CppDefaultEcs { struct Entity { } }
namespace Il2CppSystem.Collections.Generic { interface IReadOnlyList<T> { } }
namespace MelonLoader { internal static class MelonLogger { public static void Msg(string m) { } public static void Warning(string m) { } } }
namespace FreedomArrow
{
    internal static class SpaagWeapons { internal static bool Listed(int id) => false; }
    record struct Vector3(float x, float y, float z)
    {
        public static Vector3 zero => default; public float magnitude => MathF.Sqrt(x * x + y * y + z * z);
        public static Vector3 operator /(Vector3 a, float k) => new(a.x / k, a.y / k, a.z / k); public static Vector3 operator *(Vector3 a, float k) => new(a.x * k, a.y * k, a.z * k); public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z); public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    }
    class Bot { public int Uid, TeamUid = 1; public string Side = "A"; public float BattleAt; public Vector3 Spawn, Depot, EnemySpawn; public Bot Group => this; public bool Plus = true; public Dictionary<int, Role> Units = new(); public Dictionary<int, float> Retreating = new(), ArtyDry = new(); public Dictionary<int, Vector3> RepairAt = new(); public HashSet<int> Mortars = new(); public List<TaskForce> Forces = new(); public Zone Zone = new(); }
    class TaskForce { public Role Kind = Role.Arty; public List<int> Units = new(); public float ArtyAmmoAt; }
    class Seen { public int Role, Type; public float T; public Vector3 At; }
    class Zone { public Zone Data => this; public Zone transform => this; public Vector3 position; public int UID; public string HUDText => "Z"; }
    class Db { public AiUnit Get(int id) => id == 0 ? null! : new() { Role = id, Name = "gun" }; }
    class EcsEventBus { public EcsEventBus Gameplay => this; public Func<Ids, AmmoFilterData, NodeGetAmmoData> GetUnitsAmmo = (x, _) => new() { AmmoCostPercents = Commander.all[x.L[0]] }; }
    class NodeGetAmmoData { public bool InfiniteAmmo; public float AmmoCostPercents; } class AmmoFilterData { public NodeAmmoType Type; public string SpecificAmmoNameFilter = ""; } class NodeRefundData { public Ids UnitList = new(); public string GroupName = ""; public bool BackToBase, Blocking, Queue; }
    class Ids { public List<int> L = new(); public T Cast<T>() => default!; } class FireMissionPointData { public object UnitsList = 0; public string GroupName = "", TargetGroupName = ""; public Vector3 TargetVector; public AmmoTypeEnum AmmoType; public DurationEnum Duration; public float Dispersion, ErrorRadius; public bool Blocking, Queue; }
    enum NodeAmmoType { Any } enum DurationEnum { Short } enum AmmoTypeEnum { Basic } static class Time { public static float unscaledTime; }
    static partial class Commander
    {
        static List<Bot> bots = new(); static Zone[] zones = Array.Empty<Zone>(); static readonly Db gameDb = new(); static readonly Dictionary<int, int> unitIdOf = new(); static readonly Dictionary<int, float> hitAt = new(), gunFired = new(), gunMoved = new(); static readonly Dictionary<int, Vector3> pos = new(); internal static readonly Dictionary<int, float> all = new(), shells = new();
        static List<Vector3> threats = new(); static readonly List<Seen> seen = new(); static List<(Vector3 at, int worth)> masses = new(); static readonly Dictionary<int, (float min, float max)> reach = new(); static Func<float, float, bool> ground = (_, _) => true; static readonly List<(int unit, Vector3 to, string why)> sent = new(); static readonly List<int> trips = new();
        static float Flat(Vector3 a, Vector3 b) => MathF.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
        static List<Vector3> Threats(Bot b) => threats; static List<Seen> Known2(Bot b) => seen; static readonly HashSet<int> dark = new(); static Vector3 PosOf(int u) => dark.Contains(u) ? default : pos[u]; static List<(Vector3 at, int worth)> Masses(Bot b, float t) => masses; static int GunZone(Bot b) => b.Zone.UID; static (float min, float max) GunRange(Bot b, int u) => reach[u];
        static bool Aside(string a, Bot b, int u, string x) => false; static bool Locked(int u) => false; static bool Aboard(int u) => false; static bool Few(int a, int b) => false; static void Log(string s) { } static void Err(string s, Exception e) => throw e; static void Note(Bot b, int u, string s) { } static string why = ""; static void S(Bot b, string k, int n = 1) { if (k.StartsWith("guns_moved_")) why = k[11..]; }
        static void Go(EcsEventBus bus, List<int> units, Vector3 q, float spread, int node) { sent.Add((units.Single(), q, why)); GunGoes(units.Single(), q, Time.unscaledTime); why = ""; } static int gunLogs, shotLogs, artyMoveLogs; static bool gunsBroken; static float ShellWait => 20; static readonly List<(Vector3 at, float t, string side, float aim)> barrages = new(); static readonly List<(int bot, int gun, float t, float pct)> gunChecks = new();
        static float GunAmmo(EcsEventBus bus, int u) => shells[u]; static Ids Ints(List<int> v) => new() { L = v }; static void CmdFire(EcsEventBus bus, FireMissionPointData d) { } static void CmdRefund(EcsEventBus bus, NodeRefundData d) { } static string AimedAt(Bot b, Vector3 at, float d, float t) => ""; static bool OwnLane(Bot b) => false; static T LaneDump<T>(Bot b, List<T> l, T best, Vector3 from) => best;
        static readonly bool CachesKnown = true; static readonly List<(Vector3 at, float kg, Il2CppDefaultEcs.Entity e)> dumps = new(); static List<(Vector3 at, float kg, Il2CppDefaultEcs.Entity e)> Dumps(Bot b) => dumps;
        static void SendToDepot(EcsEventBus bus, Bot b, int u, float now, bool rearm) { b.Retreating[u] = now; GunGoes(u, default, now, true); b.RepairAt[u] = RepairSpot(b, pos[u], out _, out _, 500, OneGunADump(b, u) ? u : 0); trips.Add(u); }
    }
}
