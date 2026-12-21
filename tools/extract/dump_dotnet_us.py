"""Extract real Japanese string literals from a .NET assembly's #US (User Strings) metadata heap.

Usage:
    python tools/extract/dump_dotnet_us.py <Assembly-CSharp.dll> <out.json>
"""
import json
import struct
import sys

sys.stdout.reconfigure(encoding="utf-8")


def has_jp(s):
    return any("\u3040" <= c <= "\u30FF" or "\u4E00" <= c <= "\u9FFF" for c in s)


def read_us_heap(data):
    # Locate BSJB metadata root signature
    bsjb = data.find(b"BSJB")
    if bsjb == -1:
        raise RuntimeError("No BSJB metadata root found")
    ver_len = struct.unpack_from("<I", data, bsjb + 12)[0]
    flags_off = bsjb + 16 + ver_len
    n_streams = struct.unpack_from("<H", data, flags_off + 2)[0]
    p = flags_off + 4
    us_off = us_size = None
    for _ in range(n_streams):
        s_off, s_size = struct.unpack_from("<II", data, p)
        p += 8
        name_end = data.index(b"\x00", p)
        name = data[p:name_end].decode("ascii", "replace")
        p = (name_end + 4) & ~3
        if name == "#US":
            us_off = bsjb + s_off
            us_size = s_size
            break
    if us_off is None:
        raise RuntimeError("No #US stream found")

    strings = []
    pos = us_off + 1
    end = us_off + us_size
    while pos < end:
        b0 = data[pos]
        if (b0 & 0x80) == 0:
            ln = b0
            pos += 1
        elif (b0 & 0xC0) == 0x80:
            ln = ((b0 & 0x3F) << 8) | data[pos + 1]
            pos += 2
        else:
            ln = ((b0 & 0x1F) << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3]
            pos += 4
        if ln == 0:
            continue
        raw = data[pos : pos + ln - 1]
        pos += ln
        try:
            s = raw.decode("utf-16-le")
            if has_jp(s):
                strings.append(s)
        except Exception:
            pass
    return strings


def main():
    dll_path, out_path = sys.argv[1], sys.argv[2]
    data = open(dll_path, "rb").read()
    all_jp = read_us_heap(data)
    seen = set()
    uniq = []
    for s in all_jp:
        if s not in seen:
            seen.add(s)
            uniq.append({"id": len(uniq), "ja": s})
    import os
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    json.dump(uniq, open(out_path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(f"{dll_path} -> {len(uniq)} unique Japanese #US strings (from {len(all_jp)} total)")
    for r in uniq[:15]:
        print(f"  [{r['id']:04d}] {r['ja']!r}")


if __name__ == "__main__":
    main()
