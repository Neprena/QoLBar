"""Build the Dalamud custom repository file (repo.json) for a QoLBar release.

Usage:
    python3 scripts/update_repo_json.py --manifest <QoLBar.json from latest.zip> --changelog CHANGELOG.md
        --repo Neprena/QoLBar (--out repo.json | --print-notes)

The version comes from the built manifest's AssemblyVersion; the changelog text is the CHANGELOG.md section
headed "## <version>".
"""
import argparse
import json
import re
import sys
import time
from pathlib import Path

_MANIFEST_FIELDS = ("Author", "Name", "InternalName", "AssemblyVersion", "Punchline", "Description",
                    "DalamudApiLevel", "IconUrl", "CategoryTags")


def changelog_section(markdown: str, version: str) -> str:
    """Return the text under "## <version>" up to the next "## " heading."""
    match = re.search(rf"^## {re.escape(version)}[ \t]*\n(.*?)(?=^## |\Z)", markdown, re.MULTILINE | re.DOTALL)
    if match is None:
        raise KeyError(f"no changelog section for {version}")
    return match.group(1).strip()


def build_entry(manifest: dict, repo: str, changelog: str, last_update: int) -> dict:
    entry = {field: manifest[field] for field in _MANIFEST_FIELDS if field in manifest}
    link = f"https://github.com/{repo}/releases/download/v{manifest['AssemblyVersion']}/latest.zip"
    entry.update({
        "ApplicableVersion": "any",
        "RepoUrl": f"https://github.com/{repo}",
        "DownloadLinkInstall": link,
        "DownloadLinkUpdate": link,
        "DownloadLinkTesting": link,
        "Changelog": changelog,
        "LastUpdate": last_update,
    })
    return entry


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--manifest", required=True, type=Path)
    parser.add_argument("--changelog", required=True, type=Path)
    parser.add_argument("--repo", required=True, help="owner/name of the GitHub repository")
    output = parser.add_mutually_exclusive_group(required=True)
    output.add_argument("--out", type=Path, help="repo.json to write")
    output.add_argument("--print-notes", action="store_true", help="print the changelog section and exit")
    args = parser.parse_args(argv)

    manifest = json.loads(args.manifest.read_text(encoding="utf-8-sig"))
    notes = changelog_section(args.changelog.read_text(encoding="utf-8"), manifest["AssemblyVersion"])
    if args.print_notes:
        print(notes)
        return 0

    entry = build_entry(manifest, args.repo, notes, int(time.time()))
    args.out.write_text(json.dumps([entry], indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
