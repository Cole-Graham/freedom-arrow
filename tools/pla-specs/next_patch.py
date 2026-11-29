"""Content queued for the next patch, 0.9.9 (Osama 29 Nov 2026 01:4x PST, thread 1572407822849810463: "add the units to china for the next patch
(9.9 dev builds)"; 01:3x on the ZSD-05 HJ-10 price: "I guess thats for next patch"). Sections that use on() load in every 0.9.9 build or later
(0.9.9-dev.N, 0.9.9-rc.N, 0.9.9) and never in a 0.9.8 build (0.9.8-rc.N, 0.9.8, 0.9.8b). Sections that add rows stay last in their scope, so
skipping them moves no other row ID."""
import re

FIRST = (0, 9, 9)


def on(version):
    m = re.match(r'(\d+)\.(\d+)\.(\d+)', version)
    assert m, version
    return tuple(map(int, m.groups())) >= FIRST
