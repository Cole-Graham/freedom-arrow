"""No package goes out with traces of the PC it was made on (Osama 1 Jan 2027: "We need to hide all IP addresses and my personal information", Virgil V962): home folders, names inside a Tailscale network, the names of our machines, hidden notes in pictures, numbers of a home or Tailscale network.
The names of the machines stand in a file on the packing PC, one a line (NAMES), never here: this file is public. No such file, no package.
Every other number of four parts is only listed: most are version numbers.
private_traces.py PACKAGE   lists them and ends with 1. package.py runs it as its last step."""
import re, sys, zipfile
from pathlib import Path
from strip_png_notes import strip
TRACE = re.compile(rb'/home/[a-z][a-z0-9_-]*/[\x21-\x7e]{0,80}|[A-Za-z]:\\{1,2}Users\\{1,2}[A-Za-z0-9_.-]+[\x21-\x7e]{0,80}|[a-z0-9-]+\.[a-z0-9-]+\.ts\.net', re.I)
WORDS = (b'/home/', b':\\users', b'.ts.net')
NAMES = Path.home() / '.config/ba-codex/private-names.txt'
OURS = re.compile(r'(?<![\w./-])work/[\w.-]+(?:/[\w.-]+)*')      # a path in our own work folder


def machine_names():
    names = [l.strip().lower().encode() for l in NAMES.read_text().splitlines() if l.strip()] if NAMES.is_file() else []
    if not names: raise SystemExit(f'STOP: {NAMES} with the names of our machines is missing; the package cannot be checked for them')
    return names


def no_paths(names, read):
    """{name: bytes} of the texts that name a path of our work folder, with only the file name of it left (Virgil V1016)"""
    out = {}
    for n in names:
        if n != 'README.md' and not (n.startswith('UserData/FreedomArrow/') and n.endswith('.json') and '/Native/' not in n): continue
        b = read(n)
        if b'work/' not in b: continue
        t = b.decode(); c = OURS.sub(lambda m: m[0].rsplit('/', 1)[1], t)
        if c != t: out[n] = c.encode()
    return out


def texts(name, b):
    """the bytes, and once more without the zero byte that UTF-16 puts beside each letter: every program, and every other file that has such text"""
    yield b
    if name.endswith(('.dll', '.exe')) or b[:2] in (b'\xff\xfe', b'\xfe\xff') or re.search(rb'(?:[\x20-\x7e]\0){6}|(?:\0[\x20-\x7e]){6}', b[:65536]):
        yield re.sub(rb'([\x20-\x7e])\0', rb'\1', b)
        if b[:2] == b'\xfe\xff' or re.match(rb'(?:\0[\x20-\x7e]){6}', b): yield re.sub(rb'\0([\x20-\x7e])', rb'\1', b)


def traces(package):
    found = []; names = machine_names()
    with zipfile.ZipFile(package) as z:
        for i in z.infolist():
            b = z.read(i); name = i.filename.lower()
            if any(w in name.encode() for w in names): found.append((i.filename, 'the name of a machine in the file name'))
            if name.endswith('.png'):
                if strip(b) != b: found.append((i.filename, 'hidden notes in the picture'))
                continue
            for t in texts(name, b):
                low = t.lower()
                if any(w in low for w in WORDS): found += [(i.filename, m.decode('utf8', 'replace')) for m in set(TRACE.findall(t))]
                found += [(i.filename, 'the name of a machine') for w in names if w in low]
    return sorted(set(found))


NUMBER = re.compile(rb'\.\d{1,3}\.\d{1,3}\.\d{1,3}(?!\d|\.\d)')      # begins at a dot, so that files full of decimal numbers go fast
FIRST = re.compile(rb'(?<![\d.])\d{1,3}$')
LABEL = re.compile(rb'(?:version|\bver|\bv)["\']?\s*[=:(]?\s*["\']?$', re.I)      # a version number: listed, it does not stop the pack
MEDIA = ('.png', '.jpg', '.mp3', '.ogg', '.wav', '.fat', '.fam', '.bundle')


def numbers(package):
    """(numbers of a home, company or Tailscale network, all others), each with its files. 0.x, 127.x and x.0.0.0 are nobody's address."""
    home, other = {}, {}
    with zipfile.ZipFile(package) as z:
        for i in z.infolist():
            name = i.filename.lower()
            if name.endswith(MEDIA): continue
            b = z.read(i)
            for t in (i.filename.encode(), *texts(name, b)):
                for m in NUMBER.finditer(t):
                    head = FIRST.search(t, max(0, m.start()-4), m.start())
                    if not head: continue
                    text = head[0] + m[0]; n = [int(x) for x in text.split(b'.')]
                    if max(n) > 255 or n[0] in (0, 127) or n[1:] == [0, 0, 0]: continue
                    own = n[0] == 10 or n[:2] == [192, 168] or n[0] == 172 and 16 <= n[1] <= 31 or n[0] == 100 and 64 <= n[1] <= 127
                    (home if own and not LABEL.search(t, max(0, head.start()-16), head.start()) else other).setdefault(text.decode(), set()).add(i.filename)
    return home, other


if __name__ == '__main__':
    f = traces(sys.argv[1]); print('PRIVATE TRACES:', f if f else 'none'); home, other = numbers(sys.argv[1])
    print('NUMBERS OF A HOME NETWORK:', home or 'none'); print('other numbers of four parts:', {k: sorted(v)[:3] for k, v in sorted(other.items())} or 'none'); sys.exit(bool(f or home))
