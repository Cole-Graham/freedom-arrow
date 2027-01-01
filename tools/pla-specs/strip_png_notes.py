"""Takes the hidden notes out of pictures (PNG text, EXIF and time chunks: Blender and editors write the file path and the PC's user name into them). The picture itself stays as it is.
strip_png_notes.py [--check] FOLDER...   --check only lists, and ends with 1 when it finds one (Osama 1 Jan 2027, "hide ... my personal information", Virgil V962)"""
import struct, sys
from pathlib import Path
NOTES = {b'tEXt', b'zTXt', b'iTXt', b'eXIf', b'tIME'}


def strip(b):
    if b[:8] != b'\x89PNG\r\n\x1a\n': return b
    out, o = [b[:8]], 8
    while o + 12 <= len(b):
        n, k = struct.unpack('>I4s', b[o:o+8])
        if k not in NOTES: out.append(b[o:o+12+n])
        o += 12 + n
        if k == b'IEND': break
    return b''.join(out)


if __name__ == '__main__':
    check = '--check' in sys.argv; found = [(f, s) for d in sys.argv[1:] if d != '--check' for f in sorted(Path(d).rglob('*.png')) if (s := strip(b := f.read_bytes())) != b]
    for f, s in found:
        if not check: f.write_bytes(s)
    print(f'{len(found)} pictures {"with" if check else "without their"} hidden notes', *[str(f) for f, _ in found[:5]], sep='\n  ')
    sys.exit(bool(found) and check)
