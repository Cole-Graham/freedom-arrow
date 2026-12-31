#!/usr/bin/env bash
# ipv6.sh DOTNET BIN: the check of Core/GameConnection.cs in a network of its own (unshare, no root): fa.test has an IPv6 and an IPv4 address.
# 1. IPv6 swallows every packet (as on the PC of 30 Dec 2026), IPv4 answers; 2. both answer; 3. IPv4 only; 4. nothing answers.
[ -n "$IN_NS" ] || { cd "$(dirname "$0")"; IN_NS=1 exec unshare -rnm bash ipv6.sh "$1" "$(realpath "$2")"; }
t=$(mktemp -d); mount -t tmpfs t /run/nscd 2>/dev/null; echo "hosts: files" > $t/nss; mount --bind $t/nss "$(readlink -f /etc/nsswitch.conf)"; touch $t/hosts; mount --bind $t/hosts "$(readlink -f /etc/hosts)"
ip link set lo up; ip link add d0 type dummy; ip link set d0 arp off up; ip -6 addr add 2001:db8:1::2/64 dev d0 nodad
cat > $t/s.py <<'P'
import http.server,socket,sys
class H(http.server.BaseHTTPRequestHandler):
    def do_GET(s): s.send_response(400); s.send_header('Content-Length','0'); s.end_headers()
    def log_message(s,*a): pass
class S(http.server.ThreadingHTTPServer): address_family=socket.AF_INET6 if ':' in sys.argv[1] else socket.AF_INET
S((sys.argv[1],8099),H).serve_forever()
P
python3 $t/s.py 127.0.0.1 & a=$!; python3 $t/s.py 2001:db8:1::2 & b=$!; sleep 1
go() { printf "$2" > $t/hosts; echo "== $1"; HOME=$t XDG_CONFIG_HOME=$t DOTNET_NOLOGO=1 "$dn" "$bin/LauncherRouteTests.dll" game-server http://fa.test:8099/hubs/game $3; }
dn=$1; bin=$2
go "IPv6 gives no answer" "2001:db8:1::5 fa.test\n127.0.0.1 fa.test\n" yes
go "both answer" "2001:db8:1::2 fa.test\n127.0.0.1 fa.test\n" no
go "IPv4 only" "127.0.0.1 fa.test\n" no
go "nothing answers" "2001:db8:1::5 fa.test\n127.0.0.9 fa.test\n" no
kill $a $b; rm -rf $t
