"""Parse all Shift-JIS text and data tables from unpacked SMT20XX DDv bins.

Writes extracted/SMT20XX/parsed/*.json (git-ignored) and prints summary counts.
"""
import json
import os
import struct
import sys

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
UNPACKED = os.path.join(ROOT, "extracted", "SMT20XX", "ddv_unpacked")
OUT = os.path.join(ROOT, "extracted", "SMT20XX", "parsed")


def read_bin(sub, name):
    return open(os.path.join(UNPACKED, sub, name), "rb").read()


def cstr_sjis(b):
    b = b.split(b"\x00", 1)[0]
    return b.decode("cp932", errors="replace").strip()


def dump_fixed_names(data, rec_size, name_len=16, desc_slice=None):
    assert len(data) % rec_size == 0, f"Size {len(data)} not divisible by {rec_size}"
    rows = []
    count = len(data) // rec_size
    for i in range(count):
        rec = data[i * rec_size : (i + 1) * rec_size]
        row = {"id": i, "ja": cstr_sjis(rec[:name_len])}
        if desc_slice is not None:
            s, e = desc_slice
            row["desc_ja"] = rec[s:e].decode("cp932", errors="replace").replace("\u3000", " ").strip()
        rows.append(row)
    return rows


def detect_rec_size(data, candidates):
    for sz in candidates:
        if len(data) % sz == 0:
            # Verify first 3 records start with valid Shift-JIS printable bytes
            ok = True
            for i in range(min(3, len(data) // sz)):
                b0 = data[i * sz]
                if not (0x81 <= b0 <= 0x9F or 0xE0 <= b0 <= 0xEF or 0x20 <= b0 <= 0x7E):
                    ok = False
                    break
            if ok:
                return sz
    return None


def parse_knjtxt(data):
    parts = data.split(b"\xff\xff")
    rows = []
    for i, p in enumerate(parts):
        if p:
            rows.append({"id": i, "ja": p.decode("cp932", errors="replace")})
    return rows


def parse_txtres(data):
    total_sz = struct.unpack(">I", data[:4])[0]
    first_off = struct.unpack(">I", data[4:8])[0]
    n_offsets = (first_off - 4) // 4
    offsets = list(struct.unpack(f">{n_offsets}I", data[4:first_off]))
    print(f"txtres.bin: total_sz={total_sz} (actual={len(data)}), first_off=0x{first_off:X}, entries={len(offsets)}")
    rows = []
    for i, off in enumerate(offsets):
        end = offsets[i + 1] if i + 1 < len(offsets) else len(data)
        chunk = data[off:end]
        # Strip trailing NULs if any
        s = chunk.decode("cp932", errors="replace")
        rows.append({"id": i, "offset": f"0x{off:06X}", "len": len(chunk), "ja": s, "hex_head": chunk[:8].hex()})
    return rows


def main():
    os.makedirs(OUT, exist_ok=True)

    # Check record sizes
    dev = read_bin("zip_01", "devres.bin")
    itm = read_bin("zip_02", "itmres.bin")
    mag = read_bin("zip_03", "magres.bin")
    knj = read_bin("zip_07", "knjtxt.bin")
    asc = read_bin("zip_08", "asctxt.bin")
    txt = read_bin("zip_09", "txtres.bin")

    print(f"devres.bin: {len(dev)} bytes (find 2nd name オファニム->ラグエル)")
    print("  'ラグエル' offset:", dev.find("ラグエル".encode("cp932")))
    print("  'ハニエル' offset:", dev.find("ハニエル".encode("cp932")))
    print(f"itmres.bin: {len(itm)} bytes")
    print("  'アタックナイフ' offset:", itm.find("アタックナイフ".encode("cp932")))
    print("  'バトルヨーヨー' offset:", itm.find("バトルヨーヨー".encode("cp932")))
    print(f"magres.bin: {len(mag)} bytes")
    print("  'アギラオ' offset:", mag.find("アギラオ".encode("cp932")))

    dev_sz = dev.find("ラグエル".encode("cp932"))
    itm_sz = itm.find("アタックナイフ".encode("cp932"))
    mag_sz = mag.find("アギラオ".encode("cp932"))

    # Note: devres.bin might have a trailing byte/header? Check modulo!
    for label, d, sz, desc in [
        ("demons", dev, dev_sz, None),
        ("items", itm, itm_sz, None),
        ("skills", mag, mag_sz, (22, mag_sz)),
    ]:
        print(f"  {label}: size={len(d)}, rec_size={sz}, count={len(d)//sz}, rem={len(d)%sz}")
        rows = []
        for i in range(len(d) // sz):
            rec = d[i * sz : (i + 1) * sz]
            row = {"id": i, "ja": cstr_sjis(rec[:16])}
            if desc:
                row["desc_ja"] = rec[desc[0] : desc[1]].decode("cp932", errors="replace").replace("\u3000", " ").strip()
            rows.append(row)
        json.dump(rows, open(os.path.join(OUT, f"{label}.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print(f"    sample[0:3]: {rows[:3]}")
        print(f"    sample[-2:]: {rows[-2:]}")

    knj_rows = parse_knjtxt(knj)
    json.dump(knj_rows, open(os.path.join(OUT, "knjtxt.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(f"knjtxt.bin: {len(knj_rows)} strings")
    print(f"  sample[0:3]: {[r['ja'] for r in knj_rows[:3]]}")

    asc_rows = [p.decode("ascii", "replace") for p in asc.split(b"\xff") if p]
    json.dump(asc_rows, open(os.path.join(OUT, "asctxt.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(f"asctxt.bin: {len(asc_rows)} strings (already ASCII)")

    txt_rows = parse_txtres(txt)
    json.dump(txt_rows, open(os.path.join(OUT, "txtres.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("  txtres sample[0:5]:")
    for r in txt_rows[:5]:
        print(f"    [{r['id']}] {r['offset']} ({r['len']}B): {r['ja'][:60]!r}")


if __name__ == "__main__":
    main()
