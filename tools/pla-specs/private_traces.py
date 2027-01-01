"""No package goes out with traces of the PC it was made on (Osama 1 Jan 2027: "We need to hide all IP addresses and my personal information", Virgil V962): home folders, names inside a Tailscale network, hidden notes in pictures.
private_traces.py PACKAGE   lists them and ends with 1. package.py runs it as its last step."""
import re, sys, zipfile
from strip_png_notes import strip
TRACE = re.compile(rb'/home/[a-z][a-z0-9_-]*/[\x21-\x7e]{0,80}|[A-Za-z]:\\{1,2}Users\\{1,2}[A-Za-z0-9_.-]+[\x21-\x7e]{0,80}|[a-z0-9-]+\.[a-z0-9-]+\.ts\.net', re.I)
WORDS = (b'/home/', b':\\users', b'.ts.net')


def traces(package):
    found = []
    with zipfile.ZipFile(package) as z:
        for i in z.infolist():
            b = z.read(i); name = i.filename.lower()
            if name.endswith('.png'):
                if strip(b) != b: found.append((i.filename, 'hidden notes in the picture'))
                continue
            # a text in a DLL stands with a zero byte after each letter
            for t in (b, re.sub(rb'([\x20-\x7e])\0', rb'\1', b)) if name.endswith(('.dll', '.exe')) else (b,):
                low = t.lower()
                if any(w in low for w in WORDS): found += [(i.filename, m.decode('utf8', 'replace')) for m in set(TRACE.findall(t))]
    return sorted(set(found))


if __name__ == '__main__':
    f = traces(sys.argv[1]); print('PRIVATE TRACES:', f if f else 'none'); sys.exit(bool(f))
