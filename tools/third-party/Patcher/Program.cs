using Mono.Cecil;
using Mono.Cecil.Cil;
// Patcher <Il2CppAssemblies dir> <net6 dir> <FreedomArrow.Runtime.dll> <in.dll> <out.dll>
// BA build 27034064 (1 Dec 2026) removed game members that ArrowQueue, TeamVoice and HudQuick call. Each call to a removed member is pointed at
// FreedomArrow.GameCompat (mod/source/runtime-qa/GameCompat.cs). An instance call becomes a static call that takes the instance as its first
// argument, so the IL stack stays the same. Refuses to write if a removed member is still referenced afterwards.
var (il2, net6, runtime, input, output) = (args[0], args[1], args[2], args[3], args[4]);
var map = new Dictionary<string, string>
{
    ["Il2CppNetworkCommon.RestApi.Models.RestUserInfo Il2CppBrokenArrow.Client.Ecs.GNetwork.Authorization.User.NetworkUserService::GetCurrentUserInfo()"] = "CurrentUserInfo",
    ["Il2CppSystem.Object Il2CppBrokenArrow.Shared.Ecs.Services.Session::GetService(Il2CppSystem.Type)"] = "GetService",
    ["System.Void Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService::CreateLobby(Il2CppNetworkCommon.Enums.LobbyType,Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource,System.Boolean)"] = "CreateLobby",
    ["System.Void Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService::JoinLobbyByInvite(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.LobbyInviteMessage)"] = "JoinLobbyByInvite",
    ["Il2CppBrokenArrow.Client.Ecs.UI.Menu.MapCardsConfig Il2CppBrokenArrow.MissionEditor.Storage.ScenarioDataManager::get__mapCardsConfig()"] = "MapCardsConfig",
};
var res = new DefaultAssemblyResolver(); res.AddSearchDirectory(il2); res.AddSearchDirectory(net6); res.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(runtime)));
var compat = ModuleDefinition.ReadModule(runtime, new ReaderParameters { AssemblyResolver = res }).GetType("FreedomArrow.GameCompat") ?? throw new Exception("FreedomArrow.GameCompat missing");
var m = ModuleDefinition.ReadModule(input, new ReaderParameters { AssemblyResolver = res, ReadWrite = false, InMemory = true });
int n = 0; var hits = new Dictionary<string, int>();
Patch(m);
// Osama 1 Dec 11:4x: FlatIncomeMod carries SteamAvatars.dll as an embedded resource (loaded with LoadRawMelonAssembly), which also calls
// the removed NetworkUserService.GetCurrentUserInfo. Embedded .dll resources are patched the same way and put back under the same name.
foreach (var r in m.Resources.OfType<EmbeddedResource>().Where(r => r.Name.EndsWith(".dll")).ToList())
{
    var inner = ModuleDefinition.ReadModule(new MemoryStream(r.GetResourceData()), new ReaderParameters { AssemblyResolver = res, InMemory = true });
    int before = n; Patch(inner);
    if (n == before) continue;
    var ms = new MemoryStream(); inner.Write(ms);
    m.Resources[m.Resources.IndexOf(r)] = new EmbeddedResource(r.Name, r.Attributes, ms.ToArray());
    Console.WriteLine($"  embedded {r.Name}: {n - before} call(s) rewritten");
}
void Patch(ModuleDefinition m)
{
    foreach (var t in m.GetTypes())
        foreach (var md in t.Methods.Where(x => x.HasBody))
            foreach (var ins in md.Body.Instructions)
                if (ins.Operand is MethodReference mr && map.TryGetValue(mr.FullName, out var shim))
                {
                    var target = compat.Methods.Single(x => x.Name == shim);
                    int want = mr.Parameters.Count + (mr.HasThis ? 1 : 0);   // the shim must take exactly what the old call left on the stack
                    if (!target.IsStatic || target.Parameters.Count != want) throw new Exception($"stack shape: {mr.FullName} (this={mr.HasThis}) vs {target.FullName}");
                    ins.Operand = m.ImportReference(target); ins.OpCode = OpCodes.Call;
                    n++; hits[shim] = hits.GetValueOrDefault(shim) + 1;
                }
    foreach (var mr in m.GetMemberReferences())
        if (map.ContainsKey(mr.FullName) && m.GetTypes().SelectMany(t => t.Methods).Where(x => x.HasBody).SelectMany(x => x.Body.Instructions).Any(i => i.Operand == mr))
            throw new Exception("still referenced: " + mr.FullName);
}
// Lateralus 2 Dec 2026 ("when restricting to China I can still select any deck" / "Fix this as well"): ArrowQueue's LobbySides.One takes a
// single allowed country only when it is RU (1) or US (2), so a China-only (4) or Eurocorp-only (5) team got no deck filter and no
// "deck not allowed" check before Ready. The test `c == 1 || c == 2` becomes `c != 0` (any country but ANY). Exact IL pattern or no write.
foreach (var md in m.GetTypes().Where(t => t.FullName == "ArrowQueue.LobbySides").SelectMany(t => t.Methods).Where(x => x.Name == "One" && x.HasBody))
{
    var I = md.Body.Instructions; int at = -1;
    for (int i = 0; i + 5 < I.Count; i++)
        if (I[i].OpCode == OpCodes.Ldloc_0 && I[i + 1].OpCode == OpCodes.Ldc_I4_1 && I[i + 2].OpCode == OpCodes.Beq_S
            && I[i + 3].OpCode == OpCodes.Ldloc_0 && I[i + 4].OpCode == OpCodes.Ldc_I4_2 && I[i + 5].OpCode == OpCodes.Beq_S
            && I[i + 2].Operand == I[i + 5].Operand) { at = i; break; }
    if (at < 0) throw new Exception("LobbySides.One: RU/US test not found; ArrowQueue changed");
    I[at + 1].OpCode = OpCodes.Ldc_I4_0; I[at + 2].OpCode = OpCodes.Bne_Un_S;
    n++; hits["LobbySides.One any country"] = 1;
}
// BA 1.5.0 replaced the phase message class and changed ScoreKill's arguments.
// Read the new definitions from the selected game so a different API fails at packaging.
using var game = ModuleDefinition.ReadModule(Path.Combine(il2, "Il2CppBrokenArrow.dll"));
if (m.GetType("FlatIncomeMod.CompactScorePanel") is { } panel)
{
    var message = game.GetType("Il2CppBrokenArrow.BrokenArrow.Client.Ecs.UI.HUD.Messages.HudMessage");
    var goals = game.GetType("Il2CppBrokenArrow.Client.Ecs.UI.HUD.GameModes.WarGoals.WarGoalsPanel");
    if (message == null || goals == null ||
        goals.Methods.Single(x => x.Name == "get__message").ReturnType.FullName != message.FullName ||
        message.Methods.Single(x => x.Name == "Show").ReturnType.FullName != "System.Int32" ||
        !message.Methods.Any(x => x.Name == "Hide" && x.Parameters.Count == 1 && x.Parameters[0].ParameterType.FullName == "System.Int32"))
        throw new Exception("Unexpected 1.5 HUD message API");
    // One shared TypeRef covers the hook, panel getter, local variable and Hide call.
    var old = m.GetTypeReferences().Single(x => x.FullName == "Il2CppBrokenArrow.Client.Ecs.UI.HUD.GameModes.WarGoals.WarGoalMessage");
    old.Namespace = message.Namespace;
    old.Name = message.Name;
    var label = panel.Methods.Single(x => x.Name == "Install").Body.Instructions
        .Single(i => i.Operand is string s && s.StartsWith("WarGoalMessage.Show"));
    label.Operand = ((string)label.Operand).Replace("WarGoalMessage.Show", "HudMessage.Show");
    hits["HudMessage"] = 1;
    n++;
}
if (m.GetType("ArrowQueue.MatchStats") is { } stats)
{
    var recorder = game.GetType("Il2CppBrokenArrow.Client.Ecs.BattleSystem.KillHistory.KillHistoryRecorder");
    var score = recorder.Methods.Single(x => x.Name == "ScoreKill");
    if (!score.IsStatic || !score.Parameters.All(x => x.ParameterType.FullName == "System.Int32") ||
        !score.Parameters.Select(x => x.Name).SequenceEqual(new[]{"shooterPlayerUID","killedPlayerUID","shooterUnitUID","killedUnitUID"}))
        throw new Exception("Unexpected ScoreKill signature");
    var lookup = m.ImportReference(compat.Methods.Single(x => x.Name == "HistoryUnit"));
    foreach (var name in new[]{"KillPostfix","KillPostfixLite"})
    {
        var hook = stats.Methods.Single(x => x.Name == name);
        var full = name == "KillPostfix";
        var code = hook.Body.Instructions;
        var shape = full ? "Int32,Int32,Entity,Units&,Entity,Units&" : "Int32,Int32,Entity,Entity";
        if (string.Join(",",hook.Parameters.Select(p => p.ParameterType.Name)) != shape)
            throw new Exception("Unexpected match statistics callback: " + name);
        // Retain the original record format, player IDs, timestamp, cap and error handling.
        // The new mission identifiers already identify instances. They are not ECS handles.
        int keys = 0, types = 0;
        for (int i = 2; i < code.Count; i++)
        {
            if (code[i].OpCode != OpCodes.Call || code[i].Operand is not MethodReference call ||
                call.DeclaringType.FullName != stats.FullName) continue;
            if (call.Name == "Key")
            {
                code[i-1].OpCode = keys++ == 0 ? OpCodes.Ldarg_2 : OpCodes.Ldarg_3;
                code[i-1].Operand = null;
                code[i].OpCode = OpCodes.Conv_I8;
                code[i].Operand = null;
            }
            else if (call.Name == "UnitId" && code[i-1].OpCode == OpCodes.Ldind_Ref)
            {
                code[i-2].OpCode = types++ == 0 ? OpCodes.Ldarg_2 : OpCodes.Ldarg_3;
                code[i-2].Operand = null;
                code[i-1].OpCode = OpCodes.Call;
                code[i-1].Operand = lookup;
            }
        }
        if (keys != 2 || types != (full ? 2 : 0)) throw new Exception("Unexpected stats body: " + name);
        hook.Parameters.Clear();
        for (int i = 0; i < 4; i++)
            hook.Parameters.Add(new ParameterDefinition("__" + i, ParameterAttributes.None, m.TypeSystem.Int32));
        hits[name] = 1;
        n++;
    }
}
m.Write(output);
Console.WriteLine($"{Path.GetFileName(input)}: {n} call(s) rewritten {string.Join(", ", hits.Select(h => h.Key + " x" + h.Value))} -> {output}");
