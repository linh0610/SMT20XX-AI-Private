"""Extract Shift-JIS quoted text strings from Last Bible SCB001 bytecode files.

In SCB001 bytecode, strings are delimited by 0x22 ('"') bytes (with "" separating lines)
or preceded by a length byte + '"'.

Usage:
    python tools/extract/extract_scb_strings.py <scb_dir> <out_json>
"""
import glob
import json
import os
import re
import sys

sys.stdout.reconfigure(encoding="utf-8")

# Match runs of length >= 2 containing Shift-JIS lead/trail, ASCII printable, or bracket tags
PRINTABLE_RE = re.compile(rb'(?:[\x81-\x9f\xe0-\xef][\x40-\x7e\x80-\xfc]|[\xa1-\xdf]|[\x20\x21\x23-\x7e])+')


def has_jp(s):
    return any("\u3040" <= c <= "\u30FF" or "\u4E00" <= c <= "\u9FFF" for c in s)


def parse_scb_strings(data):
    if data[:6] != b"SCB001":
        return []
    n_labels = data[10]
    p = 11
    for _ in range(n_labels):
        nul = data.find(b"\x00", p)
        if nul == -1:
            return []
        p = nul + 1 + 4
    body = data[p:]
    found = []
    # Find runs of Shift-JIS text (delimited by " or control bytes < 0x20)
    for m in PRINTABLE_RE.finditer(body):
        raw = m.group(0)
        if len(raw) < 4:
            continue
        try:
            s = raw.decode("cp932")
        except UnicodeDecodeError:
            continue
        if not has_jp(s):
            continue
        # Filter obvious bytecode noise: must have at least 2 JP chars or 1 JP char + punctuation
        jp_cnt = sum(1 for c in s if "\u3040" <= c <= "\u30FF" or "\u4E00" <= c <= "\u9FFF")
        if jp_cnt < 2 and len(s) < 6:
            continue
        # Reject strings with excessive random ASCII symbols (bytecode)
        sym_cnt = sum(1 for c in s if ord(c) < 0x7F and not c.isalnum() and c not in " !?.,'-:[]*%/()")
        if sym_cnt > 2:
            continue
        found.append(s)
    return found


def main():
    scb_dir, out_json = sys.argv[1], sys.argv[2]
    files = sorted(glob.glob(os.path.join(scb_dir, "*.scb")))
    all_rows = []
    seen = set()
    total_hits = 0
    for f in files:
        bn = os.path.basename(f)
        strs = parse_scb_strings(open(f, "rb").read())
        total_hits += len(strs)
        for s in strs:
            if s not in seen:
                seen.add(s)
                all_rows.append({"id": len(all_rows), "file": bn, "ja": s})
    os.makedirs(os.path.dirname(out_json), exist_ok=True)
    json.dump(all_rows, open(out_json, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(f"{len(files)} SCB files -> {total_hits} total hits, {len(all_rows)} unique Japanese strings")
    for r in all_rows[:20]:
        print(f"  [{r['id']:04d}] {r['file']}: {r['ja'][:70]!r}")


if __name__ == "__main__":
    main()
