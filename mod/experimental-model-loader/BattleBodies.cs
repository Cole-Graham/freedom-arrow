namespace FAModels;

// Register complete PLA sets at startup. Legacy model packs keep the original files.
// A low quality setting alone must never select a different Arsenal mesh.
internal sealed class BattleBodies
{
    readonly Dictionary<string, string> files = new(StringComparer.Ordinal);
    internal int Count => files.Count;
    internal void Clear() => files.Clear();

    internal void Register(string directory, string[] lods)
    {
        if (lods.Length != 3 || files.ContainsKey(lods[0])) return;
        foreach (var file in lods)
        {
            if (!(file.StartsWith("pla2_", StringComparison.Ordinal) ||
                  file.StartsWith("PLA_lod_", StringComparison.Ordinal)) ||
                Path.GetFileName(file) != file ||
                !File.Exists(Path.Combine(directory, "battle_" + file))) return;
        }
        foreach (var file in lods) files[file] = "battle_" + file;
    }

    internal string Select(string file, bool inBattle) =>
        inBattle && files.TryGetValue(file, out var other) ? other : file;
}
