"""Verify per-line alignment across all SMT20XX TSV files so StGraphics.DrawString hits every line.

Usage:
    python tools/checks/check_smt20xx_coverage.py
"""
import glob
import os
import re
import sys

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TAG_RE = re.compile(r"<(?:FFF[0-9A-F]|FF[0-9A-F]{2}(?::[0-9a-fA-F]+)?|YESNO:0x[0-9a-fA-F]+|END|WEND)>")
SP_RE = re.compile(r"[\s\u3000]+")


def main():
    tbl = {}
    mismatches = []
    total_rows = 0
    for f in sorted(glob.glob(os.path.join(ROOT, "games", "SMT20XX", "strings", "*.tsv"))):
        bn = os.path.basename(f)
        for ln, raw in enumerate(open(f, encoding="utf-8"), 1):
            raw = raw.rstrip("\r\n")
            if not raw or raw.startswith("#"):
                continue
            cols = raw.split("\t")
            if len(cols) < 3:
                continue
            total_rows += 1
            jp = TAG_RE.sub("", cols[1].replace("\\n", "\n"))
            en = TAG_RE.sub("", cols[2].replace("\\n", "\n"))
            jls, els = jp.split("\n"), en.split("\n")
            if len(jls) != len(els):
                mismatches.append((bn, ln, cols[0], len(jls), len(els), jp.replace("\n", " / ")))
            else:
                for j, e in zip(jls, els):
                    k = SP_RE.sub(" ", j.strip())
                    if k and e.strip():
                        tbl.setdefault(k, e.strip())

    print(f"Total rows: {total_rows}, per-line lookup keys: {len(tbl)}, line-count mismatches: {len(mismatches)}")
    for m in mismatches[:25]:
        print(f"  MISMATCH {m[0]}:{m[1]} [id={m[2]}] JP={m[3]} EN={m[4]} | {m[5][:70]}")
    if len(mismatches) > 25:
        print(f"  ... and {len(mismatches) - 25} more")

    # Verify the exact 22 opening lines reported by the user's playtest
    opening_sample = [
        "１９９Ｘ年",
        "東京大破壊……",
        "悪魔が出現した　トウキョウを",
        "消し去ろうと",
        "合衆国大使トールマンは",
        "ＩＣＢＭを撃ち込んだ…",
        "２０３Ｘ年",
        "東京大洪水……",
        "大規模な地殻変動により",
        "トウキョウ近郊は",
        "陥没　浸水した",
        "そして月日は　流れ……",
        "２０ＸＸ年",
        "幾多の大変動に見舞われながらも",
        "復興されつつある都市がある",
        "“ＴＯＫＹＯミレニアム”",
        "通称“センター”と呼ばれる",
        "管理機構が　設立され",
        "厳しい戒律と　階級制度が",
        "引かれつつある……",
        "“ミレニアム”の　居住エリアの１つ",
        "“ヴァルハラ”",
    ]
    hits = sum(1 for s in opening_sample if SP_RE.sub(" ", s.strip()) in tbl)
    print(f"\nOpening sequence check: {hits}/{len(opening_sample)} lines matched!")
    for s in opening_sample:
        k = SP_RE.sub(" ", s.strip())
        print(f"  [{'OK' if k in tbl else 'MISS'}] {s} => {tbl.get(k)}")


if __name__ == "__main__":
    main()
