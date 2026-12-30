using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using static BAModManager.Core.Loc;

namespace BAModManager.Core;

public sealed record AssetsIndexFile(string Path, long Size, string Sha256);
public sealed record AssetsIndexBundle(string Id, long Size, string Sha256, List<string> Files);
public sealed record AssetsIndex(int Schema, string Id, string Version, string Package,
    [property: JsonPropertyName("files_base")] string FilesBase, [property: JsonPropertyName("mod_json")] string ModJson, List<AssetsIndexFile> Files,
    [property: JsonPropertyName("bundles_base")] string? BundlesBase = null, List<AssetsIndexBundle>? Bundles = null);

/// <summary>
/// Models + Music/Voices from a per-file list (Lateralus 17 Nov 2026, thread 1571554273639006392: "only changed and new models have to be
/// downloaded, instead of the entire assets pack"). The list (tools/distribution/publish_assets_index.py) names every installed file with its
/// size and SHA-256; each file is on R2 once, gzipped, as files_base + sha256 + ".gz". Files already on disk with the right content are kept;
/// only missing or changed files are downloaded (8 at a time), checked and moved into place. A file that the previous list installed and the
/// new list no longer has is removed only if it is unchanged. The player's voice and music preferences are kept. The selected release's
/// files are installed exactly, also when a newer Assets version is installed (launcher 1.1.20, Lateralus 25 Nov 2026: 0.9.6 refused to
/// load after the dev launcher had installed newer Models & music, because 0.9.6 pins its own Mods/FAModels.dll).
/// </summary>
public static class AssetsIndexInstall
{
    private static readonly string[] Roots = { "Mods/", "Plugins/", "UserData/", "UserLibs/" };
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    /// <summary>The launcher's download client; tests replace it.</summary>
    public static HttpClient Client { get; set; } = HostedDistribution.Client;
    private sealed record Seen(long Size, long Ticks, string Sha256);
    private sealed class State
    {
        public string GameDir { get; set; } = "";
        public string Version { get; set; } = "";
        public Dictionary<string, AssetsIndexFile> Installed { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Seen> Hashes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }
    private static string StateFile => Path.Combine(HostedDistribution.CacheRoot, "assets-state.json");

    /// <summary>The cached file list failed its checksum and was deleted; the next PrepareAsync downloads it again.</summary>
    public sealed class DamagedListException(string message) : IOException(message);

