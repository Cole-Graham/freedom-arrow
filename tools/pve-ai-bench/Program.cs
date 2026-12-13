// PvE AI bench (plan Part 0.1 / 0.2): the shipping AI chunk (make_chunk.py) + the toolkit's sim_world.lua + bench.lua, in MoonSharp 2.0.
// Usage: dotnet run -c Release -- AI_CHUNK SIM_WORLD BENCH_LUA [--units N] [--seconds S] [--orders FILE] [--seed N] [--budget N]
// Prints per-pass timing (worst, total, per minute) and the per-module profile; --orders writes every order the AI gave (decision replay).
using System.Diagnostics;
using MoonSharp.Interpreter;

var pos = args.Where(a => !a.StartsWith("--")).ToList();
string Opt(string k, string d) { var i = Array.IndexOf(args, k); return i >= 0 && i + 1 < args.Length ? args[i + 1] : d; }
if (pos.Count < 3) { Console.Error.WriteLine("usage: AI_CHUNK SIM_WORLD BENCH_LUA [--units N] [--seconds S] [--orders FILE] [--seed N] [--budget N]"); return 2; }
var sw = Stopwatch.StartNew();
var s = new Script(CoreModules.Preset_Complete);
s.Globals["FA_CLOCK"] = (Func<double>)(() => sw.Elapsed.TotalMilliseconds);
s.Globals["BENCH_UNITS"] = double.Parse(Opt("--units", "12"));
s.Globals["BENCH_SECONDS"] = double.Parse(Opt("--seconds", "600"));
s.Globals["BENCH_SEED"] = double.Parse(Opt("--seed", "20260801"));
s.Globals["BENCH_BUDGET"] = double.Parse(Opt("--budget", "0"));
var orders = new List<string>();
s.Globals["BENCH_ORDER"] = (Action<string>)(o => orders.Add(o));
try {
var t0 = sw.Elapsed.TotalMilliseconds;
s.DoString(File.ReadAllText(pos[0]), null, "ai");
var load = sw.Elapsed.TotalMilliseconds - t0;
// the simulator is not shipped: its bare "local x" lines get "= nil" (MoonSharp 2.0 can leave a stale value in them)
s.DoString(System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(pos[1]), @"^(\s*local [A-Za-z_]\w*(?:\s*,\s*[A-Za-z_]\w*)*)\s*$", "$1 = nil", System.Text.RegularExpressions.RegexOptions.Multiline), null, "sim_world");
s.DoString(File.ReadAllText(pos[2]), null, "bench");
Console.WriteLine($"load: AI chunk parsed and run in {load:F0} ms (MoonSharp {Script.VERSION})");
var of = Opt("--orders", "");
if (of != "") { File.WriteAllLines(of, orders); Console.WriteLine($"orders: {orders.Count} written to {of}"); }
} catch (InterpreterException e) { Console.Error.WriteLine("LUA ERROR: " + (e.DecoratedMessage ?? e.Message)); return 1; }
return 0;
