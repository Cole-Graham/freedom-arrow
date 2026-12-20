// Crunch for the download (Lateralus 20 Dec 2026, #roc: "crunch-compression for the download, but still set limits based on in-memory size").
// Rewrites the .fat files named in FA_CRUNCH_DIR/list.txt (lines: file name, tab, 28 or 29, tab, n for a normal map) with Unity's own
// crunch compressor: TextureFormat DXT1Crunched (28) or DXT5Crunched (29), every mip level, quality FA_CRUNCH_Q (default 100).
// A normal map (BC5: x in red, y in green) is written as the game's own normal maps are: x in alpha, y in green.
// The list comes from tools/native-models/arsenal_budget.py fit --crunch-list; crunch.sh runs this on Vengeance.
using System; using System.IO; using System.Diagnostics; using UnityEngine; using UnityEditor;
namespace FANative {
public static class FACrunch {
    public static void Run() {
        var dir = Environment.GetEnvironmentVariable("FA_CRUNCH_DIR"); int q = int.TryParse(Environment.GetEnvironmentVariable("FA_CRUNCH_Q"), out var v) ? v : 100;
        var log = new System.Text.StringBuilder(); int done = 0, skipped = 0, failed = 0; long before = 0, after = 0; var all = Stopwatch.StartNew();
        foreach (var line in File.ReadAllLines(Path.Combine(dir, "list.txt"))) {
            var c = line.Split('\t'); if (c.Length < 2) continue; var f = Path.Combine(dir, c[0]);
            try {
                int w, h, fmt, mips, lin, n; byte[] data;
                using (var br = new BinaryReader(File.OpenRead(f))) {
                    if (new string(br.ReadChars(4)) != "FAT1") throw new Exception("not a FAT1 file");
                    w = br.ReadInt32(); h = br.ReadInt32(); fmt = br.ReadInt32(); mips = br.ReadInt32(); lin = br.ReadInt32(); n = br.ReadInt32(); data = br.ReadBytes(n);
                }
                if (fmt == 28 || fmt == 29) { skipped++; continue; }
                var tf = c[1] == "28" ? TextureFormat.DXT1Crunched : TextureFormat.DXT5Crunched;
                var src = new Texture2D(w, h, (TextureFormat)fmt, mips, lin != 0); src.LoadRawTextureData(data); src.Apply(false, false);
                var px = src.GetPixels32(0); UnityEngine.Object.DestroyImmediate(src);
                if (fmt == 27) for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, px[i].g, 255, px[i].r);
                var raw = new Texture2D(w, h, TextureFormat.RGBA32, true, lin != 0); raw.SetPixels32(px); raw.Apply(true, false);
                EditorUtility.CompressTexture(raw, tf, q);
                if (raw.format != tf) throw new Exception("compressor gave " + raw.format);
                var o = raw.GetRawTextureData(); int m = raw.mipmapCount; UnityEngine.Object.DestroyImmediate(raw);
                using (var bw = new BinaryWriter(File.Create(f + ".tmp"))) {
                    bw.Write(new[] { (byte)'F', (byte)'A', (byte)'T', (byte)'1' }); bw.Write(w); bw.Write(h); bw.Write((int)tf); bw.Write(m); bw.Write(lin); bw.Write(o.Length); bw.Write(o);
                }
                File.Delete(f); File.Move(f + ".tmp", f); done++; before += 28 + n; after += 28 + o.Length;
                log.AppendLine($"{c[0]}\t{w}x{h}\t{(TextureFormat)fmt} {28 + n}\t{tf} {28 + o.Length}\t{m} mips");
            } catch (Exception e) { failed++; log.AppendLine($"{c[0]}\tFAILED {e.Message}"); }
            if ((done + failed) % 50 == 0) File.WriteAllText(Path.Combine(dir, "crunch.log"), log.ToString());
        }
        log.AppendLine($"DONE crunched {done}, already crunched {skipped}, failed {failed}, {before} -> {after} bytes, quality {q}, {all.Elapsed.TotalSeconds:F0} s");
        File.WriteAllText(Path.Combine(dir, "crunch.log"), log.ToString());
        if (failed > 0) EditorApplication.Exit(3);
    }
}
}
