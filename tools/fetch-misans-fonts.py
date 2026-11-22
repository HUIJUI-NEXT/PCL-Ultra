#!/usr/bin/env python3
"""Fetch four original MiSans TTF faces without installing system fonts.

Only Python's standard library is required. Downloads use official HTTPS and
bounded HTTP ranges; ZIP CRCs and the checked-in SOURCE.json SHA256 values are
verified before local application resources are written.
"""
from __future__ import annotations

import argparse
import binascii
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import ssl
import struct
import sys
from datetime import datetime, timezone
import urllib.request
import zlib

ROOT = Path(__file__).resolve().parents[1]
DESTINATION = ROOT / "Plain Craft Launcher 2" / "Resources" / "Fonts" / "MiSans"
ZIP_URL = "https://hyperos.mi.com/font-download/MiSans.zip"
LICENSE_URL = "https://hyperos.mi.com/font-download/MiSans%E5%AD%97%E4%BD%93%E7%9F%A5%E8%AF%86%E4%BA%A7%E6%9D%83%E8%AE%B8%E5%8F%AF%E5%8D%8F%E8%AE%AE.pdf"
LICENSE_FILENAME = "MiSans字体知识产权许可协议.pdf"
LICENSE_SHA256 = "4a93a27cd2bd81b3b5ecfd0a853144a876fa26938a93a68443c67d74172fcb86"
SELECTION = {
    # These are the official OS/2 values, not normalized CSS/WPF weight labels.
    "MiSans-Regular.ttf": 330,
    "MiSans-Medium.ttf": 380,
    "MiSans-Demibold.ttf": 450,
    "MiSans-Bold.ttf": 630,
}
MAX_FONT_BYTES = 32 * 1024 * 1024
TLS_CONTEXT = ssl.create_default_context()


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def write_json(path: Path, value: object) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def fetch(url: str, start: int | None = None, end: int | None = None,
          suffix: int | None = None, limit: int = MAX_FONT_BYTES,
          expected_identity: dict | None = None) -> tuple[bytes, dict]:
    headers = {"Accept-Encoding": "identity", "User-Agent": "PCL-MiSans-source-fetch/1"}
    if suffix is not None:
        headers["Range"] = f"bytes=-{suffix}"
    elif start is not None and end is not None:
        headers["Range"] = f"bytes={start}-{end}"
    if expected_identity:
        validator = expected_identity.get("etag") or expected_identity.get("lastModified")
        if validator:
            headers["If-Range"] = validator
    request = urllib.request.Request(url, headers=headers)
    with urllib.request.urlopen(request, timeout=60, context=TLS_CONTEXT) as response:
        metadata = {
            "url": url, "status": response.status,
            "etag": response.headers.get("ETag"),
            "lastModified": response.headers.get("Last-Modified"),
            "contentRange": response.headers.get("Content-Range"),
            "contentLength": response.headers.get("Content-Length"),
        }
        ranged = "Range" in headers
        if ranged and response.status != 206:
            raise RuntimeError(f"Server ignored requested range; body was not read: {url}")
        if ranged:
            match = re.fullmatch(r"bytes (\d+)-(\d+)/(\d+)", metadata["contentRange"] or "")
            if not match:
                raise RuntimeError("Missing/invalid Content-Range; body was not read")
            lo, hi, total = map(int, match.groups())
            if start is not None and (lo != start or hi != end):
                raise RuntimeError("HTTP range boundaries differ from requested range")
            if suffix is not None and (hi != total - 1 or hi - lo + 1 > suffix):
                raise RuntimeError("HTTP suffix range boundaries are invalid")
            metadata.update({"rangeStart": lo, "rangeEnd": hi, "packageBytes": total})
            if hi - lo + 1 > limit:
                raise RuntimeError("Requested range is too large; body was not read")
        if expected_identity:
            for key in ("etag", "lastModified"):
                if expected_identity.get(key) and metadata.get(key) != expected_identity[key]:
                    raise RuntimeError(f"Official ZIP changed during retrieval: {key}")
        declared = metadata["contentLength"]
        if declared and int(declared) > limit:
            raise RuntimeError("Response exceeds the configured size limit; body was not read")
        data = response.read(limit + 1)
        if len(data) > limit:
            raise RuntimeError("Response exceeds the configured size limit")
        if ranged and len(data) != metadata["rangeEnd"] - metadata["rangeStart"] + 1:
            raise RuntimeError("Truncated range response")
        metadata["bytesRead"] = len(data)
        return data, metadata


