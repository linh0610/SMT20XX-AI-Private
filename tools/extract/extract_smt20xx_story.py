"""Extract all clean Japanese dialogue/text lines from SMT20XX txtres.bin entry 536.

Handles exact FF xx opcode lengths verified from binary inspection:
  FF E0: +4 bytes (YES/NO jump target)
  FF E1: +6 bytes (u16 flag + u32 jump target)
  FF E2: +2 bytes (u16 flag)
  FF E3: +4 bytes (u32 jump target)
  FF E5: +4 bytes (portrait/sprite args)
  FF E6: +2 bytes
  FF FA: +2 bytes (sound/wait arg)
  FF C0 / FF C2 / FF C3 / FF C4: +1 byte

Writes extracted/SMT20XX/parsed/story_blocks.json and prints summary stats.
"""
import json
import os
import struct
import sys

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TXTRES = os.path.join(ROOT, "extracted", "SMT20XX", "ddv_unpacked", "zip_09", "txtres.bin")
OUT = os.path.join(ROOT, "extracted", "SMT20XX", "parsed", "story_blocks.json")

EXTRA_ARGS = {
    0xE0: 4,
    0xE1: 6,
    0xE2: 2,
    0xE3: 4,
    0xE4: 4,
    0xE5: 4,
    0xE6: 2,
    0xFA: 2,
    0xC0: 1,
    0xC2: 1,
    0xC3: 1,
    0xC4: 1,
}


def extract_segments(data, start):
    """Walk txtres.bin from start, emitting clean text segments split on page/end/control ops."""
    segments = []
    buf = []
    seg_start = start
    j = start

    def flush(reason):
        nonlocal buf, seg_start
        txt = "".join(buf).strip("\n")
        if txt and any(ord(c) > 0x7F or c.isalnum() for c in txt):
            segments.append({"offset": f"0x{seg_start:06X}", "ja": txt, "end": reason})
        buf = []
        seg_start = j

    while j < len(data):
        b = data[j]
        if b == 0xFF and j + 1 < len(data):
            op = data[j + 1]
            if op == 0xF3:
                buf.append("\n")
                j += 2
            elif op == 0xD0:
                buf.append("{HERO}")
                j += 2
            elif op == 0xD1:
                buf.append("{ALLY}")
                j += 2
            elif op == 0xD2:
                buf.append("{DEMON}")
                j += 2
            elif op == 0xD4:
                buf.append("{ITEM}")
                j += 2
            elif op == 0xD5:
                buf.append("{NUM}")
                j += 2
            elif op == 0xD6:
                buf.append("{SKILL}")
                j += 2
            elif op == 0xD8:
                buf.append("{LEADER}")
                j += 2
            elif op == 0xD9:
                buf.append("{RACE}")
                j += 2
            elif op == 0xDA:
                buf.append("{ACTOR}")
                j += 2
            elif op == 0xF0:
                j += 2
            elif op in (0xF1, 0xF2, 0xF4, 0xF8):
                j += 2
                flush(f"FF{op:02X}")
            elif op == 0xFC and j + 3 < len(data):
                # Choice menu: FF FC <count> <entries... 6 bytes each>
                cnt = data[j + 2]
                j += 3 + (cnt + 1) * 6
                flush("CHOICE")
            elif op in EXTRA_ARGS:
                j += 2 + EXTRA_ARGS[op]
                if op in (0xE0, 0xE1, 0xE2, 0xE3):
                    flush(f"FF{op:02X}")
            else:
                j += 2
        elif (0x81 <= b <= 0x9F or 0xE0 <= b <= 0xEF) and j + 1 < len(data):
            buf.append(data[j : j + 2].decode("cp932", errors="replace"))
            j += 2
        elif 0x20 <= b <= 0x7E:
            buf.append(chr(b))
            j += 1
        else:
            j += 1
    flush("EOF")
    return segments


def main():
    d = open(TXTRES, "rb").read()
    segs = extract_segments(d, 0x447C)
    # Deduplicate while preserving order
    seen = set()
    unique = []
    for s in segs:
        key = s["ja"]
        if key not in seen:
            seen.add(key)
            unique.append({"id": len(unique), "offset": s["offset"], "ja": key})
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    json.dump(unique, open(OUT, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(f"Total segments: {len(segs)}, unique: {len(unique)}")
    for r in unique[:15]:
        print(f"  [{r['id']:04d}] {r['offset']} | " + r["ja"].replace("\n", "\\n"))


if __name__ == "__main__":
    main()
