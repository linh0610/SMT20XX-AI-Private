"""Unpack the 15 embedded ZIP archives inside SMT20XX's DDv scratchpad blob.

Usage:
    python tools/extract/unpack_smt20xx.py
"""
import io
import os
import struct
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DDV_PATH = os.path.join(ROOT, "extracted", "SMT20XX", "scratchpad", "DDv")
OUT_DIR = os.path.join(ROOT, "extracted", "SMT20XX", "ddv_unpacked")


def find_all(data, sig):
    pos = 0
    out = []
    while True:
        idx = data.find(sig, pos)
        if idx == -1:
            break
        out.append(idx)
        pos = idx + len(sig)
    return out


def main():
    data = open(DDV_PATH, "rb").read()
    pks = find_all(data, b"PK\x03\x04")
    eocds = find_all(data, b"PK\x05\x06")
    assert len(pks) == len(eocds), f"Mismatch: {len(pks)} PK vs {len(eocds)} EOCD"

    os.makedirs(OUT_DIR, exist_ok=True)
    # Also save leading header/blob before first ZIP
    with open(os.path.join(OUT_DIR, "_header.bin"), "wb") as f:
        f.write(data[: pks[0]])
    print(f"_header.bin: {pks[0]:,} bytes")

    total_files = 0
    for i, (start, eocd) in enumerate(zip(pks, eocds)):
        comment_len = struct.unpack("<H", data[eocd + 20 : eocd + 22])[0]
        end = eocd + 22 + comment_len
        chunk = data[start:end]
        sub = os.path.join(OUT_DIR, f"zip_{i:02d}")
        os.makedirs(sub, exist_ok=True)
        with zipfile.ZipFile(io.BytesIO(chunk)) as z:
            names = z.namelist()
            print(f"\nzip_{i:02d} (0x{start:06X}-0x{end:06X}, {len(chunk):,} bytes, {len(names)} files):")
            for n in names:
                info = z.getinfo(n)
                target = os.path.join(sub, n)
                os.makedirs(os.path.dirname(target), exist_ok=True)
                with open(target, "wb") as out_f:
                    out_f.write(z.read(n))
                print(f"  {n:40s} {info.file_size:>10,} bytes")
                total_files += 1
    print(f"\nTotal extracted files: {total_files}")


if __name__ == "__main__":
    main()