def zip_directory() -> tuple[dict, list[dict]]:
    tail, identity = fetch(ZIP_URL, suffix=65536, limit=65536)
    eocd = tail.rfind(b"PK\x05\x06")
    if eocd < 0 or eocd + 22 > len(tail):
        raise RuntimeError("ZIP end-of-central-directory not found")
    (_, disk, cd_disk, disk_count, count, cd_size, cd_offset,
     comment_size) = struct.unpack_from("<4s4H2IH", tail, eocd)
    if disk or cd_disk or disk_count != count or count == 65535:
        raise RuntimeError("Multi-volume or ZIP64 archive is not supported by this fetcher")
    if eocd + 22 + comment_size != len(tail):
        raise RuntimeError("ZIP end-of-central-directory length mismatch")
    relative = cd_offset - identity["rangeStart"]
    if relative >= 0 and relative + cd_size <= len(tail):
        central = tail[relative:relative + cd_size]
    else:
        central, _ = fetch(ZIP_URL, cd_offset, cd_offset + cd_size - 1,
                           limit=1024 * 1024, expected_identity=identity)
    entries = []
    cursor = 0
    while cursor < len(central):
        if central[cursor:cursor + 4] != b"PK\x01\x02":
            raise RuntimeError("Invalid ZIP central-directory entry")
        fields = struct.unpack_from("<4s6H3I5H2I", central, cursor)
        flags, method = fields[3:5]
        crc, compressed, uncompressed = fields[7:10]
        name_size, extra_size, entry_comment_size = fields[10:13]
        raw_name = central[cursor + 46:cursor + 46 + name_size]
        name = raw_name.decode("utf-8" if flags & 0x800 else "cp437")
        entries.append({
            "name": name, "flags": flags, "method": method,
            "crc32": f"{crc:08x}", "compressedBytes": compressed,
            "uncompressedBytes": uncompressed, "localHeaderOffset": fields[16],
        })
        cursor += 46 + name_size + extra_size + entry_comment_size
    if cursor != cd_size or len(entries) != count:
        raise RuntimeError("ZIP central-directory count or size mismatch")
    identity.update({
        "centralDirectoryBytes": cd_size, "centralDirectoryOffset": cd_offset,
        "centralDirectoryEntryCount": count, "fullPackageDownloaded": False,
        "fullPackageSha256": None,
    })
    return identity, entries


def extract_entry(entry: dict, identity: dict, cached: Path) -> bytes:
    if entry["uncompressedBytes"] > MAX_FONT_BYTES or entry["compressedBytes"] > MAX_FONT_BYTES:
        raise RuntimeError("Selected ZIP entry is larger than the permitted bound")
    if cached.is_file():
        data = cached.read_bytes()
        if len(data) == entry["uncompressedBytes"] and f"{binascii.crc32(data) & 0xffffffff:08x}" == entry["crc32"]:
            return data
        raise RuntimeError(f"Existing cache file failed ZIP CRC/size validation: {cached}")
    base = entry["localHeaderOffset"]
    header, _ = fetch(ZIP_URL, base, base + 29, limit=30, expected_identity=identity)
    if header[:4] != b"PK\x03\x04":
        raise RuntimeError("Invalid ZIP local file header")
    fields = struct.unpack("<4s5H3I2H", header)
    flags, method = fields[2:4]
    name_size, extra_size = fields[-2:]
    name_and_extra, _ = fetch(ZIP_URL, base + 30, base + 29 + name_size + extra_size,
                              limit=65536, expected_identity=identity)
    local_name = name_and_extra[:name_size].decode("utf-8" if flags & 0x800 else "cp437")
    if local_name != entry["name"] or method != entry["method"] or flags & 1:
        raise RuntimeError("Local header differs from central directory or is encrypted")
    payload_start = base + 30 + name_size + extra_size
    payload, _ = fetch(ZIP_URL, payload_start, payload_start + entry["compressedBytes"] - 1,
                       limit=MAX_FONT_BYTES, expected_identity=identity)
    if method == 8:
        data = zlib.decompress(payload, -15)
    elif method == 0:
        data = payload
    else:
        raise RuntimeError(f"Unsupported ZIP compression method: {method}")
    if len(data) != entry["uncompressedBytes"] or f"{binascii.crc32(data) & 0xffffffff:08x}" != entry["crc32"]:
        raise RuntimeError("Selected font failed official ZIP CRC32/length validation")
    cached.parent.mkdir(parents=True, exist_ok=True)
    cached.write_bytes(data)
    return data


