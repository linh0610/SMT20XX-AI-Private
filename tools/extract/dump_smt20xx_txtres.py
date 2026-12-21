"""Decode SMT20XX txtres.bin into human-readable tagged strings while preserving FF xx control codes.

Usage:
    python tools/extract/dump_smt20xx_txtres.py
"""
import collections
import json
import os
import struct
import sys

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TXTRES = os.path.join(ROOT, "extracted", "SMT20XX", "ddv_unpacked", "zip_09", "txtres.bin")
OUT_JSON = os.path.join(ROOT, "extracted", "SMT20XX", "parsed", "txtres_tagged.json")
OUT_TXT = os.path.join(ROOT, "extracted", "SMT20XX", "parsed", "txtres_preview.txt")

# Known 2-byte escape codes (FF XX) + extra argument byte lengths
EXTRA_ARGS = {
    0xE0: 4,  # branch target u32
    0xE1: 4,
    0xE2: 4,
    0xE3: 4,
    0xE4: 4,
    0xE5: 4,
    0xE6: 4,
}


def decode_entry(chunk, op_counts):
    out = []
    j = 0
    while j < len(chunk):
        b = chunk[j]
        if b == 0xFF and j + 1 < len(chunk):
            op = chunk[j + 1]
            op_counts[f"FF{op:02X}"] += 1
            extra = EXTRA_ARGS.get(op, 0)
            if op == 0xF3:
                out.append("\n")
                j += 2
            elif op == 0xF2:
                out.append("<END>")
                j += 2
            elif op == 0xF8:
                out.append("<WEND>")
                j += 2
            elif op == 0xD2:
                out.append("{DEMON}")
                j += 2
            elif op == 0xD0:
                out.append("{HERO}")
                j += 2
            elif op == 0xD1:
                out.append("{ALLY}")
                j += 2
            elif op == 0xE0 and j + 6 <= len(chunk):
                tgt = struct.unpack(">I", chunk[j + 2 : j + 6])[0]
                out.append(f"<YESNO:0x{tgt:X}>")
                j += 6
            elif extra and j + 2 + extra <= len(chunk):
                arg = chunk[j + 2 : j + 2 + extra].hex()
                out.append(f"<FF{op:02X}:{arg}>")
                j += 2 + extra
            else:
                out.append(f"<FF{op:02X}>")
                j += 2
        elif (0x81 <= b <= 0x9F or 0xE0 <= b <= 0xEF) and j + 1 < len(chunk):
            out.append(chunk[j : j + 2].decode("cp932", errors="replace"))
            j += 2
        elif 0x20 <= b <= 0x7E:
            out.append(chr(b))
            j += 1
        else:
            out.append(f"<{b:02X}>")
            j += 1
    return "".join(out)


def main():
    d = open(TXTRES, "rb").read()
    first_off = struct.unpack(">I", d[4:8])[0]
    n = (first_off - 4) // 4
    offs = struct.unpack(f">{n}I", d[4:first_off])

    op_counts = collections.Counter()
    entries = []
    for i in range(n):
        s = offs[i]
        e = offs[i + 1] if i + 1 < n else len(d)
        txt = decode_entry(d[s:e], op_counts)
        entries.append({"id": i, "offset": f"0x{s:06X}", "len": e - s, "ja": txt})

    os.makedirs(os.path.dirname(OUT_JSON), exist_ok=True)
    json.dump(entries, open(OUT_JSON, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    with open(OUT_TXT, "w", encoding="utf-8") as f:
        for r in entries:
            f.write(f"=== [{r['id']:03d}] {r['offset']} ({r['len']}B) ===\n{r['ja']}\n\n")

    print(f"Decoded {len(entries)} entries -> {OUT_JSON}")
    print("Top control codes:", op_counts.most_common(20))


if __name__ == "__main__":
    main()
