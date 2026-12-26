using System.Reflection;
using System.Text.Json.Nodes;
using FreedomArrow;
// Hidden cards in dev builds (docs/roster/hidden-units.md): TestSpec.cs with the tables of a build. A release or RC version changes nothing, a "-dev." version shows every unit of the
// specs 26-28 in the Armory and leaves the specs alone, test-spec.json shows both in any version
internal static class HiddenCheck
{
    internal static int Run(string tables)
    {
        int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
        JsonArray Table(string t) => JsonNode.Parse(File.ReadAllText(Path.Combine(tables, t + ".json")))!.AsArray();
        var cards = Table("SpecializationAvailabilitiesJson"); var file = new JsonObject(); foreach (var r in cards) if (r != null) file[r["Id"]!.ToString()] = r.DeepClone();
        var root = Directory.CreateTempSubdirectory("fa-hidden-").FullName; Directory.CreateDirectory(Path.Combine(root, "constants")); File.WriteAllText(Path.Combine(root, "constants", "specialization_availabilities.json"), file.ToJsonString());
        var want = cards.Where(r => r != null && r["SpecializationId"]!.GetValue<int>() is 26 or 27 or 28).Select(r => r!["UnitId"]!.GetValue<int>()).ToHashSet(); Check("the specs 26-28 have cards", want.Count > 0);
        (HashSet<int> shown, bool rest, int specs) Load(string version)
        {
            typeof(TestSpec).GetField("show", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, null);
            JsonArray units = Table("Units"), old = Table("Units"), specs = Table("SpecializationsJson"), oldSpecs = Table("SpecializationsJson"); TestSpec.ApplyUnits(units, root, version); TestSpec.Apply(specs, root); var shown = new HashSet<int>(); bool rest = true;
            for (int i = 0; i < units.Count; i++)
            {
                if (JsonNode.DeepEquals(units[i], old[i])) continue;
                shown.Add(units[i]!["Id"]!.GetValue<int>()); old[i]!["DisplayInArmory"] = true; rest &= JsonNode.DeepEquals(units[i], old[i]);
            }
            return (shown, rest, Enumerable.Range(0, specs.Count).Count(i => !JsonNode.DeepEquals(specs[i], oldSpecs[i])));
        }
        foreach (var v in new[] { "0.9.16", "0.9.15b", "0.9.16-rc.1", "" }) { var (shown, _, specs) = Load(v); Check($"'{v}': nothing changes", shown.Count == 0 && specs == 0); Check($"'{v}': no stat card shows", TestSpec.Why(root, v) == null); }
        foreach (var v in new[] { "0.9.16-dev.9", "0.10.0-dev.1" }) { var (shown, rest, specs) = Load(v); Check($"{v}: the {want.Count} hidden units show, only they", shown.SetEquals(want)); Check($"{v}: nothing else in their rows", rest); Check($"{v}: the specs stay hidden", specs == 0); Check($"{v}: the stat cards show", TestSpec.Why(root, v) != null); }
        File.WriteAllText(Path.Combine(root, "test-spec.json"), "{\"show\": true}");
        foreach (var v in new[] { "0.9.16", "0.9.16-dev.9" }) { var (shown, _, specs) = Load(v); Check($"{v} with test-spec.json: units and specs show", shown.SetEquals(want) && specs == 3); Check($"{v} with test-spec.json: the stat cards show", TestSpec.Why(root, v) == "test-spec.json"); }
        Directory.Delete(root, true); Console.WriteLine($"hidden-test: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
    }
}
