# in a network of its own: hosts file for the three names, our test authority, then one case. $1 case name, $2-4 server modes, $5 program mode, $6 wait, $7 stay, $9 third = the third place is filled. $8 healthy6 = main has a working IPv6 address (V6: its mode), v6 = main and the second also have an IPv6 address that swallows packets
for d in /var/run/nscd /run/nscd; do [ -d $d ] && mount -t tmpfs t $d 2>/dev/null; done; printf "hosts: files\n" > nss; mount --bind nss $(readlink -f /etc/nsswitch.conf)
# PREFER4=1: a PC that puts IPv4 before IPv6 (else the order of the system, IPv6 first)
[ -n "${PREFER4:-}" ] && printf "precedence ::ffff:0:0/96 100\nprecedence ::/0 10\n" > gai || : > gai; mount --bind gai $(readlink -f /etc/gai.conf) || { echo "CRASH: no gai.conf to put the order into"; exit 1; }
{ echo "127.0.0.1 localhost"; [ "$8" = v6 ] && for n in freedomarrow.app fa-mirror.freedomarrow.workers.dev; do echo "2001:db8:1::5 $n"; done; [ "$8" = healthy6 ] && echo "::1 freedomarrow.app"; echo "127.0.0.11 freedomarrow.app"; echo "127.0.0.12 fa-mirror.freedomarrow.workers.dev"; } > hosts; mount --bind hosts $(readlink -f /etc/hosts)
ip link set lo up; ip addr add 198.51.100.7/32 dev lo; ip link add d0 type veth peer name d1; ip link set d1 up; ip link set d0 arp off up; ip -6 addr add 2001:db8:1::2/64 dev d0 nodad
export MODE=$8; mkfifo p.$$; $PY server.py $2 $3 $4 < p.$$ & exec 9> p.$$; sleep .6; echo "== $1  [$2 $3 $4]"
SSL_CERT_FILE=$PWD/ca.pem LD_LIBRARY_PATH=$SSL $RT out/lab.dll $5 $6 $7 $9; exec 9>&-; wait; rm -f p.$$