    public static AssetsIndex Load(string file, DistributionPackage p)
    {
        // 1.1.13 (Beep 20 Nov 2026, Linux: "I have to delete the relevant file every time I launch the game"; 0x00 bytes in the list at
        // byte 1,156,664): parse exactly the bytes that pass the signed-list checksum. A damaged copy is deleted so it is downloaded again.
        var bytes = File.ReadAllBytes(file);
        if (p.Index != null && (bytes.LongLength != p.Index.Size ||
            !Convert.ToHexString(SHA256.HashData(bytes)).Equals(p.Index.Sha256, StringComparison.OrdinalIgnoreCase)))
        {
            try { File.Delete(file); } catch (IOException) { /* in use */ }
            throw new DamagedListException("The Models + Music/Voices file list on disk was damaged; it was removed and is downloaded again.");
        }
        var index = JsonSerializer.Deserialize<AssetsIndex>(bytes, Json) ?? throw new InvalidDataException("Empty Assets file list.");
        if (index.Schema != 1 || index.Id != p.Id || index.Version != p.Version || index.Files == null || index.Files.Count == 0 ||
            !Uri.TryCreate(index.FilesBase, UriKind.Absolute, out var b) || b.Scheme != "https" || !index.FilesBase.EndsWith('/'))
            throw new InvalidDataException("The Assets file list does not match the version manifest.");
        var info = ModInfo.Parse(index.ModJson);
        if (info.Id != p.Id || info.Version != p.Version) throw new InvalidDataException("The Assets file list has the wrong identity.");
        foreach (var f in index.Files)
            if (f.Size < 0 || f.Sha256 == null || f.Sha256.Length != 64 || !f.Sha256.All(Uri.IsHexDigit) ||
                PathUtil.NormalizeRel(f.Path) != f.Path || !Roots.Any(r => f.Path.StartsWith(r, StringComparison.Ordinal)))
                throw new InvalidDataException("Invalid entry in the Assets file list: " + f.Path);
        if (index.Files.Select(f => f.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count() != index.Files.Count)
            throw new InvalidDataException("The Assets file list names a file twice.");
        if (index.Bundles != null)
        {
            // 1.1.24 bundles: each one names files of this list, and no file is in two bundles.
            if (!Uri.TryCreate(index.BundlesBase, UriKind.Absolute, out var bb) || bb.Scheme != "https" || !index.BundlesBase!.EndsWith('/'))
                throw new InvalidDataException("The Assets file list has an invalid bundle address.");
            var paths = new HashSet<string>(index.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var bd in index.Bundles)
                if (bd.Id is not { Length: 64 } || !bd.Id.All(Uri.IsHexDigit) || bd.Sha256 is not { Length: 64 } || !bd.Sha256.All(Uri.IsHexDigit) ||
                    bd.Size <= 0 || bd.Files is not { Count: > 0 } || bd.Files.Any(f => !paths.Contains(f) || !seen.Add(f)))
                    throw new InvalidDataException("Invalid bundle in the Assets file list: " + bd.Id);
        }
        return index;
    }

    private static string Hash(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
    }
    // Hash once per file version: a file with the size and write time seen before keeps its recorded hash.
    private static string HashCached(State state, string rel, string path)
    {
        var fi = new FileInfo(path);
        if (state.Hashes.TryGetValue(rel, out var s) && s.Size == fi.Length && s.Ticks == fi.LastWriteTimeUtc.Ticks) return s.Sha256;
        var sha = Hash(path);
        fi.Refresh();
        lock (state) state.Hashes[rel] = new Seen(fi.Length, fi.LastWriteTimeUtc.Ticks, sha);
        return sha;
    }

    private static State LoadState(string gameDir)
    {
        try
        {
            var s = JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile), Json);
            if (s != null && string.Equals(s.GameDir, Path.GetFullPath(gameDir), StringComparison.OrdinalIgnoreCase))
                return new State { GameDir = s.GameDir, Version = s.Version,
                    Installed = new(s.Installed, StringComparer.OrdinalIgnoreCase), Hashes = new(s.Hashes, StringComparer.OrdinalIgnoreCase) };
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new State { GameDir = Path.GetFullPath(gameDir) };
    }
    private static void SaveState(State s)
    {
        Directory.CreateDirectory(HostedDistribution.CacheRoot);
        File.WriteAllText(StateFile + ".tmp", JsonSerializer.Serialize(s));
        File.Move(StateFile + ".tmp", StateFile, true);
    }

    // 1.1.11 (Osama 20 Nov 2026, Chinese players "stuck" on PLAY): a body read that gets no data for StallTimeout is retried.
    // HttpClient.Timeout does not cover body reads after ResponseHeadersRead, so a stalled connection could wait forever.
    // 1.1.27: 20 s, and every retry takes the next route to our server (MirrorHandler.Stalled).
    internal static TimeSpan StallTimeout = TimeSpan.FromSeconds(20);
    private const int Attempts = 6;

