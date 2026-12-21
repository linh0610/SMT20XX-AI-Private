#!/usr/bin/env python3
"""Extract ALL menu, battle, demon negotiation, item-UI, and shop strings
from LB1 (4.dat, 5.dat + untranslated.txt), LB2 (4.dat, 5.dat),
and LB3 (27.dat, 28.dat, 36.dat) into parsed JSON files.
"""
import glob
import json
import os
import re

JP_RE = re.compile(r"[\u3040-\u30ff\u3400-\u9fff]")
KANA_GRID_RE = re.compile(r"^(あいうえお|かきくけこ|さしすせそ|たちつてと|なにぬねの|はひふへほ|まみむめも|やゆよ|らりるれろ|わをん|アイウエオ|カキクケコ|サシスセソ|タチツテト|ナニヌネノ|ハヒフヘホ|マミムメモ|ヤユヨ|ラリルレロ|ワヲン)")


def is_clean_jp(s: str) -> bool:
    if not s:
        return False
    # Reject obvious binary-decoded noise
    bad = sum(
        1 for c in s
        if (ord(c) < 0x20 and c not in "\n\r\t")
        or (0x0600 <= ord(c) <= 0x1FFF)
        or (0x2000 <= ord(c) <= 0x200F)
        or (0x2E00 <= ord(c) <= 0x2FFF)
        or (0xE000 <= ord(c) <= 0xF8FF)
    )
    if bad > 0:
        return False
    # Reject single weird CJK chars at end of binary tables (e.g. 㜀 㬀 㼀 䌀)
    if len(s) == 1 and 0x3400 <= ord(s) <= 0x4DBF:
        return False
    return JP_RE.search(s) is not None


def scan_utf16be(path: str):
    data = open(path, "rb").read()
    out = []
    i = 0
    n = len(data)
    while i + 2 <= n:
        ln = (data[i] << 8) | data[i + 1]
        if 1 <= ln <= 180 and i + 2 + ln * 2 <= n:
            raw = data[i + 2 : i + 2 + ln * 2]
            try:
                s = raw.decode("utf-16-be")
                if is_clean_jp(s) and all(c.isprintable() or c in "\n\r\t" for c in s):
                    out.append(s)
                    i += 2 + ln * 2
                    continue
            except Exception:
                pass
        i += 1
    return out


def load_existing_keys(game: str):
    keys = set()
    for p in glob.glob(f"games/{game}/strings/*.tsv"):
        with open(p, encoding="utf-8") as fh:
            for line in fh:
                line = line.rstrip("\r\n")
                if not line or line.startswith("#"):
                    continue
                parts = line.split("\t")
                if len(parts) >= 3:
                    keys.add(parts[1])
                    keys.add(parts[1].strip())
    return keys


def dedup_filter(strings, existing):
    seen = set()
    out = []
    for s in strings:
        s_norm = s.replace("\r\n", "\n").replace("\n", "\\n").strip()
        if not s_norm or s_norm in seen or s_norm in existing:
            continue
        if s.strip() in existing:
            continue
        # Skip raw kana keyboard rows
        stripped = s_norm.replace("\\n", "").replace(" ", "").replace("\u3000", "")
        if KANA_GRID_RE.match(stripped) and len(stripped) <= 12:
            continue
        # Skip 1-char pure kana/hiragana keyboard tiles
        if len(s_norm) == 1 and ("\u3040" <= s_norm <= "\u30ff"):
            continue
        # Skip trailing binary garbage of len 1 in CJK Ext-A or BMP high
        if len(s_norm) == 1 and ord(s_norm) in (0x3000,):
            continue
        if any(ord(c) >= 0x3400 and ord(c) <= 0x4DBF for c in s_norm) and len(s_norm) == 1:
            continue
        seen.add(s_norm)
        out.append(s_norm)
    return out


def export_game(game: str, dat_paths, extra_txt=None):
    existing = load_existing_keys(game)
    raw = []
    for p in dat_paths:
        if os.path.exists(p):
            raw.extend(scan_utf16be(p))
    if extra_txt and os.path.exists(extra_txt):
        with open(extra_txt, encoding="utf-8-sig", errors="replace") as fh:
            for line in fh:
                line = line.rstrip("\r\n")
                if line and JP_RE.search(line):
                    raw.append(line)
    filtered = dedup_filter(raw, existing)
    # Remove single-char ASCII/weird non-JP junk from LB2 tail
    out_path = f"extracted/{game}/parsed/ui_battle_extra.json"
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    items = [{"id": i, "ja": s} for i, s in enumerate(filtered)]
    with open(out_path, "w", encoding="utf-8") as fh:
        json.dump(items, fh, ensure_ascii=False, indent=2)
    print(f"{game}: raw={len(raw)} existing_keys={len(existing)} new_unique={len(items)} -> {out_path}")


if __name__ == "__main__":
    export_game(
        "LastBibleTestament",
        [
            "extracted/LastBibleTestament/unpacked/4/4.dat",
            "extracted/LastBibleTestament/unpacked/4/5.dat",
        ],
        extra_txt="game_files/LastBibleTestament/BepInEx/plugins/LB1EN/untranslated.txt",
    )
    export_game(
        "LastBibleTestament2",
        [
            "extracted/LastBibleTestament2/unpacked/4/4.dat",
            "extracted/LastBibleTestament2/unpacked/4/5.dat",
        ],
    )
    # LB3 from all_dat_tables.json
    d3 = json.load(open("extracted/LastBibleTestament3/parsed/all_dat_tables.json", encoding="utf-8"))
    raw3 = []
    for k in ("27.dat", "28.dat", "36.dat"):
        for tbl in d3.get(k, []):
            raw3.extend(tbl.get("strings", []))
    existing3 = load_existing_keys("LastBibleTestament3")
    filtered3 = dedup_filter(raw3, existing3)
    out3 = "extracted/LastBibleTestament3/parsed/ui_battle_extra.json"
    with open(out3, "w", encoding="utf-8") as fh:
        json.dump([{"id": i, "ja": s} for i, s in enumerate(filtered3)], fh, ensure_ascii=False, indent=2)
    print(f"LastBibleTestament3: raw={len(raw3)} existing_keys={len(existing3)} new_unique={len(filtered3)} -> {out3}")
