#!/usr/bin/env bash
# The game's way to our lobby server against faked filters (Osama 1 Jan 2027, order V958): the shipped FAArrowQueue.dll with its own connect loop, our FaSite.cs and
# FaRoute.cs, on .NET 6, in a network of its own (unshare; nothing leaves the PC). Every address is a local server with a certificate of a test authority.
# Needs: PY (python with cryptography), SDK (dotnet 8 sdk), RT (the dotnet of a .NET 6 runtime), SSL (folder with libssl.so.3), ML (MelonLoader/net6 of a game copy), DLL (FAArrowQueue.dll of a package); RUNTIME (our built FreedomArrow.Runtime.dll, for T7).
# Needs tc (iproute2) for the slow lines. Takes about 6 minutes. Read: CONNECTED and its time, "20 of 20", and no "CRASH" or "WRONG" line. Every case runs .NET's own client beside ours: ours may never be worse.
set -eu; export PY RT SSL ML RUNTIME="${RUNTIME:-}"; here=$(cd "$(dirname "$0")" && pwd); w=$(mktemp -d); trap 'rm -rf "$w"' EXIT
cp "$here"/{certs.py,server.py,inside.sh,lab.csproj,Program.cs} "$w"; cp "$DLL" "$w/FAArrowQueue.dll"; cd "$w"; "$PY" certs.py
"$SDK" build lab.csproj -c Release -o out -p:Src="$here/../../mod/source/runtime-qa" -p:ML="$ML" --nologo -v q | grep -E "error|Warn" || true
c(){ unshare -rnm bash inside.sh "$@" 2>&1 || true; }
echo "######## WITHOUT FaRoute (one address)"
c "main blocked, before" block ok ok before 12 0
c "IPv6 swallows packets, before" ok ok ok before 14 0 v6
echo "######## WITH FaRoute, the third place empty, as players get it"
c "1 main fine" ok ok - ai 15 0
c "2 main blocked" block ok - ai 15 0
c "3 both blocked for good: card text, retries go on" block block - ai 20 0
c "4 both blocked, free again after 12 s, no restart" block:12 block:12 - ai 40 0
c "5 IPv6 swallows packets" ok ok - ai 15 0 v6
c "6 IPv6 swallows packets and main blocked" block ok - ai 20 0 v6
c "7 filter answers with a false certificate" wrong ok - ai 15 0
c "8 main takes the call and never answers" silent ok - ai 20 0
c "9 socket opens, server line never comes" nohello ok - ai 30 0
c "10 main gives 502" 502 ok - ai 15 0
c "11 main blocked, ArrowQueue renews its connection every 6 KB" block fat - ai 15 12
c "12 false certificate on both: never accepted" wrong wrong - ai 9 0
c "13 both silent" silent silent - ai 24 0
echo "######## WITH FaRoute, the faults TARS found (#916, #919, #922, #924)"
c "T1 a slow IPv6 line that works, IPv4 broken, second blocked" refuse block - ai 12 0 healthy6
V6=ok STICKY=1 c "T2 IPv4 had won before, now it is broken and IPv6 is fast" refuse block - ai 12 0 healthy6
V6=ok c "T3 a fast IPv6 line that works, IPv4 broken" refuse block - ai 12 0 healthy6
c "T4 main breaks at the player's hello" losthello ok - ai 12 0
c "T5 both break at the player's hello" losthello losthello - ai 14 0
c "T6 the server itself says no to the hello: no change of address" bound ok - ai 9 0
PREFER4=1 V6=refuse c "T8 the PC prefers IPv4, IPv6 opens and breaks at TLS" ok ok - ai 12 0 healthy6
PREFER4=1 V6=wrong c "T9 the PC prefers IPv4, IPv6 has a false certificate" ok ok - ai 12 0 healthy6
PREFER4=1 V6=wrong SLOW4=600 c "T10 the same, IPv4 opens after 0.6 s" ok ok - ai 12 0 healthy6
V6=wrong SLOW4=600 c "T11 the PC prefers IPv6, false certificate there, IPv4 opens after 0.6 s" ok ok - ai 12 0 healthy6
PREFER4=1 V6=wrong SLOW4=3400 c "T12 the PC prefers IPv4, false certificate on IPv6, IPv4 opens after 3.4 s" ok ok - ai 12 0 healthy6
V6=refuse SLOW4=5000 c "T13 the PC prefers IPv6, it breaks at TLS, IPv4 opens after 5 s" ok ok - ai 12 0 healthy6
V6=wrong c "T14 three addresses: the first refuses the socket, the second is good, the third has a false certificate" ok ok - ai 12 0 three6
V6=502 c "T15 three addresses: the first refuses the socket, the second is good, the third gives 502" ok ok - ai 12 0 three6
V6=ok c "T16 three addresses: the first refuses the socket, the others are good" ok ok - ai 12 0 three6
V6=wrong c "T17 IPv6 swallows packets, IPv4 wins the lobby, a second IPv4 address has a false certificate" ok ok - ai 15 0 two4
if [ -n "${RUNTIME:-}" ]; then echo "== T7 settings of ArrowQueue: what is ours"; "$RT" out/lab.dll settings; fi
echo "######## WITH FaRoute, the third place filled with a bare IP number"
c "14 main fine" ok ok ok ai 15 0 - third
c "15 main and second blocked" block block ok ai 15 0 - third
c "16 main and second blocked, false certificate for the number" block block wrong ai 9 0 - third
c "17 all silent" silent silent silent ai 34 0 - third
echo DONE
