"""Check QoLBar's own signatures against a game executable after a patch.

Usage:
    python3 scripts/check_signatures.py --exe <ffxiv_dx11.exe> [--banned <bannedplugin.json>] [--root <repo>]

Every signature found in the C# sources (outside bin/, obj/ and tests/) is searched in the .text section of
the executable. A signature must match exactly once. Signatures from FFXIVClientStructs are not checked here:
Dalamud refuses to start on a game version it does not know, and each Dalamud update ships ClientStructs
validated for that version.

Exit code: 1 if a signature does not match exactly once, or if the project version is banned by Dalamud.
"""
import argparse
import json
import re
import struct
import sys
from collections import namedtuple
from pathlib import Path

Signature = namedtuple("Signature", "pattern optional origin")

_PATTERN = r'"([0-9A-Fa-f?]{2}(?: [0-9A-Fa-f?]{2})*)"'
_ATTRIBUTE = re.compile(r'Signature\(' + _PATTERN + r'([^)]*)\)')
# TryScan* and ScanAll* callers handle a missing or ambiguous match themselves, so those signatures are optional
_SCAN_CALL = re.compile(r'(Try)?Scan(All)?(?:Text|Data|Module)\(' + _PATTERN)
_VERSION = re.compile(r"<Version>\s*([0-9.]+)\s*</Version>")
_SKIPPED_DIRS = {"bin", "obj", "tests"}


def extract_signatures(source: str, origin: str) -> list:
    """Return the signatures declared in a C# source file, in order of appearance."""
    found = []
    for number, line in enumerate(source.splitlines(), start=1):
        where = f"{origin}:{number}"
        on_line = [(match.start(), Signature(match.group(1), "Fallibility.Fallible" in match.group(2), where))
                   for match in _ATTRIBUTE.finditer(line)]
        on_line += [(match.start(), Signature(match.group(3), bool(match.group(1) or match.group(2)), where))
                    for match in _SCAN_CALL.finditer(line)]
        found += [signature for _, signature in sorted(on_line, key=lambda item: item[0])]
    return found


def text_section(pe: bytes) -> tuple:
    """Return (RVA, raw bytes) of the .text section of a PE image."""
    pe_offset = struct.unpack_from("<I", pe, 0x3C)[0]
    if pe[pe_offset:pe_offset + 4] != b"PE\0\0":
        raise ValueError("not a PE image")
    section_count = struct.unpack_from("<H", pe, pe_offset + 6)[0]
    optional_size = struct.unpack_from("<H", pe, pe_offset + 20)[0]
    table = pe_offset + 24 + optional_size
    for index in range(section_count):
        offset = table + index * 40
        name = pe[offset:offset + 8].rstrip(b"\0")
        virtual_size, rva, raw_size, raw_offset = struct.unpack_from("<IIII", pe, offset + 8)
        if name == b".text":
            return rva, pe[raw_offset:raw_offset + min(virtual_size, raw_size)]
    raise ValueError("no .text section")


def _to_regex(pattern: str):
    parts = [b"." if token == "??" else re.escape(bytes([int(token, 16)])) for token in pattern.split()]
    # A zero-width lookahead also reports matches that overlap a previous one
    return re.compile(b"(?=" + b"".join(parts) + b")", re.DOTALL)


def find(text: bytes, pattern: str) -> list:
    """Return the offset of every match of a signature ("??" is a wildcard byte)."""
    return [match.start() for match in _to_regex(pattern).finditer(text)]


def read_version(csproj: str) -> str:
    match = _VERSION.search(csproj)
    if match is None:
        raise ValueError("no <Version> in the project file")
    return match.group(1)


def _version_key(version: str) -> tuple:
    parts = [int(part) for part in version.split(".")]
    return tuple(parts + [0] * (4 - len(parts)))


def ban_ceiling(banned: list, internal_name: str):
    """Return the highest banned version for a plugin, or None if it is not banned."""
    ceilings = [entry["AssemblyVersion"] for entry in banned
                if entry.get("Name") == internal_name and entry.get("AssemblyVersion")]
    return max(ceilings, key=_version_key) if ceilings else None


def is_banned(version: str, ceiling) -> bool:
    return ceiling is not None and _version_key(version) <= _version_key(ceiling)


def _source_files(root: Path):
    for path in sorted(root.rglob("*.cs")):
        if not _SKIPPED_DIRS.intersection(path.relative_to(root).parts[:-1]):
            yield path


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--exe", required=True, help="path to ffxiv_dx11.exe")
    parser.add_argument("--banned", help="path to Dalamud's bannedplugin.json")
    parser.add_argument("--root", default=Path(__file__).resolve().parent.parent, type=Path, help="repository root")
    args = parser.parse_args(argv)

    rva, text = text_section(Path(args.exe).read_bytes())
    failed = False
    for path in _source_files(args.root):
        for signature in extract_signatures(path.read_text(encoding="utf-8-sig"), path.relative_to(args.root).as_posix()):
            hits = find(text, signature.pattern)
            addresses = ",".join(f"0x{rva + hit:X}" for hit in hits[:4]) or "-"
            kind = "optional" if signature.optional else "essential"
            status = "OK  " if len(hits) == 1 else "FAIL"
            failed |= len(hits) != 1
            print(f"{status} {len(hits):3d}  {addresses:<12} {kind:<9} {signature.origin:<16} {signature.pattern}")

    version = read_version((args.root / "QoLBar.csproj").read_text(encoding="utf-8-sig"))
    if args.banned:
        ceiling = ban_ceiling(json.loads(Path(args.banned).read_text(encoding="utf-8-sig")), "QoLBar")
        if is_banned(version, ceiling):
            print(f"FAIL version {version} is banned by Dalamud (QoLBar <= {ceiling})")
            failed = True
        else:
            print(f"OK   version {version} is not banned (QoLBar ban ceiling: {ceiling or 'none'})")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
