#!/usr/bin/env bash
# duel.sh [GIT_REF] [N]: this working copy's battle groups against those of GIT_REF (default gameplay/0.9.15), N matches on each map (default 20, about 2 min)
set -e; H=$(cd "$(dirname "$0")" && pwd); R=$(cd "$H/../../.." && pwd); REF=${1:-gameplay/0.9.15}; T=$(mktemp -d /tmp/ai-duel-XXXX); trap 'rm -rf "$T"' EXIT
cp "$H/Duel.cs" "$H/../zones.json" "$R"/mod/source/runtime-qa/{AiOps,AiMarks,AiRules}.cs "$T/"
git -C "$R" show "$REF:mod/source/runtime-qa/AiOps.cs" | python3 -c "
import sys;p=sys.stdin.read();q=p[:p.index('internal enum OpsKind')]+p[p.index('internal sealed class BattleGroup'):]
print(q.replace('BattleGroup','BattleGroupPrev').replace('static class AiOps','static class AiOpsPrev').replace('AiOps.','AiOpsPrev.').replace('OpsCommand','OpsCommandPrev'))" > "$T/Prev.cs"
printf '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><InvariantGlobalization>true</InvariantGlobalization><NoWarn>CS0649;CS0219;CS0168</NoWarn></PropertyGroup></Project>' > "$T/duel.csproj"
DN=$(ls -d /nix/store/*-dotnet-sdk-8.0.4*/bin 2>/dev/null | head -1); cd "$T"; nice ${DN:+$DN/}dotnet run -c Release -- "${2:-20}"
