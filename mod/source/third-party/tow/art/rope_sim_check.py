#!/usr/bin/env python3
"""A check of the tow rope's motion outside the game: Chain.cs's Step / Lengths for the cable look, line for line
in Python (keep the two in step when Chain.cs changes). Prints, for typical cases at 30 / 60 / 144 frames a second:
the highest point (the hooks are at 0.9 m), the sharpest bend, the bend where the rope leaves an eye's socket, how
far a stretch is off its length, the sideways arc, when the rope last moved fast, and its speed at the end.
Run: python3 rope_sim_check.py
"""
import math

LIE, NODE_STEP, PASSES, G, CALM, GRIP = 0.05, 0.3, 10, 9.81, 1.5, 0.35
BEND, LEAN, END_ROOM = 0.94, 0.04, 0.60


def sub(a, b): return [a[k] - b[k] for k in range(3)]
def add(a, b): return [a[k] + b[k] for k in range(3)]
def mul(a, f): return [x * f for x in a]
def ln(a): return math.sqrt(sum(x * x for x in a))


def across(a, b):
    d = sub(b, a)
    c = [d[2], 0.0, -d[0]]                     # cross(up, d)
    length = ln(c)
    return [x / length for x in c] if length * length > 1e-4 else [1.0, 0.0, 0.0]


def share(i, n, seg, end):
    return 0.0 if i <= 0 else 1.0 if i >= n - 1 else (end + (i - 1) * seg) / (2 * end + (n - 3) * seg)


def lengths(P, Prev, seg, end, drag):
    n = len(P)
    for i in range(n - 1):
        d = sub(P[i + 1], P[i]); L = ln(d)
        if L < 1e-4: continue
        fix = mul(d, (L - (end if i in (0, n - 2) else seg)) / L)
        if i == 0: P[1] = sub(P[1], fix)
        elif i == n - 2: P[i] = add(P[i], fix)
        else: P[i] = add(P[i], mul(fix, .5)); P[i + 1] = sub(P[i + 1], mul(fix, .5))
    for i in range(n - 2):
        socket = i in (0, n - 3)
        least = ((end if i == 0 else seg) + (end if i == n - 3 else seg)) * (0.985 if socket else BEND)
        d = sub(P[i + 2], P[i]); L = ln(d)
        if L >= least or L < 1e-4: continue
        fix = mul(d, (L - least) / L * (1.0 if socket else 0.5))
        if i == 0: P[2] = sub(P[2], fix)
        elif i == n - 3: P[i] = add(P[i], fix)
        else: P[i] = add(P[i], mul(fix, .5)); P[i + 2] = sub(P[i + 2], mul(fix, .5))
    for i in range(1, n - 1):
        if P[i][1] >= LIE: continue
        P[i][1] = LIE
        if not drag: continue
        q = Prev[i]; q[0] += (P[i][0] - q[0]) * GRIP; q[2] += (P[i][2] - q[2]) * GRIP; q[1] = LIE


class Sim:
    def __init__(self, rope):
        self.rope = rope
        self.n = max(6, min(64, max(1, math.ceil((rope - 2 * END_ROOM) / NODE_STEP)) + 3))
        self.fresh = True

    def step(self, a, b, dt):
        n = self.n; span = ln(sub(b, a)); full = max(self.rope, span)
        end = min(END_ROOM, full * 0.25); seg = (full - 2 * end) / (n - 3); ac = across(a, b)
        self.seg, self.end = seg, end
        if self.fresh:
            self.fresh = False
            spare = max(0.0, self.rope - span); sag = math.sqrt(0.375 * span * spare); side = 0.0
            deep = max(0.05, min(a[1], b[1]) - LIE)
            if sag > deep:
                fits = deep * deep / (0.375 * span) if span > 0.01 else 0.0
                side = math.sqrt(0.375 * max(span, 0.5) * max(0.0, spare - fits)); sag = deep
            self.P = []
            for i in range(n):
                t = share(i, n, seg, end); bow = 4 * t * (1 - t)
                p = add([a[k] + (b[k] - a[k]) * t for k in range(3)], mul(ac, side * bow)); p[1] -= sag * bow
                if 0 < i < n - 1 and p[1] < LIE: p[1] = LIE
                self.P.append(p)
            self.P[0] = list(a); self.P[-1] = list(b)
            for _ in range(60): lengths(self.P, None, seg, end, False)
            self.Prev = [list(p) for p in self.P]
        self.P[0] = list(a); self.P[-1] = list(b)
        steps = 2 if dt > 0.02 else 1; h = dt / steps; fall = G * h * h; keep = math.exp(-CALM * h); lean = mul(ac, fall * LEAN)
        for _ in range(steps):
            for i in range(1, n - 1):
                v = mul(sub(self.P[i], self.Prev[i]), keep); self.Prev[i] = list(self.P[i])
                self.P[i] = add(add(self.P[i], v), lean); self.P[i][1] -= fall
            for _ in range(PASSES): lengths(self.P, self.Prev, seg, end, True)
        return h

    def angle(self, i):
        u = sub(self.P[i], self.P[i - 1]); w = sub(self.P[i + 1], self.P[i])
        c = sum(u[k] * w[k] for k in range(3)) / max(1e-9, ln(u) * ln(w))
        return math.degrees(math.acos(max(-1.0, min(1.0, c))))


def case(name, gap_at, fps, secs, rope=6.0):
    s = Sim(rope); dt = 1.0 / fps
    peak = bend = sock = off = 0.0; last_fast = 0.0; speed = 0.0; nan = False
    for f in range(int(secs * fps)):
        t = f / fps
        h = s.step([0, 0.9, 0], [gap_at(t), 0.9, 0], dt)
        if any(math.isnan(x) for p in s.P for x in p): nan = True; break
        n = s.n
        speed = max(ln(sub(s.P[i], s.Prev[i])) for i in range(1, n - 1)) / h
        peak = max(peak, max(p[1] for p in s.P))
        bend = max(bend, max(s.angle(i) for i in range(2, n - 2)) if n > 4 else 0.0)
        sock = max(sock, s.angle(1), s.angle(n - 2))
        off = max(off, max(abs(ln(sub(s.P[i + 1], s.P[i])) / s.seg - 1) for i in range(1, n - 2)), abs(ln(sub(s.P[1], s.P[0])) / s.end - 1))
        if speed > 0.3: last_fast = t
    side = max(abs(p[2]) for p in s.P)
    print(f"{name:32s} {fps:3d} fps: top {peak:.2f} m, bend {bend:4.1f}°, at socket {sock:4.1f}°, length off {off * 100:4.1f} %, "
          f"side arc {side:.2f} m, last fast {last_fast:4.1f}/{secs} s, end speed {speed:.2f} m/s{'  NaN!' if nan else ''}")


if __name__ == "__main__":
    for fps in (60, 144, 30):
        case("slack from the start, gap 3.0", lambda t: 3.0, fps, 10)
        case("slack from the start, gap 1.0", lambda t: 1.0, fps, 10)
        case("taut 6.0, standing", lambda t: 6.0, fps, 6)
        case("taut, then the tower backs to 2.5", lambda t: 6.0 if t < 2 else max(2.5, 6.0 - 3.0 * (t - 2)), fps, 14)
        case("back and forth 3..6", lambda t: 4.5 + 1.5 * math.sin(t * 2.0), fps, 14)
        case("pulled longer than it is: 7.5", lambda t: 7.5, fps, 4)
        case("short rope 2 m, gap 1.5", lambda t: 1.5, fps, 6, rope=2.0)
