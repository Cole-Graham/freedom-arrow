using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace BAModManager.Core;

public sealed record DistributionPackage(string Id, string Version, string Filename, string Url, long Size, string Sha256, DistributionIndex? Index = null);
/// <summary>Per-file Assets list (Lateralus 17 Nov 2026): launchers from 1.1.5 download only missing or changed files. Older launchers ignore it.</summary>
public sealed record DistributionIndex(string Url, long Size, string Sha256);
/// <summary>Note: dev list only (bin/ba-dev-manifest), shown in the dev launcher's build picker, e.g. "dev build · 24 Nov 17:13".</summary>
public sealed record DistributionRelease(string Version, DistributionPackage Gameplay, DistributionPackage Assets, string? Note = null);
/// <summary>1.1.9 (Lateralus 19 Nov 2026): the launcher replaces itself with this exe when its version is newer than the running one.</summary>
public sealed record LauncherRelease(string Version, string Url, long Size, string Sha256);
/// <summary>1.1.9: the MelonLoader zip the Freedom Arrow builds are made for, checked by SHA-256 before it is installed.</summary>
public sealed record MelonLoaderRelease(string Tag, string Asset, string Url, long Size, string Sha256);
/// <summary>Serial: signing time; a launcher never accepts a list older than the one it has already accepted.</summary>
public sealed record DistributionManifest(int Schema, string Channel, string Current, [property: JsonPropertyName("locked_version")] string? LockedVersion, List<DistributionRelease> Releases,
    long Serial = 0, LauncherRelease? Launcher = null, MelonLoaderRelease? MelonLoader = null);

/// <summary>Public HTTPS manifest, verified atomic package cache and Drive confirmation handling.</summary>
public static class HostedDistribution
{
    // 1.1.7 (Osama 19 Nov 2026, Chinese playtesters: "The mod launcher is easy to use but totally broke in China, due to GFW"): Google Drive is
    // blocked in mainland China, and the manifest was the one file still read from Drive (packages already come from freedomarrow.app, R2).
    // ba-publish-manifest writes the same manifest to both places; the R2 copy is read first, Drive only if R2 does not answer.
    // 1.1.9 (Lateralus 19 Nov 2026): only the signed list is read (SignedManifest). The unsigned live.json and its Drive copy stay for
    // launchers up to 1.1.8; this launcher no longer reads them.
    private static readonly HttpClient Http = MirrorHandler.CreateClient(TimeSpan.FromMinutes(20));
#if FA_DEVCHANNEL
    /// <summary>Dev launcher (Lateralus 24 Nov 2026): reads the "dev" list, lets the player pick any listed build, and installs that build's
    /// Models + Music/Voices exactly (also an older version), always file by file.</summary>
    public const bool DevChannel = true;
#else
    public const bool DevChannel = false;
#endif
    public const string Channel = DevChannel ? "dev" : "live";
    const int MaxReleases = DevChannel ? 60 : 20;
    /// <summary>1.1.14: a body read with no data for this long is given up and resumed. 1.1.27: 20 s (was 60), on the next route (MirrorHandler).</summary>
    internal static TimeSpan StallTimeout = TimeSpan.FromSeconds(20);
    /// <summary>Longest wait for the first answer of a server, connecting included.</summary>
    internal static TimeSpan AnswerTimeout = TimeSpan.FromSeconds(30);
    /// <summary>A try that brought at least this much was a working connection that broke off, not a dead route.</summary>
    internal static long GoodTry = 8L<<20;
    const int PoorTries = 6;
    /// <summary>A connection that only drips is as good as dead: less than this in one StallTimeout is given up like silence (about 5 KB/s).</summary>
    internal static long MinBytes = 100L<<10;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    public static DistributionRelease Active { get; private set; } = new("0.7.0-dev.45",
        new("freedomarrow.gameplay", "0.7.0-dev.45", "FreedomArrow-0.7.0-dev.45.bamod", "https://drive.google.com/uc?export=download&id=1Ks7wj3aT5WPL0vA8RH9tg0PtApi8wuQK",121358977,"33323fc1c760acabcc87cc1e237e99251d2d2495a14c858977791b0cf7d2ab5d"),
        new("freedomarrow.assets.live", "0.1.14", "FreedomArrow-Assets-0.1.14.bamod", "https://drive.google.com/uc?export=download&id=1wTorxKwQLwPmAUFYVRw8sh4NFqLJunC_",1219887422,"1683bae9270a1d19e43cba662c93f92a5002635c1d61841191762701d25ac153"));
    public static string CacheRoot => Path.Combine(AppSettings.FolderPath,"downloads");
    private static string CacheFile(DistributionPackage p) => Path.Combine(CacheRoot,p.Sha256.ToLowerInvariant()+"-"+p.Filename);
    public static string ArchivePath(DistributionPackage p)
    {
        var cached=CacheFile(p);
        return File.Exists(cached)?cached:Path.Combine(AppContext.BaseDirectory,p.Filename);
    }

