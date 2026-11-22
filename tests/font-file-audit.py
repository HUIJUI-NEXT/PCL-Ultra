"""Read original font metadata without installing, modifying, or subsetting fonts."""
import argparse
import hashlib
import json
from pathlib import Path
import struct


def audit(path):
    data = path.read_bytes()
    count = struct.unpack_from(">H", data, 4)[0]
    tables = {}
    for index in range(count):
        tag, checksum, offset, length = struct.unpack_from(">4sIII", data, 12 + index * 16)
        if offset + length > len(data):
            raise ValueError("Font table exceeds file: " + str(path))
        tables[tag.decode("ascii")] = (offset, length)
    names = {}
    if "name" in tables:
        base, _ = tables["name"]
        _, records, strings = struct.unpack_from(">HHH", data, base)
        for index in range(records):
            platform, encoding, language, name, length, offset = struct.unpack_from(">HHHHHH", data, base + 6 + index * 12)
            if name not in {0, 1, 2, 5, 6, 13, 14, 16, 17}:
                continue
            value = data[base + strings + offset:base + strings + offset + length]
            text = value.decode("utf-16-be" if platform in {0, 3} else "mac_roman", errors="replace")
            if text not in names.setdefault(str(name), []):
                names[str(name)].append(text)
    os2 = tables.get("OS/2")
    post = tables.get("post")
    return {
        "path": str(path.resolve()), "bytes": len(data),
        "sha256": hashlib.sha256(data).hexdigest(),
        "sfnt_signature": data[:4].hex(), "tables": sorted(tables),
        "static": "fvar" not in tables, "truetype_glyf": "glyf" in tables,
        "hint_tables": [key for key in ("cvt ", "fpgm", "prep", "gasp") if key in tables],
        "weight_class": struct.unpack_from(">H", data, os2[0] + 4)[0] if os2 else None,
        "fs_type": struct.unpack_from(">H", data, os2[0] + 8)[0] if os2 else None,
        "fixed_pitch": bool(struct.unpack_from(">I", data, post[0] + 12)[0]) if post else None,
        "name_records": names,
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("directory")
    parser.add_argument("output")
    args = parser.parse_args()
    files = sorted(Path(args.directory).glob("*.ttf"))
    if not files:
        raise ValueError("No original static TTF files found")
    result = [audit(path) for path in files]
    Path(args.output).write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({"files": len(result), "bytes": sum(item["bytes"] for item in result), "weights": [item["weight_class"] for item in result], "all_static": all(item["static"] for item in result), "all_hinted_truetype": all(item["truetype_glyf"] and {"cvt ", "fpgm", "prep"}.issubset(item["hint_tables"]) for item in result), "fs_types": [item["fs_type"] for item in result]}, indent=2))


if __name__ == "__main__":
    main()