def sfnt_metadata(data: bytes) -> dict:
    if data[:4] != b"\x00\x01\x00\x00":
        raise RuntimeError("Selected resource is not an original TrueType SFNT")
    count = struct.unpack_from(">H", data, 4)[0]
    tables = {}
    for i in range(count):
        tag, checksum, offset, length = struct.unpack_from(">4sIII", data, 12 + 16 * i)
        if offset + length > len(data):
            raise RuntimeError("SFNT table exceeds font bounds")
        tables[tag.decode("ascii")] = (offset, length)
    os2, os2_length = tables["OS/2"]
    if os2_length < 10:
        raise RuntimeError("OS/2 table is truncated")
    os2_version = struct.unpack_from(">H", data, os2)[0]
    weight, width, embedding = struct.unpack_from(">HHH", data, os2 + 4)
    name_offset, _ = tables["name"]
    _, name_count, strings_offset = struct.unpack_from(">HHH", data, name_offset)
    names = []
    for i in range(name_count):
        platform, encoding, language, name_id, length, offset = struct.unpack_from(
            ">HHHHHH", data, name_offset + 6 + i * 12)
        start = name_offset + strings_offset + offset
        raw = data[start:start + length]
        codec = "utf-16-be" if platform in (0, 3) else ("mac_roman" if platform == 1 else "latin-1")
        try:
            text = raw.decode(codec)
        except UnicodeDecodeError:
            text = raw.decode(codec, errors="replace")
        if name_id in (0, 1, 2, 3, 4, 6, 13, 14, 16, 17):
            names.append({"id": name_id, "platform": platform, "encoding": encoding,
                          "language": f"0x{language:04x}", "text": text})
    def preferred(name_id: int) -> str | None:
        found = [n for n in names if n["id"] == name_id]
        found.sort(key=lambda n: (n["language"] != "0x0409", n["platform"] != 3))
        return found[0]["text"] if found else None
    axes = []
    if "fvar" in tables:
        fvar_offset, _ = tables["fvar"]
        _, _, axes_offset, _, axes_count, axis_size, _, _ = struct.unpack_from(">8H", data, fvar_offset)
        for i in range(axes_count):
            axis = fvar_offset + axes_offset + i * axis_size
            tag, lo, default, hi, flags, name_id = struct.unpack_from(">4siiiHH", data, axis)
            axes.append({"tag": tag.decode("ascii"), "minimum": lo / 65536,
                         "default": default / 65536, "maximum": hi / 65536,
                         "flags": flags, "nameId": name_id})
    return {
        "sfntVersion": "0x00010000", "tableCount": count,
        "family": preferred(1), "subfamily": preferred(2),
        "fullName": preferred(4), "postScriptName": preferred(6),
        "typographicFamily": preferred(16), "typographicSubfamily": preferred(17),
        "copyright": preferred(0), "licenseDescription": preferred(13),
        "licenseInfoUrl": preferred(14), "os2Version": os2_version,
        "usWeightClass": weight, "usWidthClass": width, "fsType": embedding,
        "fvar": {"present": "fvar" in tables, "axes": axes},
        "nameRecords": names,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache-dir", type=Path, default=ROOT / "artifacts" / "misans-font-cache",
                        help="Local cache directory; use a D: path when C: space is limited")
    parser.add_argument("--stage-only", action="store_true",
                        help="Acquire/inspect in the cache without writing application font files")
    args = parser.parse_args()
    expected_path = DESTINATION / "SOURCE.json"
    expected = json.loads(expected_path.read_text(encoding="utf-8")) if expected_path.is_file() else None
    if expected is None and not args.stage_only:
        raise RuntimeError("Pinned SOURCE.json is missing. Restore it from source control before fetching application resources.")
    identity, entries = zip_directory()
    cache_key = sha256((str(identity["etag"]) + str(identity["lastModified"]) + str(identity["packageBytes"])).encode())[:16]
    cache = args.cache_dir.resolve() / cache_key
    cache.mkdir(parents=True, exist_ok=True)
    write_json(cache / "official-zip-directory.json", {"package": identity, "entries": entries})
    selected = []
    for filename, required_weight in SELECTION.items():
        entry_name = "MiSans/ttf/" + filename
        found = [entry for entry in entries if entry["name"] == entry_name]
        if len(found) != 1:
            raise RuntimeError(f"Official ZIP must contain exactly one {entry_name}")
        entry = found[0]
        data = extract_entry(entry, identity, cache / filename)
        metadata = sfnt_metadata(data)
        face = {"file": filename, "zipEntry": entry, "bytes": len(data),
                "sha256": sha256(data), **metadata}
        selected.append(face)
    package_licenses = [
        e for e in entries if not e["name"].endswith("/")
        and not e["name"].startswith("__MACOSX/")
        and re.search(r"(license|copyright|readme|许可|授权|协议|\.pdf$)", e["name"], re.I)
    ]
    license_cache = cache / LICENSE_FILENAME
    if license_cache.is_file():
        license_bytes = license_cache.read_bytes()
        license_metadata = {"url": LICENSE_URL, "status": "cached"}
    else:
        license_bytes, license_metadata = fetch(LICENSE_URL, limit=100000)
        if sha256(license_bytes) != LICENSE_SHA256:
            raise RuntimeError("Official license PDF changed; review the new terms before fetching fonts")
        license_cache.write_bytes(license_bytes)
    if sha256(license_bytes) != LICENSE_SHA256:
        raise RuntimeError("Cached official license PDF failed the pinned SHA256 check")
    candidate = {
        "schemaVersion": 1, "verifiedUtc": datetime.now(timezone.utc).isoformat(),
        "officialPackage": identity, "selectedFaces": selected,
        "packageLicenseEntries": package_licenses,
        "officialLicense": {
            **license_metadata, "file": LICENSE_FILENAME, "bytes": len(license_bytes),
            "sha256": sha256(license_bytes),
            "faqUrl": "https://hyperos.mi.com/font/zh/faq",
        },
        "policy": {
            "originalUnmodifiedStaticFonts": True, "systemFontInstallation": False,
            "subsetted": False, "renamed": False, "glyphsModified": False,
            "localApplicationEmbeddingOnly": True,
            "fontLicenseIsApplicationCodeLicense": False,
            "copyrightAndLicenseMustBeRetained": True,
            "softwareMustCreditMiSans": True,
        },
    }
    write_json(cache / "SOURCE.candidate.json", candidate)
    for face in selected:
        required_weight = SELECTION[face["file"]]
        if face["usWeightClass"] != required_weight or face["fvar"]["present"]:
            raise RuntimeError(f"Unexpected OS/2 weight/fvar for {face['file']}; metadata saved before stopping")
        if face["fsType"] & (0x0002 | 0x0200):
            raise RuntimeError(f"Unexpected embedding restrictions in {face['file']}")
    if expected:
        pinned = {face["file"]: face for face in expected["selectedFaces"]}
        if set(pinned) != set(SELECTION):
            raise RuntimeError("Pinned SOURCE.json face set differs from the four reviewed files")
        for face in selected:
            original = pinned[face["file"]]
            for field in ("sha256", "bytes", "usWeightClass", "family", "subfamily", "typographicFamily", "typographicSubfamily"):
                if face[field] != original[field]:
                    raise RuntimeError(f"Official font differs from reviewed SOURCE.json: {face['file']} / {field}")
            if face["zipEntry"]["crc32"] != original["zipEntry"]["crc32"]:
                raise RuntimeError(f"Official ZIP entry CRC differs from reviewed SOURCE.json: {face['file']}")
    if not args.stage_only:
        DESTINATION.mkdir(parents=True, exist_ok=True)
        for face in selected:
            source = cache / face["file"]
            target = DESTINATION / face["file"]
            if target.exists() and sha256(target.read_bytes()) != face["sha256"]:
                raise RuntimeError(f"Refusing to replace a different font resource: {target}")
            shutil.copyfile(source, target)
            if sha256(target.read_bytes()) != face["sha256"]:
                raise RuntimeError(f"Installed application resource failed SHA256: {target}")
        license_target = DESTINATION / LICENSE_FILENAME
        if license_target.exists() and sha256(license_target.read_bytes()) != LICENSE_SHA256:
            raise RuntimeError("Refusing to overwrite a different license PDF")
        shutil.copyfile(license_cache, license_target)
    receipt = {
        "status": "passed", "stageOnly": args.stage_only,
        "cache": str(cache), "destination": str(DESTINATION),
        "candidateManifest": str(cache / "SOURCE.candidate.json"),
        "fonts": [{key: face[key] for key in
                   ("file", "bytes", "sha256", "family", "subfamily", "typographicFamily",
                    "typographicSubfamily", "usWeightClass", "fsType", "fvar")}
                  for face in selected],
        "packageLicenseEntries": [e["name"] for e in package_licenses],
        "systemFontsChanged": False, "guiOpened": False,
    }
    write_json(cache / "last-fetch-receipt.json", receipt)
    print(json.dumps(receipt, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as exc:
        print(f"MiSans acquisition stopped: {exc}\n"
              "No system font installation is performed. Restore SOURCE.json or review "
              "official source changes; see Resources/Fonts/MiSans/README.md.",
              file=sys.stderr)
        sys.exit(1)