    public static DistributionManifest Parse(string text)
    {
        var m=JsonSerializer.Deserialize<DistributionManifest>(text,Json) ?? throw new InvalidDataException("Empty version manifest.");
        if(m.Schema!=1 || m.Channel!=Channel || m.Releases==null || m.Releases.Count==0 || m.Releases.Count>MaxReleases || m.Releases.Select(r=>r.Version).Distinct().Count()!=m.Releases.Count)
            throw new InvalidDataException("Unsupported or ambiguous version manifest.");
        foreach(var r in m.Releases)
        {
            Validate(r.Gameplay,"freedomarrow.gameplay");Validate(r.Assets,"freedomarrow.assets.live");
            if(r.Version!=r.Gameplay.Version)throw new InvalidDataException("Gameplay version does not match its release.");
            // Dev launcher: never the full Models + Music/Voices package (10+ GB) for a dev build, only changed files.
            if(DevChannel && r.Assets.Index==null)throw new InvalidDataException("Dev build "+r.Version+" has no Models + Music/Voices file list.");
        }
        if(!m.Releases.Any(r=>r.Version==m.Current) || !m.Releases.Any(r=>r.Version==(m.LockedVersion??m.Current)))
            throw new InvalidDataException("The current or locked release is missing.");
        if(m.Launcher is {} l && (!System.Version.TryParse(l.Version,out _) || !Hosted(l.Url) || l.Size<=0 || l.Size>MaxLauncherSize || !Sha(l.Sha256)))
            throw new InvalidDataException("Invalid launcher in version manifest.");
        if(m.MelonLoader is {} ml && (string.IsNullOrWhiteSpace(ml.Tag) || string.IsNullOrWhiteSpace(ml.Asset) || !Hosted(ml.Url) || ml.Size<=0 || ml.Size>MaxLauncherSize || !Sha(ml.Sha256)))
            throw new InvalidDataException("Invalid MelonLoader in version manifest.");
        return m;
    }
    private static void Validate(DistributionPackage p,string id)
    {
        if(p==null || p.Id!=id || string.IsNullOrWhiteSpace(p.Version) || p.Size<=0 || !Regex.IsMatch(p.Sha256??"","^[a-fA-F0-9]{64}$") ||
            string.IsNullOrWhiteSpace(p.Filename) || p.Filename!=Path.GetFileName(p.Filename) || p.Filename.Contains('\\') || p.Filename.Contains(':') || !p.Filename.EndsWith(".bamod",StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(p.Url,UriKind.Absolute,out var url) || url.Scheme!="https")throw new InvalidDataException("Invalid package in version manifest.");
        if(p.Index!=null && (p.Index.Size<=0 || p.Index.Size>MaxIndexSize || !Regex.IsMatch(p.Index.Sha256??"","^[a-fA-F0-9]{64}$") ||
            !Uri.TryCreate(p.Index.Url,UriKind.Absolute,out var index) || index.Scheme!="https"))throw new InvalidDataException("Invalid file list in version manifest.");
    }
    public const long MaxIndexSize=16<<20;
    public const long MaxLauncherSize=512L<<20;
    static bool Sha(string? s)=>Regex.IsMatch(s??"","^[a-fA-F0-9]{64}$");
    // Launcher and MelonLoader downloads come only from our own host, or from Google Drive in the signed Drive list. 1.1.27: since 10 Dec 2026 that
    // list names Drive copies of both, and every launcher refused the whole list for it, so the Google Drive fallback did not work at all.
    static bool Hosted(string? link)=>Uri.TryCreate(link,UriKind.Absolute,out var u) && u.Scheme=="https" && (u.Host=="freedomarrow.app" || u.Host=="drive.usercontent.google.com");
    /// <summary>True when the file has exactly this size and SHA-256.</summary>
    public static bool Matches(string file,long size,string sha256)
    {
        if(!File.Exists(file) || new FileInfo(file).Length!=size)return false;
        using var src=File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(src)).Equals(sha256,StringComparison.OrdinalIgnoreCase);
    }
    /// <summary>The signed manifest the launcher accepted in this session (null before PLAY or the start-up update check).</summary>
    public static DistributionManifest? Verified { get; private set; }
    internal static HttpClient Client => Http;
    /// <summary>The verified cached file list of a package, or null when the manifest has none (full-package mode).</summary>
    public static string? IndexPath(DistributionPackage p)
    {
        if(p.Index==null)return null;
        var file=Path.Combine(CacheRoot,p.Index.Sha256.ToLowerInvariant()+"-"+Path.GetFileNameWithoutExtension(p.Filename)+".files.json");
        return File.Exists(file)?file:null;
    }
    private static async Task EnsureIndexAsync(DistributionPackage p,HttpClient client,string cache,IProgress<LaunchProgress>? progress,CancellationToken ct)
    {
        var dest=Path.Combine(cache,p.Index!.Sha256.ToLowerInvariant()+"-"+Path.GetFileNameWithoutExtension(p.Filename)+".files.json");
        bool Valid(byte[] b)=>b.LongLength==p.Index.Size && Convert.ToHexString(SHA256.HashData(b)).Equals(p.Index.Sha256,StringComparison.OrdinalIgnoreCase);
        if(File.Exists(dest) && Valid(await File.ReadAllBytesAsync(dest,ct))){progress?.Report(new(Loc.T("Using the saved file list for {0}",p.Filename),Stage:LaunchStage.Mod));return;}
        progress?.Report(new(Loc.T("Downloading the file list for {0}",p.Filename),Stage:LaunchStage.Mod));
        // 1.1.27: through FetchAsync. Until then this read had no time limit, so a silent connection could hold it for ever.
        var raw=dest+".dl";if(File.Exists(raw))File.Delete(raw);
        void Show(long n,string? note)=>progress?.Report(new(Loc.T("Downloading the file list for {0}",p.Filename),(double)n/p.Index.Size,LaunchStage.Mod,n,p.Index.Size,Note:note));
        await FetchAsync(client,p.Index.Url,raw,p.Index.Size,n=>Show(n,null),(n,note)=>Show(n,note),ct);
        var bytes=await File.ReadAllBytesAsync(raw,ct);File.Delete(raw);
        if(!Valid(bytes))throw new InvalidDataException("File list checksum failed; the game will not start.");
        // 1.1.13: written with write-through, flushed and read back before it replaces the cached copy (Beep 20 Nov 2026, Linux:
        // the cached list had 0x00 bytes on every later launch).
        for(int attempt=0;;attempt++)
        {
            using(var fs=new FileStream(dest+".part",FileMode.Create,FileAccess.Write,FileShare.None,1<<16,FileOptions.WriteThrough)){fs.Write(bytes);fs.Flush(true);}
            if(Valid(await File.ReadAllBytesAsync(dest+".part",ct)))break;
            if(attempt>=2)throw new IOException("The file list did not read back correctly.");
            await Task.Delay(TimeSpan.FromSeconds(attempt+1),ct);
        }
        File.Move(dest+".part",dest,true);
    }
    public static DistributionRelease Select(DistributionManifest m)=>
        (DevChannel && Chosen is string v ? m.Releases.FirstOrDefault(r=>r.Version==v) : null) ?? m.Releases.Single(r=>r.Version==(m.LockedVersion??m.Current));
    static string ChoiceFile=>Path.Combine(CacheRoot,"dev-build.txt");
    /// <summary>Dev launcher: the build picked in the launcher; null = the newest build in the list (its "current").</summary>
    public static string? Chosen
    {
        get{try{var v=File.ReadAllText(ChoiceFile).Trim();return v.Length>0?v:null;}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}}
        set{Directory.CreateDirectory(CacheRoot);File.WriteAllText(ChoiceFile,value??"");}
    }
    public static bool ValidFile(string file,DistributionPackage p)=>Matches(file,p.Size,p.Sha256);

    internal static async Task<HttpResponseMessage> OpenAsync(HttpClient client,string url,long offset,CancellationToken ct)
    {
        async Task<HttpResponseMessage> Get(string link)
        {
            if(!Uri.TryCreate(link,UriKind.Absolute,out var uri)||uri.Scheme!="https")throw new InvalidDataException("Package download requires HTTPS.");
            using var req=new HttpRequestMessage(HttpMethod.Get,uri);
            req.Headers.UserAgent.ParseAdd("FreedomArrowLauncher/3");
            req.Headers.CacheControl=new CacheControlHeaderValue { NoCache=true };
            if(offset>0)req.Headers.Range=new RangeHeaderValue(offset,null);
            var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);
            if(response.RequestMessage?.RequestUri?.Scheme!="https"){response.Dispose();throw new InvalidDataException("Insecure download redirect.");}
            response.EnsureSuccessStatusCode();return response;
        }
        var r=await Get(url);
        if(r.Content.Headers.ContentType?.MediaType!="text/html")return r;
        // Drive returns a public virus-scan confirmation page for large archives.
        var html=await r.Content.ReadAsStringAsync(ct);r.Dispose();
        if(html.Length>131072)throw new InvalidDataException("Unexpected download page.");
        var action=Regex.Match(html,"<form[^>]+action=\"([^\"]+)\"",RegexOptions.IgnoreCase);
        if(!action.Success)throw new InvalidDataException(html.Contains("Quota exceeded",StringComparison.OrdinalIgnoreCase)
            ? "Google Drive's download limit for this file has been reached (too many downloads today). Try PLAY again later; Drive says it can take up to 24 hours."
            : "Drive did not return the package. It may be unavailable or over quota.");
        var target=WebUtility.HtmlDecode(action.Groups[1].Value);
        if(!Uri.TryCreate(target,UriKind.Absolute,out var formUri) || formUri.Scheme!="https" || formUri.Host!="drive.usercontent.google.com")
            throw new InvalidDataException("Unexpected Drive download confirmation.");
        var values=new List<string>();
        foreach(Match input in Regex.Matches(html,"<input\\b[^>]*>",RegexOptions.IgnoreCase))
        {
            var name=Regex.Match(input.Value,"name=\"([^\"]+)\"");var value=Regex.Match(input.Value,"value=\"([^\"]*)\"");
            if(name.Success)values.Add(Uri.EscapeDataString(WebUtility.HtmlDecode(name.Groups[1].Value))+"="+Uri.EscapeDataString(WebUtility.HtmlDecode(value.Groups[1].Value)));
        }
        r=await Get(target+"?"+string.Join("&",values));
        if(r.Content.Headers.ContentType?.MediaType=="text/html")
        {
            // 14 Nov 2026: a busy 8.7 GB file hit Drive's per-file download limit ("Quota exceeded").
            var page=await r.Content.ReadAsStringAsync(ct);r.Dispose();
            if(page.Contains("Quota exceeded",StringComparison.OrdinalIgnoreCase)||page.Contains("Too many users",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Google Drive's download limit for this file has been reached (too many downloads today). Try PLAY again later; Drive says it can take up to 24 hours.");
            throw new InvalidDataException("Drive returned another page instead of the package.");
        }
        return r;
    }

    public static async Task<string> EnsurePackageAsync(DistributionPackage p,HttpClient client,string cache,IProgress<LaunchProgress>? progress,CancellationToken ct)
    {
        Validate(p,p.Id);Directory.CreateDirectory(cache);
        var dest=Path.Combine(cache,p.Sha256.ToLowerInvariant()+"-"+p.Filename);
        if(ValidFile(dest,p)){progress?.Report(new(Loc.T("Using the saved {0}",p.Filename),Stage:LaunchStage.Mod));return dest;}
        var bundled=Path.Combine(AppContext.BaseDirectory,p.Filename);
        if(ValidFile(bundled,p))
        {
            File.Copy(bundled,dest+".part",true);File.Move(dest+".part",dest,true);return dest;
        }
        var part=dest+".part";
        await FetchAsync(client,p.Url,part,p.Size,done=>progress?.Report(new(Loc.T("Downloading {0}",p.Filename),(double)done/p.Size,LaunchStage.Mod,done,p.Size)),
            (have,note)=>progress?.Report(new(Loc.T("Downloading {0}",p.Filename),(double)have/p.Size,LaunchStage.Mod,have,p.Size,Note:note)),ct);
        if(!ValidFile(part,p)){File.Delete(part);throw new InvalidDataException("Package checksum failed; the game will not start.");}
        File.Move(part,dest,true);return dest;
    }

    /// <summary>1.1.27: the one download loop for packages, the file list, MelonLoader and the launcher itself. Resumes from <paramref name="part"/>,
    /// gives up a silent connection after StallTimeout and goes on over the next route. After one dead try on each route it throws
    /// StalledException (the caller then takes the Google Drive copy); a download that is not on our server gets PoorTries tries.
    /// The caller checks the SHA-256. size = null: the server's own length is used.</summary>
    internal static async Task FetchAsync(HttpClient client,string url,string part,long? size,Action<long>? onBytes,Action<long,string>? onRetry,CancellationToken ct)
    {
        int poor=0;
        while(true)
        {
            long offset=File.Exists(part)?new FileInfo(part).Length:0;
            if(size is long full && offset>=full){File.Delete(part);offset=0;}
            long start=offset,want=size??-1;int route=MirrorHandler.Route;Exception fail;bool disk=false;
            using(var stall=CancellationTokenSource.CreateLinkedTokenSource(ct))
            try
            {
                stall.CancelAfter(AnswerTimeout);
                using var r=await OpenAsync(client,url,offset,stall.Token);
                bool resume=r.StatusCode==HttpStatusCode.PartialContent && r.Content.Headers.ContentRange?.From==offset;
                if(r.StatusCode==HttpStatusCode.PartialContent && !resume)throw new InvalidDataException("Invalid resumed package response.");
                if(!resume)start=offset=0;
                if(want<0 && r.Content.Headers.ContentLength is long rest)want=offset+rest;
                await using(var src=await r.Content.ReadAsStreamAsync(stall.Token))
                await using(var dst=new FileStream(part,resume?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,131072,true))
                {
                    var buffer=new byte[131072];long done=offset,mark=offset;int read;var last=DateTime.MinValue;var since=System.Diagnostics.Stopwatch.StartNew();
                    while(true)
                    {
                        stall.CancelAfter(StallTimeout);   // restarts the stall clock for every read
                        if((read=await src.ReadAsync(buffer,stall.Token))<=0)break;
                        done+=read;if(size is long max && done>max)throw new InvalidDataException("The download is larger than its list entry.");
                        if(since.Elapsed>=StallTimeout)
                        {
                            if(done-mark<MinBytes && done!=want)throw new IOException(Loc.T("only {0} KB in {1} s",(done-mark)>>10,(int)since.Elapsed.TotalSeconds));
                            mark=done;since.Restart();
                        }
                        disk=true;await dst.WriteAsync(buffer.AsMemory(0,read),ct);disk=false;   // a full disk is no network fault: not retried
                        if((DateTime.UtcNow-last).TotalMilliseconds>250 || done==want){onBytes?.Invoke(done);last=DateTime.UtcNow;}
                    }
                }
                if(want<0 || new FileInfo(part).Length==want)return;
                fail=new IOException("Incomplete download.");
            }
            catch(OperationCanceledException) when(!ct.IsCancellationRequested){fail=new IOException(Loc.T("no data for {0} s",(int)StallTimeout.TotalSeconds));}
            catch(Exception ex) when((ex is HttpRequestException || ex is IOException && ex is not InvalidDataException) && !disk && !ct.IsCancellationRequested){fail=ex;}
            long have=File.Exists(part)?new FileInfo(part).Length:0;
            poor=have-start>=GoodTry?0:poor+1;
            bool ours=MirrorHandler.Stalled(url,route,have-start,fail.Message);
            if(ours && poor>=MirrorHandler.Routes)throw new StalledException(Loc.T("The download from freedomarrow.app keeps stopping on this connection ({0}).",fail.Message),fail);
            if(poor>=PoorTries)throw new IOException("The download did not finish: "+fail.Message,fail);
            onRetry?.Invoke(have,ours ? Loc.T("The connection stalled ({0}). Trying another route ({1} of {2})…",fail.Message,Math.Max(poor,1)+1,MirrorHandler.Routes)
                : Loc.T("The download was interrupted ({0}). Trying again ({1} of {2})…",fail.Message,Math.Max(poor,1)+1,PoorTries));
            await Task.Delay(TimeSpan.FromSeconds(Math.Min(poor,5)),ct);
        }
    }

    /// <summary>Reads and verifies the signed list; offline it uses the last verified cached one. Unsigned, damaged or older lists are refused.</summary>
    public static async Task<(DistributionManifest Manifest,byte[] Envelope)> ReadManifestAsync(HttpClient client,string url,string? manifestFile,IProgress<LaunchProgress>? progress,CancellationToken ct)
    {
        DistributionManifest? cached=null;byte[]? cachedBytes=null;
        if(manifestFile!=null && File.Exists(manifestFile))
        {
            try{cachedBytes=await File.ReadAllBytesAsync(manifestFile,ct);cached=Parse(SignedManifest.Open(cachedBytes));}
            catch(InvalidDataException){cached=null;cachedBytes=null;}
        }
        DistributionManifest manifest;byte[] bytes;
        FallbackReason=null;
        try
        {
            using var request=new CancellationTokenSource(TimeSpan.FromSeconds(20));using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,request.Token);
            using var response=await OpenAsync(client,url,0,linked.Token);
            if(response.Content.Headers.ContentLength>SignedManifest.MaxSize)throw new InvalidDataException("The version list is too large.");
            bytes=await response.Content.ReadAsByteArrayAsync(linked.Token);
            manifest=Parse(SignedManifest.Open(bytes));
        }
        catch(Exception ex) when((ex is HttpRequestException || ex is IOException && ex is not InvalidDataException || ex is OperationCanceledException && !ct.IsCancellationRequested) && cached!=null)
        {
            manifest=cached;bytes=cachedBytes!;
            FallbackReason=ex is OperationCanceledException?"no answer from freedomarrow.app within 20 s":Chain(ex);
            try{File.AppendAllText(Path.Combine(AppSettings.FolderPath,"launcher.log"),$"{DateTime.Now:yyyy-MM-dd HH:mm:ss} Version list not downloaded ({url}); using the saved list (serial {cached.Serial}): {ex.GetType().Name}: {Chain(ex)}{Environment.NewLine}");}catch{}
            progress?.Report(new(Loc.T("Offline: using the last verified version list.")+" ("+FallbackReason+")",Stage:LaunchStage.Mod));
        }
        if(cached!=null && manifest.Serial<cached.Serial)
            throw new InvalidDataException("The version list is older than the one this launcher already accepted, so it is refused.");
        Verified=manifest;
        return (manifest,bytes);
    }

    /// <summary>Dev launcher 1.0.3 (Lateralus 2 Dec 2026: End did not see 0.9.10-dev.4 while the server list had it): why the last
    /// ReadManifestAsync used the saved list instead of the server's, or null when the server list was read. Shown in the build bar.</summary>
    public static string? FallbackReason { get; private set; }
    static string Chain(Exception ex){var parts=new List<string>();for(var e=ex;e!=null;e=e.InnerException){var m=e.Message.Trim();if(m.Length>0&&!parts.Contains(m))parts.Add(m);}return string.Join(" → ",parts);}

    /// <summary>The last verified signed list, kept byte for byte so its signature is checked again when it is read.</summary>
    public static string ManifestFile => Path.Combine(CacheRoot,Channel+"-manifest.signed.json");
    /// <summary>True when the last PrepareAsync used the Google Drive mirror because freedomarrow.app could not be reached.</summary>
    public static bool UsedMirror { get; private set; }
    /// <summary>A failure that a blocked or unreachable freedomarrow.app produces (not a bad file or a refused list).</summary>
    static bool NetworkFailure(Exception ex,CancellationToken ct)
    {
        for(var e=ex;e!=null;e=e.InnerException)
            if(e is HttpRequestException || e is System.Security.Authentication.AuthenticationException || e is System.Net.Sockets.SocketException) return true;
        return ex is OperationCanceledException && !ct.IsCancellationRequested;
    }
    public static async Task PrepareAsync(IProgress<LaunchProgress> progress,CancellationToken ct)
    {
        UsedMirror=false;
        try{await PrepareFromAsync(SignedManifest.Url,progress,ct);}
        catch(Exception ex) when(SignedManifest.MirrorUrl!=null && NetworkFailure(ex,ct))
        {
            // Osama 3 Dec 2026: a US player's network answered for freedomarrow.app with a block page. Try the signed Drive copy.
            try{File.AppendAllText(Path.Combine(AppSettings.FolderPath,"launcher.log"),$"{DateTime.Now:yyyy-MM-dd HH:mm:ss} freedomarrow.app failed ({Chain(ex)}); trying the Google Drive mirror{Environment.NewLine}");}catch{}
            progress.Report(new(Loc.T("freedomarrow.app is not reachable from this network; downloading from the Google Drive mirror…"),Stage:LaunchStage.Mod));
            UsedMirror=true;
            await PrepareFromAsync(SignedManifest.MirrorUrl,progress,ct);
        }
    }
    /// <summary>The package with its address in the signed Google Drive list, or null when that list cannot be read or has another file.</summary>
    static async Task<DistributionPackage?> DriveCopyAsync(DistributionPackage p,CancellationToken ct)
    {
        try
        {
            var (list,_)=await ReadManifestAsync(Http,SignedManifest.MirrorUrl!,null,null,ct);
            var same=list.Releases.Select(r=>r.Gameplay).FirstOrDefault(g=>g.Size==p.Size && g.Sha256.Equals(p.Sha256,StringComparison.OrdinalIgnoreCase));
            NetDiagnostics.Append(same==null?"the Google Drive list has no copy of "+p.Filename:"going on with "+p.Filename+" from Google Drive");
            return same==null?null:p with { Url=same.Url };
        }
        catch(Exception ex) when(!ct.IsCancellationRequested){NetDiagnostics.Append("the Google Drive list could not be read: "+NetDiagnostics.Describe(ex));return null;}
    }
    static async Task PrepareFromAsync(string url,IProgress<LaunchProgress> progress,CancellationToken ct)
    {
        progress.Report(new(Loc.T("Checking the Freedom Arrow version list…"),Stage:LaunchStage.Mod));
        Directory.CreateDirectory(CacheRoot);
        var (manifest,envelope)=await ReadManifestAsync(Http,url,ManifestFile,progress,ct);
        var selected=Select(manifest);
        try{await EnsurePackageAsync(selected.Gameplay,Http,CacheRoot,progress,ct);}
        catch(StalledException) when(SignedManifest.MirrorUrl!=null && url!=SignedManifest.MirrorUrl)
        {
            // Every route to our server went silent: the same file (same SHA-256) from Google Drive, going on where it stopped.
            var copy=await DriveCopyAsync(selected.Gameplay,ct);if(copy==null)throw;
            progress.Report(new(Loc.T("freedomarrow.app keeps stalling on this connection; downloading from Google Drive…"),Stage:LaunchStage.Mod));
            await EnsurePackageAsync(copy,Http,CacheRoot,progress,ct);
        }
        // With a file list the Assets files are fetched one by one during install (AssetsIndexInstall); the full pack is not downloaded.
        if(selected.Assets.Index!=null)await EnsureIndexAsync(selected.Assets,Http,CacheRoot,progress,ct);
        else await EnsurePackageAsync(selected.Assets,Http,CacheRoot,progress,ct);
        // Commit the new manifest only once both referenced packages have verified successfully.
        await File.WriteAllBytesAsync(ManifestFile+".tmp",envelope,ct);File.Move(ManifestFile+".tmp",ManifestFile,true);
        Active=selected;
        LastRemoved=PruneCache(CacheRoot,selected);
    }
    /// <summary>Names PruneCache removed in the last PrepareAsync (LauncherService logs them).</summary>
    public static List<string> LastRemoved { get; private set; } = new();

    /// <summary>Lateralus 25 Nov 2026 ("the launchers should be cleaning these files up on their own"; 32 GB in his downloads folder, 30 GB of it
    /// full Models + Music packages that launchers before 1.1.5 kept): after a verified PLAY preparation, deletes every cached package, file list
    /// and partial download that the selected release does not use. Only names this launcher writes are touched ("&lt;sha256&gt;-...bamod",
    /// "&lt;sha256&gt;-...files.json" and their ".part"); the signed list, assets-state.json and anything else stay. Returns the removed names.</summary>
    public static List<string> PruneCache(string cache,DistributionRelease keep)
    {
        var removed=new List<string>();
        if(!Directory.Exists(cache))return removed;
        var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase){keep.Gameplay.Sha256.ToLowerInvariant()+"-"+keep.Gameplay.Filename};
        if(keep.Assets.Index!=null)used.Add(keep.Assets.Index.Sha256.ToLowerInvariant()+"-"+Path.GetFileNameWithoutExtension(keep.Assets.Filename)+".files.json");
        else used.Add(keep.Assets.Sha256.ToLowerInvariant()+"-"+keep.Assets.Filename);
        foreach(var file in Directory.GetFiles(cache))
        {
            var name=Path.GetFileName(file);var bare=name.EndsWith(".part",StringComparison.OrdinalIgnoreCase)?name[..^5]:name;
            if(!Regex.IsMatch(bare,"^[0-9a-fA-F]{64}-.+\\.(bamod|files\\.json)$",RegexOptions.IgnoreCase) || used.Contains(bare))continue;
            try{File.Delete(file);removed.Add(name);}catch(IOException){/* in use: next PLAY */}catch(UnauthorizedAccessException){}
        }
        return removed;
    }
}
