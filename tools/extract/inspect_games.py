"""Inspect TextAssets inside all G-MODE games under game_files/ and export raw dumps to extracted/<game>/.

Usage:
    python tools/extract/inspect_games.py
"""
import collections
import os
import sys
import UnityPy

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
GAMES = {
    "LastBibleTestament": [
        os.path.join(ROOT, "game_files", "LastBibleTestament", "LastBible_Data", "StreamingAssets", "file"),
        os.path.join(ROOT, "game_files", "LastBibleTestament", "LastBible_Data", "StreamingAssets", "scratchpad"),
        os.path.join(ROOT, "game_files", "LastBibleTestament", "LastBible_Data", "StreamingAssets", "localization"),
    ],
    "LastBibleTestament2": [
        os.path.join(ROOT, "game_files", "LastBibleTestament2", "LastBible2_Data", "StreamingAssets", "file"),
        os.path.join(ROOT, "game_files", "LastBibleTestament2", "LastBible2_Data", "StreamingAssets", "scratchpad"),
        os.path.join(ROOT, "game_files", "LastBibleTestament2", "LastBible2_Data", "StreamingAssets", "localization"),
    ],
    "LastBibleTestament3": [
        os.path.join(ROOT, "game_files", "LastBibleTestament3", "LastBible3_Data", "StreamingAssets", "file"),
        os.path.join(ROOT, "game_files", "LastBibleTestament3", "LastBible3_Data", "StreamingAssets", "scratchpad"),
        os.path.join(ROOT, "game_files", "LastBibleTestament3", "LastBible3_Data", "StreamingAssets", "localization"),
    ],
    "SMT20XX": [],
}

# Dynamically discover SMT20XX data/file/scratchpad bundles
smt_aa = os.path.join(ROOT, "game_files", "SMT20XX", "megaten_20XX_Data", "StreamingAssets", "aa", "StandaloneWindows64")
if os.path.isdir(smt_aa):
    for fn in sorted(os.listdir(smt_aa)):
        if fn.endswith(".bundle") and any(fn.startswith(p) for p in ("file_", "data_", "scratchpad_", "achiveui-common_")):
            GAMES["SMT20XX"].append(os.path.join(smt_aa, fn))


def dump_bundle(bundle_path, out_dir):
    env = UnityPy.load(bundle_path)
    types = collections.Counter()
    assets = []
    for obj in env.objects:
        t = obj.type.name
        types[t] += 1
        if t == "TextAsset":
            d = obj.read()
            name = getattr(d, "m_Name", "") or f"pid{obj.path_id}"
            raw = d.m_Script
            data = raw.encode("utf-8", "surrogateescape") if isinstance(raw, str) else bytes(raw)
            os.makedirs(out_dir, exist_ok=True)
            safe_name = name.replace("/", "_").replace("\\", "_")
            with open(os.path.join(out_dir, safe_name), "wb") as f:
                f.write(data)
            assets.append((name, len(data)))
    return types, assets


def main():
    for game, bundles in GAMES.items():
        print(f"\n==================== {game} ====================")
        for b in bundles:
            if not os.path.exists(b):
                print(f"  [MISSING] {b}")
                continue
            bname = os.path.basename(b)
            out_dir = os.path.join(ROOT, "extracted", game, bname.split("_assets")[0])
            try:
                types, assets = dump_bundle(b, out_dir)
                print(f"  Bundle: {bname} | types={dict(types)}")
                for name, size in assets:
                    print(f"    TextAsset: {name} ({size:,} bytes)")
            except Exception as e:
                print(f"  [ERROR] {bname}: {e}")


if __name__ == "__main__":
    main()
