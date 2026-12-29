#!/usr/bin/env bash
# general.sh [matches per map] [map text, comma list] [none|general|script] [parallel] [first seed] [-v]: start tools/ai-general/bridge.py first
set -e; H=$(cd "$(dirname "$0")" && pwd); R=$(cd "$H/../../.." && pwd); T=$(mktemp -d /tmp/ai-general-XXXX); trap 'rm -rf "$T"' EXIT; cp "$H/GeneralSim.cs" "$H/../zones.json" "$R"/mod/source/runtime-qa/{AiOps,AiForces,AiMarks,AiGeneral,AiBuy,AiDeck,AiFacts,AiPicture,AiClass,AiTune,AiDirect,AiRules,AiLanes,AiPlaneRules,AiWord}.cs "$T/"
cat > "$T/Stubs.cs" <<'S'
namespace MelonLoader { internal static class MelonLogger { public static void Msg(string s) { } public static void Warning(string s) { } } }
namespace FreedomArrow { internal static class SpaagWeapons { internal static bool Listed(int id) => false; } }
S
printf '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><InvariantGlobalization>true</InvariantGlobalization></PropertyGroup></Project>' > "$T/general.csproj"
DN=$(ls -d /nix/store/*-dotnet-sdk-8.0.4*/bin 2>/dev/null | head -1); cd "$T"; nice ${DN:+$DN/}dotnet run -c Release -- "$@"
