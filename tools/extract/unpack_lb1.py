"""Unpack LastBibleTestament scratchpad JAR archives (0.jar - 6.jar) and scan for Japanese text.

Usage:
    python tools/extract/unpack_lb1.py
"""
import glob
import os
import struct
import sys
import zipfile

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BASE = os.path.join(ROOT, "extracted", "LastBibleTestament", "scratchpad")
OUT = os.path.join(ROOT, "extracted", "LastBibleTestament", "unpacked")


def sjis_sample(data, limit=2):
    """Return a short preview of Shift-JIS Japanese text if present."""
    hits = []
    i = 0
    while i < len(data) - 1 and len(hits) < limit:
        b = data[i]
        if (0x81 <= b <= 0x9F or 0xE0 <= b <= 0xEF) and (0x40 <= data[i + 1] <= 0x7E or 0x80 <= data[i + 1] <= 0xFC):
            j = i
            while j < len(data) - 1:
                c = data[j]
                if (0x81 <= c <= 0x9F or 0xE0 <= c <= 0xEF) and (0x40 <= data[j + 1] <= 0x7E or 0x80 <= data[j + 1] <= 0xFC):
                    j += 2
                elif 0x20 <= c <= 0x7E:
                    j += 1
                else:
                    break
            if j - i >= 6:
                try:
                    s = data[i:j].decode("cp932")
                    if any("\u3040" <= ch <= "\u9fff" for ch in s):
                        hits.append(s[:40])
                except Exception:
                    pass
            i = j
        else:
            i += 1
    return hits


def main():
    os.makedirs(OUT, exist_ok=True)
    for p in sorted(glob.glob(os.path.join(BASE, "*.jar"))):
        bn = os.path.basename(p)
        if zipfile.is_zipfile(p):
            sub = os.path.join(OUT, bn.replace(".jar", ""))
            os.makedirs(sub, exist_ok=True)
            with zipfile.ZipFile(p) as z:
                z.extractall(sub)
                names = z.namelist()
                print(f"\n=== {bn} (ZIP, {len(names)} files) ===")
                non_map = [n for n in names if not n.startswith("m")]
                for n in non_map[:30]:
                    info = z.getinfo(n)
                    d = z.read(n)
                    smp = sjis_sample(d, 2) if n.endswith((".dat", ".scb", ".bin", ".txt")) else []
                    print(f"  {n:20s} {info.file_size:>8,}B  {smp}")
                print(f"  (m*.dat maps: {len(names) - len(non_map)})")
        else:
            d = open(p, "rb").read()
            hdr = struct.unpack(">8I", d[:32])
            print(f"\n=== {bn} (BIN, {len(d):,} bytes) hdr={hdr[:6]} ===")
            print("  sjis sample:", sjis_sample(d, 4))


if __name__ == "__main__":
    main()
