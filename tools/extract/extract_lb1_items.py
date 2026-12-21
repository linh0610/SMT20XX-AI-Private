"""Extract ALL UTF-16BE length-prefixed string tables inside LastBibleTestament 4.jar/3.dat and 4.jar/1.dat.

Usage:
    python tools/extract/extract_lb1_items.py
"""
import json
import os
import struct
import sys

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
IN_DIR = os.path.join(ROOT, "extracted", "LastBibleTestament", "unpacked", "4")
OUT_DIR = os.path.join(ROOT, "extracted", "LastBibleTestament", "parsed")


def scan_utf16_tables(data):
    """Find contiguous u16BE length-prefixed UTF-16BE string entries containing kana/kanji."""
    tables = []
    p = 0
    while p < len(data) - 6:
        cnt = struct.unpack(">H", data[p : p + 2])[0]
        if 3 <= cnt <= 400:
            q = p + 2
            rows = []
            ok = True
            for i in range(cnt):
                if q + 2 > len(data):
                    ok = False
                    break
                ln = struct.unpack(">H", data[q : q + 2])[0]
                q += 2
                if ln == 0 or ln > 40 or q + ln * 2 > len(data):
                    ok = False
                    break
                try:
                    s = data[q : q + ln * 2].decode("utf-16-be")
                except UnicodeDecodeError:
                    ok = False
                    break
                if not all(
                    0x20 <= ord(c) <= 0x7E
                    or 0x3000 <= ord(c) <= 0x30FF
                    or 0x4E00 <= ord(c) <= 0x9FFF
                    or 0xFF01 <= ord(c) <= 0xFF5E
                    or c in "・…！？＋－（）"
                    for c in s
                ):
                    ok = False
                    break
                rows.append(s)
                q += ln * 2
            if ok and any(any("\u3040" <= c <= "\u9fff" for c in r) for r in rows[:5]):
                tables.append((p, len(rows), rows))
                p = q
                continue
        p += 1
    return tables


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    for fn in ["1.dat", "3.dat"]:
        d = open(os.path.join(IN_DIR, fn), "rb").read()
        tables = scan_utf16_tables(d)
        print(f"\n=== 4.jar/{fn}: found {len(tables)} UTF-16BE string tables ===")
        all_items = []
        for ti, (off, cnt, rows) in enumerate(tables):
            print(f"  table[{ti}] @ 0x{off:04X}: {cnt} strings -> {rows[:6]} ... {rows[-2:]}")
            all_items.append({"offset": f"0x{off:04X}", "count": cnt, "strings": rows})
        out = os.path.join(OUT_DIR, f"tables_{fn.replace('.dat','')}.json")
        json.dump(all_items, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