    private static async Task DownloadAsync(AssetsIndex index, AssetsIndexFile f, string path, CancellationToken ct, Action<long>? onBytes = null,
        Action<int, Exception>? onRetry = null)
    {
        var url = index.FilesBase + f.Sha256.ToLowerInvariant() + ".gz";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".fa-install-" + Guid.NewGuid().ToString("N");
        long done = 0;
        for (int attempt = 0; ; attempt++)
        {
            if (done > 0) { onBytes?.Invoke(-done); done = 0; }   // a retry starts the file again
            int route = MirrorHandler.Route;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.UserAgent.ParseAdd("FreedomArrowLauncher/3");
                using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
                stall.CancelAfter(StallTimeout);
                using var r = await Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, stall.Token);
                r.EnsureSuccessStatusCode();
                using var sha = SHA256.Create();
                await using (var src = new GZipStream(await r.Content.ReadAsStreamAsync(stall.Token), CompressionMode.Decompress))
                await using (var dst = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true))
                {
                    var buffer = new byte[131072]; int read; long mark = done; var since = System.Diagnostics.Stopwatch.StartNew();
                    while (true)
                    {
                        stall.CancelAfter(StallTimeout);   // restart the stall clock for every read
                        try { read = await src.ReadAsync(buffer, stall.Token); }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                        { throw new IOException("No data for " + StallTimeout.TotalSeconds + " s: " + f.Path); }
                        if (read <= 0) break;
                        if (since.Elapsed >= StallTimeout)
                        {   // 1.1.27: a line that only drips is as good as dead; eight downloads share it, so the limit for one is low
                            if (done - mark < 20 << 10) throw new IOException($"Only {(done - mark) >> 10} KB in {since.Elapsed.TotalSeconds:0} s: " + f.Path);
                            mark = done; since.Restart();
                        }
                        done += read; onBytes?.Invoke(read);
                        if (done > f.Size) throw new InvalidDataException("Asset file is larger than its list entry: " + f.Path);
                        sha.TransformBlock(buffer, 0, read, null, 0);
                        await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                    }
                    sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                    if (done != f.Size || !Convert.ToHexString(sha.Hash!).Equals(f.Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Asset file checksum failed: " + f.Path);
                }
                File.Move(temp, path, overwrite: true);
                return;
            }
            catch (Exception ex) when ((ex is HttpRequestException || ex is IOException && ex is not InvalidDataException ||
                                        ex is OperationCanceledException) && !ct.IsCancellationRequested && attempt < Attempts - 1)
            { MirrorHandler.Stalled(url, route, done, ex.Message); onRetry?.Invoke(attempt, ex); await Task.Delay(TimeSpan.FromSeconds(Math.Min(2 * (attempt + 1), 10)), ct); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    private sealed record Job(AssetsIndexBundle? Bundle, List<(AssetsIndexFile File, string Path)> Files, (AssetsIndexFile File, string Path)? Single);

    /// <summary>Downloads one bundle zip, checks its size and SHA-256, then unpacks only the wanted files, each checked against the list.</summary>
    private static async Task DownloadBundleAsync(AssetsIndex index, AssetsIndexBundle bundle, List<(AssetsIndexFile File, string Path)> wanted,
        CancellationToken ct, Action<long>? onBytes = null, Action<int, Exception>? onRetry = null)
    {
        var url = index.BundlesBase + bundle.Id.ToLowerInvariant() + ".zip";
        var dir = Path.Combine(HostedDistribution.CacheRoot, "bundles");
        Directory.CreateDirectory(dir);
        var zip = Path.Combine(dir, bundle.Id.ToLowerInvariant() + "." + Guid.NewGuid().ToString("N") + ".part");
        try
        {
            long done = 0;
            for (int attempt = 0; ; attempt++)
            {
                if (done > 0) { onBytes?.Invoke(-done); done = 0; }
                int route = MirrorHandler.Route;
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    req.Headers.UserAgent.ParseAdd("FreedomArrowLauncher/3");
                    using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    stall.CancelAfter(StallTimeout);
                    using var r = await Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, stall.Token);
                    r.EnsureSuccessStatusCode();
                    using var sha = SHA256.Create();
                    await using (var src = await r.Content.ReadAsStreamAsync(stall.Token))
                    await using (var dst = new FileStream(zip, FileMode.Create, FileAccess.Write, FileShare.None, 131072, true))
                    {
                        var buffer = new byte[131072]; int read; long mark = done; var since = System.Diagnostics.Stopwatch.StartNew();
                        while (true)
                        {
                            stall.CancelAfter(StallTimeout);
                            try { read = await src.ReadAsync(buffer, stall.Token); }
                            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                            { throw new IOException("No data for " + StallTimeout.TotalSeconds + " s: bundle " + bundle.Id[..12]); }
                            if (read <= 0) break;
                            if (since.Elapsed >= StallTimeout)
                            {   // 1.1.27: a line that only drips is as good as dead; eight downloads share it, so the limit for one is low
                                if (done - mark < 20 << 10) throw new IOException($"Only {(done - mark) >> 10} KB in {since.Elapsed.TotalSeconds:0} s: " + "bundle " + bundle.Id[..12]);
                                mark = done; since.Restart();
                            }
                            done += read; onBytes?.Invoke(read);
                            if (done > bundle.Size) throw new InvalidDataException("Bundle is larger than its list entry: " + bundle.Id[..12]);
                            sha.TransformBlock(buffer, 0, read, null, 0);
                            await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                        }
                        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                        if (done != bundle.Size || !Convert.ToHexString(sha.Hash!).Equals(bundle.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Bundle checksum failed: " + bundle.Id[..12]);
                    }
                    break;
                }
                catch (Exception ex) when ((ex is HttpRequestException { StatusCode: null or >= System.Net.HttpStatusCode.InternalServerError } ||
                                            ex is IOException && ex is not InvalidDataException || ex is OperationCanceledException) &&
                                           !ct.IsCancellationRequested && attempt < Attempts - 1)
                { MirrorHandler.Stalled(url, route, done, ex.Message); onRetry?.Invoke(attempt, ex); await Task.Delay(TimeSpan.FromSeconds(Math.Min(2 * (attempt + 1), 10)), ct); }
            }
            using var archive = ZipFile.OpenRead(zip);
            foreach (var (f, path) in wanted)
            {
                ct.ThrowIfCancellationRequested();
                var entry = archive.GetEntry(f.Path) ?? throw new InvalidDataException($"Bundle {bundle.Id[..12]} has no {f.Path}");
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var temp = path + ".fa-install-" + Guid.NewGuid().ToString("N");
                try
                {
                    using (var src = entry.Open())
                    using (var dst = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072))
                    using (var sha = SHA256.Create())
                    {
                        var buffer = new byte[131072]; int read; long n = 0;
                        while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            n += read;
                            if (n > f.Size) throw new InvalidDataException("Asset file is larger than its list entry: " + f.Path);
                            sha.TransformBlock(buffer, 0, read, null, 0); dst.Write(buffer, 0, read);
                        }
                        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                        if (n != f.Size || !Convert.ToHexString(sha.Hash!).Equals(f.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Asset file checksum failed: " + f.Path);
                    }
                    File.Move(temp, path, overwrite: true);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
        }
        finally { try { if (File.Exists(zip)) File.Delete(zip); } catch (IOException) { } }
    }

    public static void Ensure(string gameDir, string indexFile, DistributionPackage p, IReadOnlySet<string> preferences, Action<string> log, CancellationToken ct,
        IProgress<LaunchProgress>? progress = null)
    {
        var index = Load(indexFile, p);
        var info = ModInfo.Parse(index.ModJson);
        var mods = new ModService(new ManagerConfig());
        var manifest = Manifest.Load(gameDir);
        var pack = manifest.Packages.FirstOrDefault(x => x.Info?.Id == p.Id);
        var state = LoadState(gameDir);
        var need = new List<(AssetsIndexFile File, string Path)>();
        int retained = 0, checkedFiles = 0; var shown = DateTime.MinValue;
        foreach (var f in index.Files)
        {
            ct.ThrowIfCancellationRequested();
            if (progress != null && (DateTime.UtcNow - shown).TotalMilliseconds >= 250)
            {
                shown = DateTime.UtcNow;
                progress.Report(new LaunchProgress(T("Checking models and music… {0} / {1} files", checkedFiles, index.Files.Count),
                    (double)checkedFiles / Math.Max(1, index.Files.Count), LaunchStage.Assets));
            }
            checkedFiles++;
            var path = PathUtil.ToFull(gameDir, f.Path);
            if (!File.Exists(path) && File.Exists(path + PathUtil.DisabledSuffix))
                File.Move(path + PathUtil.DisabledSuffix, path);
            bool exists = File.Exists(path);
            if (exists && (preferences.Contains(f.Path) ||
                new FileInfo(path).Length == f.Size && HashCached(state, f.Path, path).Equals(f.Sha256, StringComparison.OrdinalIgnoreCase)))
            { retained++; continue; }
            need.Add((f, path));
        }
        if (need.Count > 0)
        {
            // 1.1.24 (Lateralus 10 Dec 2026): files that are in a bundle come from the bundle (one download per model, paint variant or voice
            // folder); the rest, and any bundle that fails, come as single files. Identical content at several paths is downloaded once and copied.
            var inBundle = new Dictionary<string, AssetsIndexBundle>(StringComparer.OrdinalIgnoreCase);
            if (index.Bundles != null) foreach (var bu in index.Bundles) foreach (var f in bu.Files) inBundle[f] = bu;
            var jobs = new List<Job>();
            foreach (var bg in need.Where(n => inBundle.ContainsKey(n.File.Path)).GroupBy(n => inBundle[n.File.Path].Id))
                jobs.Add(new Job(inBundle[bg.First().File.Path], bg.ToList(), null));
            foreach (var g in need.Where(n => !inBundle.ContainsKey(n.File.Path)).GroupBy(n => n.File.Sha256, StringComparer.OrdinalIgnoreCase))
                jobs.Add(new Job(null, g.ToList(), g.First()));
            jobs.Sort((x, y) => (y.Bundle?.Size ?? y.Single!.Value.File.Size).CompareTo(x.Bundle?.Size ?? x.Single!.Value.File.Size));   // big ones first
            long total = jobs.Sum(j => j.Bundle?.Size ?? j.Single!.Value.File.Size), done = 0; int files = 0; var last = DateTime.MinValue;
            int bundleJobs = jobs.Count(j => j.Bundle != null), fallbacks = 0;
            log($"Models + Music/Voices {p.Version}: {need.Count} changed or missing files in {jobs.Count} downloads ({bundleJobs} bundles, {jobs.Count - bundleJobs} single files, {total / 1048576.0:0} MB); {retained} files already up to date.");
            long bytes = 0; var reported = DateTime.MinValue;
            void Show()
            {
                var b = Math.Max(0, Interlocked.Read(ref bytes));
                progress?.Report(new LaunchProgress(T("Downloading models and music… {0} / {1} files", Interlocked.CompareExchange(ref files, 0, 0), jobs.Count),
                    Math.Min(1.0, (double)b / Math.Max(1, total)), LaunchStage.Assets, b, total));
            }
            void OnBytes(long n)
            {
                Interlocked.Add(ref bytes, n);
                if (progress == null) return;
                lock (need) { if ((DateTime.UtcNow - reported).TotalMilliseconds < 250) return; reported = DateTime.UtcNow; }
                Show();
            }
            void OnRetry(int attempt, Exception ex) => progress?.Report(new LaunchProgress(
                T("Downloading models and music… {0} / {1} files", Interlocked.CompareExchange(ref files, 0, 0), jobs.Count),
                Math.Min(1.0, (double)Math.Max(0, Interlocked.Read(ref bytes)) / Math.Max(1, total)), LaunchStage.Assets, Math.Max(0, Interlocked.Read(ref bytes)), total,
                T("A file download was interrupted ({0}). Trying again ({1} of {2})…", ex.Message, attempt + 2, Attempts)));
            async Task Singles(IEnumerable<(AssetsIndexFile File, string Path)> items, CancellationToken token)
            {
                foreach (var g in items.GroupBy(n => n.File.Sha256, StringComparer.OrdinalIgnoreCase))
                {
                    var first = g.First();
                    await DownloadAsync(index, first.File, first.Path, token, OnBytes, OnRetry);
                    HashCached(state, first.File.Path, first.Path);
                    foreach (var other in g.Skip(1))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(other.Path)!);
                        var temp = other.Path + ".fa-install-" + Guid.NewGuid().ToString("N");
                        try { File.Copy(first.Path, temp); File.Move(temp, other.Path, overwrite: true); }
                        finally { if (File.Exists(temp)) File.Delete(temp); }
                        HashCached(state, other.File.Path, other.Path);
                    }
                }
            }
            Show();
            Parallel.ForEachAsync(jobs, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct }, async (job, token) =>
            {
                if (job.Bundle is { } bundle)
                {
                    try { await DownloadBundleAsync(index, bundle, job.Files, token, OnBytes, OnRetry); foreach (var f in job.Files) HashCached(state, f.File.Path, f.Path); }
                    catch (Exception ex) when (!token.IsCancellationRequested)
                    {
                        Interlocked.Increment(ref fallbacks);
                        log($"Bundle {bundle.Id[..12]} failed ({ex.GetType().Name}: {ex.Message}); downloading its {job.Files.Count} files one by one.");
                        await Singles(job.Files, token);
                    }
                }
                else await Singles(job.Files, token);
                var d = Interlocked.Add(ref done, job.Bundle?.Size ?? job.Single!.Value.File.Size); var c = Interlocked.Increment(ref files);
                lock (need)
                    if ((DateTime.UtcNow - last).TotalSeconds >= 2 || c == jobs.Count)
                    { last = DateTime.UtcNow; log($"Downloaded {c}/{jobs.Count} ({d / 1048576.0:0}/{total / 1048576.0:0} MB)."); }
            }).GetAwaiter().GetResult();
            if (fallbacks > 0) log($"{fallbacks} bundles were downloaded as single files instead.");
            Show();   // the throttled reports can skip the last one
        }
        // Files the previous list installed and this list dropped: removed only if still exactly as installed.
        var keep = new HashSet<string>(index.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
        var removed = new List<string>();
        foreach (var old in state.Installed.Values.Where(o => !keep.Contains(o.Path)))
            {
                var path = PathUtil.ToFull(gameDir, old.Path);
                if (File.Exists(path) && HashCached(state, old.Path, path).Equals(old.Sha256, StringComparison.OrdinalIgnoreCase))
                { File.Delete(path); removed.Add(old.Path); state.Hashes.Remove(old.Path); }
            }
        if (pack == null)
        {
            pack = new InstalledPackage { Name = info.Name ?? Path.GetFileNameWithoutExtension(index.Package), Source = p.Index!.Url, Info = info, InstalledAt = DateTime.Now };
            manifest.Packages.Add(pack);
        }
        else pack.Info = info;
        pack.Files = pack.Files.Concat(index.Files.Select(f => f.Path)).Except(removed, StringComparer.OrdinalIgnoreCase)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var entry = mods.Scan(gameDir, manifest).FirstOrDefault(e => e.Package == pack);
        if (entry != null && !entry.Enabled) mods.SetEnabled(gameDir, entry, true, log);
        pack.Enabled = true;
        manifest.Save(gameDir);
        foreach (var f in index.Files)
            if (!File.Exists(PathUtil.ToFull(gameDir, f.Path)))
                throw new InvalidDataException("An asset file is missing: " + f.Path);
        state.Version = p.Version; state.Installed = index.Files.ToDictionary(f => f.Path, StringComparer.OrdinalIgnoreCase);
        SaveState(state);
        log($"Models + Music/Voices {p.Version} ready: {need.Count} downloaded; {retained} existing files kept; {removed.Count} old files removed.");
    }
}
