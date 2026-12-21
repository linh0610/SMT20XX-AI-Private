"""Unpack all 124 SCB001 script files from LastBibleTestament 5.jar/data.ggz.

Usage:
    python tools/extract/unpack_lb_ggz.py <data.ggz> <out_dir>
"""
import os
import struct
import sys

sys.stdout.reconfigure(encoding="utf-8")


def main():
    ggz_path, out_dir = sys.argv[1], sys.argv[2]
    d = open(ggz_path, "rb").read()
    off0 = struct.unpack(">I", d[:4])[0]
    n = off0 // 8
    os.makedirs(out_dir, exist_ok=True)
    for i in range(n):
        off, sz = struct.unpack(">II", d[i * 8 : i * 8 + 8])
        chunk = d[off : off + sz]
        out_path = os.path.join(out_dir, f"scr{i:03d}.scb")
        with open(out_path, "wb") as f:
            f.write(chunk)
    print(f"Unpacked {n} SCB files from {ggz_path} -> {out_dir}")
    # Preview first SCB file
    s0 = open(os.path.join(out_dir, "scr000.scb"), "rb").read()
    print(f"scr000.scb ({len(s0)} bytes) magic={s0[:16]!r}")
    print("  hex[0:96]:", s0[:96].hex())
    # Scan for readable Shift-JIS / UTF-8 / UTF-16 strings
    for enc in ("cp932", "utf-8", "utf-16-be"):
        try:
            sample = s0[16:140].decode(enc, errors="replace")
            print(f"  {enc}: {sample!r}")
        except Exception:
            pass


if __name__ == "__main__":
    main()
