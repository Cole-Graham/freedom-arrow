using FreedomArrow;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
int checks=0;
void Check(bool value){if(!value)throw new Exception("Identity test failed");checks++;}
Check(BuildIdentity.ResolveLabel("4","4",4,"PLA TEST Build 4")=="PLA TEST Build 4");
foreach(var values in new[]{new[]{"1","4","4","PLA TEST Build 4"},new[]{"4","3","4","PLA TEST Build 4"},new[]{"4","4","3","PLA TEST Build 4"},new[]{"4","4","4","Freedom Arrow 1"},new[]{"0","0","0","PLA TEST Build 0"}}){bool refused=false;try{BuildIdentity.ResolveLabel(values[0],values[1],int.Parse(values[2]),values[3]);}catch(InvalidDataException){refused=true;}Check(refused);}
string root=Path.Combine(Path.GetTempPath(),"pla-identity-"+Guid.NewGuid());Directory.CreateDirectory(Path.Combine(root,"UserData"));
try{string f=Path.Combine(root,"UserData","helmet.fas");File.WriteAllText(f,"new helmet");var hashes=new JsonObject{["UserData/helmet.fas"]=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))).ToLowerInvariant()};Check(PayloadVerifier.Verify(root,hashes)==1);File.WriteAllText(f,"old helmet");bool refused=false;try{PayloadVerifier.Verify(root,hashes);}catch(InvalidDataException){refused=true;}Check(refused);}finally{Directory.Delete(root,true);}
Console.WriteLine($"PASS: {checks} checks; mixed build metadata and stale helmet files refused");

foreach(int uid in new[]{901}.Concat(Enumerable.Range(985,43)))Check(FAModels.InfantryBodyIdentity.IsSupported(uid));
foreach(int uid in new[]{-1,0,900,902,984,1028,32768})Check(!FAModels.InfantryBodyIdentity.IsSupported(uid));
Console.WriteLine("PASS: all 44 intended body IDs accepted; adjacent IDs rejected");

foreach(int uid in new[]{1108,1109})Check(FAModels.InfantryBodyIdentity.IsSupported(uid));
foreach(int uid in new[]{1107,1110})Check(!FAModels.InfantryBodyIdentity.IsSupported(uid));

string bodyDir=Path.Combine(Path.GetTempPath(),"battle-body-test-"+Guid.NewGuid());
Directory.CreateDirectory(bodyDir);
try {
    var selector=new FAModels.BattleBodies();
    foreach(var prefix in new[]{"pla2_regular_woodland_", "PLA_lod_", "bd_jp_", "roc_"}) {
        var files=Enumerable.Range(0,3).Select(i=>prefix+i+".fas").ToArray();
        foreach(string file in files.Take(2)) File.WriteAllText(Path.Combine(bodyDir,"battle_"+file),"");
        selector.Register(bodyDir,files);
        foreach(string file in files) Check(selector.Select(file,true)==file);
        File.WriteAllText(Path.Combine(bodyDir,"battle_"+files[2]),"");
        selector.Register(bodyDir,files);
        foreach(string file in files) {
            Check(selector.Select(file,false)==file);
            Check(selector.Select(file,true)==(prefix.StartsWith("pla",StringComparison.OrdinalIgnoreCase)?"battle_"+file:file));
        }
    }
    Check(selector.Count==6);
    selector.Clear();
    Check(selector.Count==0);
    Console.WriteLine($"PASS {checks} checks including Arsenal, battle, missing detail levels and other factions");
} finally {Directory.Delete(bodyDir,true);}
