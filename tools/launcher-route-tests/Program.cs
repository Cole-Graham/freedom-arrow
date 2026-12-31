// Launcher 1.1.27 (Osama 30 Dec 2026, thread 1573418243715113213): a player got 0.2 of 515 MB and then nothing. This runs the launcher's own PLAY
// preparation against the real servers through proxy.py, which lets some bytes of a connection through and then goes silent (see run.sh).
// args: SCENARIO; the folder of the launcher is under HOME, so every scenario starts empty.
using BAModManager.Core;
using System.Diagnostics;
var name = args[0]; var clock = Stopwatch.StartNew(); string shown = "", note = ""; long done = 0; bool pack = false; long assetsBytes = 0;
using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(12));
var progress = new Direct<LaunchProgress>(p =>
{
    if (p.Text != shown || p.Note != null && p.Note != note) { shown = p.Text; note = p.Note ?? note; Console.WriteLine($"  {clock.Elapsed.TotalSeconds,6:0.0} s  {p.Text}{(p.Done is long d ? $"  {d / 1048576.0:0.0} MB" : "")}{(p.Note != null ? "  | " + p.Note : "")}"); }
    done = p.Done ?? done;
    if (p.Text.Contains("Assets") && p.Done > 30 << 20) { pack = true; cts.Cancel(); }   // the full pack from Google Drive has begun: enough
});
if (name == "game-server")   // ipv6.sh: PROGRAM game-server URL yes|no|mirror (is the game to be started without IPv6, or with the second address?)
{
    GameConnection.Address = new Uri(args[1]); await GameConnection.CheckAsync();
    if (args[2] == "mirror") { Check(GameConnection.UseMirror && !GameConnection.IPv4Only, $"game-server: second address after {clock.Elapsed.TotalSeconds:0.0} s; {GameConnection.Result}"); return; }
    Check(!GameConnection.UseMirror && GameConnection.IPv4Only == (args[2] == "yes"), $"game-server: {(GameConnection.IPv4Only ? "without IPv6" : "as always")} after {clock.Elapsed.TotalSeconds:0.0} s; {GameConnection.Result}");
    return;
}
if (name == "payload")   // PROGRAM payload PACK.bamod GAMEDIR(pack unzipped): the last check before the start tells how far it is
{
    var seen = new List<double>(); var tell = new Direct<LaunchProgress>(p => { seen.Add(p.Fraction ?? -1); Console.WriteLine("  " + p.Text); });
    bool ok = PinnedFreedomArrow.PayloadMatches(args[2], args[1], CancellationToken.None, tell);
    Check(ok && seen.Count > 1 && seen[0] == 0 && seen.SequenceEqual(seen.Order()) && seen[^1] <= 1, $"payload: every file matches, {seen.Count} reports in {clock.Elapsed.TotalSeconds:0.0} s");
    File.AppendAllText(Path.Combine(args[2], "Mods", "FreedomArrow.Runtime.dll"), "x");
    Check(!PinnedFreedomArrow.PayloadMatches(args[2], args[1], CancellationToken.None, tell), "payload: a changed file is still found");
    return;
}
if (Directory.Exists(HostedDistribution.CacheRoot)) throw new Exception("not an empty launcher folder: " + Path.GetFullPath(HostedDistribution.CacheRoot));
void Check(bool ok, string label) { Console.WriteLine((ok ? "PASS " : "FAIL ") + label); if (!ok) Environment.ExitCode = 1; }
try { await HostedDistribution.PrepareAsync(progress, cts.Token); } catch (OperationCanceledException) when (pack) { }
catch (Exception ex) { Console.WriteLine("  ended: " + ex.GetType().Name + ": " + NetDiagnostics.Describe(ex)); }
var secs = clock.Elapsed.TotalSeconds;
var file = Directory.GetFiles(HostedDistribution.CacheRoot, "*FreedomArrow-1*.bamod").FirstOrDefault();
Check(file != null, $"{name}: gameplay file complete and its SHA-256 right after {secs:0} s, route now {MirrorHandler.Route}");
if (name == "cloudflare-dead") Check(pack, "cloudflare-dead: the models and music come from Google Drive too");
else
{
    Check(HostedDistribution.IndexPath(HostedDistribution.Active.Assets) != null, $"{name}: file list of the models and music read");
    // some of the real bundles, over the same bad line
    var game = Path.Combine(Path.GetTempPath(), "fa-route-game-" + name); Directory.CreateDirectory(game);
    using var c2 = CancellationTokenSource.CreateLinkedTokenSource(cts.Token); var files = 0;
    try
    {
        AssetsIndexInstall.Ensure(game, HostedDistribution.IndexPath(HostedDistribution.Active.Assets)!, HostedDistribution.Active.Assets, new HashSet<string>(), s => { }, c2.Token,
            new Direct<LaunchProgress>(p => { if (p.Note != null && p.Note != note) { note = p.Note; Console.WriteLine($"  {clock.Elapsed.TotalSeconds,6:0.0} s  {p.Note}"); } assetsBytes = Math.Max(assetsBytes, p.Done ?? 0); if (assetsBytes > 700L << 20) c2.Cancel(); }));
    }
    catch (Exception) when (c2.IsCancellationRequested) { }
    files = Directory.GetFiles(game, "*", SearchOption.AllDirectories).Length;
    Check(files > 0 && assetsBytes > 700L << 20, $"{name}: models and music arrive ({assetsBytes >> 20} MB, {files} files finished) after {clock.Elapsed.TotalSeconds:0} s, route now {MirrorHandler.Route}");
    Directory.Delete(game, true);
}
Console.WriteLine("  launcher.log:"); if (File.Exists(NetDiagnostics.LogPath)) foreach (var l in File.ReadLines(NetDiagnostics.LogPath).Take(14)) Console.WriteLine("    " + l);
sealed class Direct<T>(Action<T> f) : IProgress<T> { readonly object _l = new(); public void Report(T v) { lock (_l) f(v); } }
