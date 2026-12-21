"""Extract UTF-16BE length-prefixed string tables from LastBibleTestament 4.jar (1.dat, 4.dat, 5.dat).

Usage:
    python tools/extract/extract_lb1.py
"""
import json
import os
import struct
import sys

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
IN_DIR = os.path.join(ROOT, "extracted", "LastBibleTestament", "unpacked", "4")
OUT_DIR = os.path.join(ROOT, "extracted", "LastBibleTestament", "parsed")


def read_u16_str_table(data, start=0):
    cnt = struct.unpack(">H", data[start : start + 2])[0]
    p = start + 2
    rows = []
    for i in range(cnt):
        if p + 2 > len(data):
            break
        n_chars = struct.unpack(">H", data[p : p + 2])[0]
        p += 2
        byte_len = n_chars * 2
        if p + byte_len > len(data):
            break
        s = data[p : p + byte_len].decode("utf-16-be", errors="replace")
        p += byte_len
        rows.append({"id": i, "ja": s})
    return rows, p, len(data)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    for fn, label in [("1.dat", "names_or_terms"), ("4.dat", "system_or_ui"), ("5.dat", "messages")]:
        d = open(os.path.join(IN_DIR, fn), "rb").read()
        rows, end_p, total = read_u16_str_table(d, 0)
        out_path = os.path.join(OUT_DIR, f"{label}.json")
        json.dump(rows, open(out_path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print(f"4.jar/{fn} -> {label}.json: {len(rows)} strings (consumed {end_p}/{total} bytes)")
        for r in rows[:5]:
            print(f"  [{r['id']:03d}] {r['ja']!r}")
        if end_p < total:
            print(f"  ... remaining {total - end_p} bytes; tail preview: {repr(d[end_p:end_p+60])}")


if __name__ == "__main__":
    main()
