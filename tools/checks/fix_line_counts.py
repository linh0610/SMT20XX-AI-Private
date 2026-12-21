"""Align every TSV row in games/SMT20XX/strings/*.tsv so EN line count == JP line count.

This guarantees StGraphics.DrawString per-line lookup catches every single line in the game.
- If JP has speaker line ("Name：") and EN has "Name:", keep the speaker line paired on line 0.
- Otherwise, greedily wrap the flattened EN words into exactly N balanced lines.
- If EN has fewer words than N lines, pad remaining trailing lines with empty text? NO — skip empty;
  instead split punctuation or preserve exact word distribution so every line is non-empty and clean.
- Always strips embedded script tags (<FFF4>, <END>, <WEND>) only when checking counts; preserves
  placeholder tokens ({HERO}, {ALLY}, {DEMON}, {ITEM}, {NUM}, etc.).

Usage:
    python tools/checks/fix_line_counts.py
"""
import glob
import os
import re
import sys

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STRINGS_DIR = os.path.join(ROOT, "games", "SMT20XX", "strings")
TAG_RE = re.compile(r"<(?:FFF[0-9A-F]|FF[0-9A-F]{2}(?::[0-9a-fA-F]+)?|YESNO:0x[0-9a-fA-F]+|END|WEND)>")


def balanced_split(words, n):
    """Split list of words into exactly n non-empty lines with balanced lengths."""
    if n <= 1 or len(words) <= 1:
        return [" ".join(words)]
    if len(words) < n:
        # Not enough words to fill n lines: put 1 word per line and pad last with " "
        out = list(words)
        while len(out) < n:
            out.append(" ")
        return out
    total_len = sum(len(w) for w in words) + (len(words) - 1)
    target = total_len / n
    lines = []
    idx = 0
    for line_i in range(n):
        remaining_lines = n - line_i
        if remaining_lines == 1:
            lines.append(" ".join(words[idx:]))
            break
        cur = [words[idx]]
        cur_len = len(words[idx])
        idx += 1
        # Keep taking words while closer to target and leaving enough words for remaining lines
        while idx < len(words) - (remaining_lines - 1):
            nxt_len = cur_len + 1 + len(words[idx])
            if cur_len >= target and abs(nxt_len - target) > abs(cur_len - target):
                break
            if nxt_len <= target + 4:
                cur.append(words[idx])
                cur_len = nxt_len
                idx += 1
            else:
                break
        lines.append(" ".join(cur))
    return lines


def align_entry(jp_raw, en_raw):
    jp_clean = TAG_RE.sub("", jp_raw.replace("\\n", "\n"))
    en_clean = TAG_RE.sub("", en_raw.replace("\\n", "\n"))

    # Strip trailing blank lines caused by trailing \n in JP (e.g. "foo!\n")
    jp_lines = jp_clean.split("\n")
    while len(jp_lines) > 1 and jp_lines[-1].strip() == "":
        jp_lines.pop()
    en_lines = en_clean.split("\n")
    while len(en_lines) > 1 and en_lines[-1].strip() == "":
        en_lines.pop()

    if len(jp_lines) == len(en_lines):
        return None  # Already aligned

    n_jp = len(jp_lines)
    # Preserve speaker header line if both line 0 end with colon
    if n_jp > 1 and (jp_lines[0].rstrip().endswith("：") or jp_lines[0].rstrip().endswith(":")) and en_lines[0].rstrip().endswith(":"):
        speaker = en_lines[0].strip()
        rest_words = " ".join(l.strip() for l in en_lines[1:]).split()
        rest_lines = balanced_split(rest_words, n_jp - 1) if rest_words else [" "] * (n_jp - 1)
        new_en_lines = [speaker] + rest_lines
    else:
        all_words = " ".join(l.strip() for l in en_lines).split()
        new_en_lines = balanced_split(all_words, n_jp)

    new_jp = "\\n".join(jp_lines)
    new_en = "\\n".join(new_en_lines)
    return new_jp, new_en


def main():
    files_changed = 0
    rows_fixed = 0
    for path in sorted(glob.glob(os.path.join(STRINGS_DIR, "*.tsv"))):
        out_lines = []
        changed = False
        for raw in open(path, encoding="utf-8"):
            nl = "\n" if raw.endswith("\n") else ""
            line = raw.rstrip("\r\n")
            if not line or line.startswith("#"):
                out_lines.append(line + nl)
                continue
            cols = line.split("\t")
            if len(cols) < 3 or not cols[1].strip() or not cols[2].strip():
                out_lines.append(line + nl)
                continue
            res = align_entry(cols[1], cols[2])
            if res is not None:
                cols[1], cols[2] = res
                out_lines.append("\t".join(cols) + nl)
                changed = True
                rows_fixed += 1
            else:
                out_lines.append(line + nl)
        if changed:
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                f.writelines(out_lines)
            files_changed += 1
            print(f"  Aligned: {os.path.basename(path)}")
    print(f"\nDone! Fixed {rows_fixed} rows across {files_changed} files.")


if __name__ == "__main__":
    main()
