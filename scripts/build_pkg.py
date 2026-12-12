#!/usr/bin/env python3
"""Package this directory into <pkgname>-<pkgver>-<arch>.pkg.tar.zst.

Only the actual pacman payload is included: .PKGINFO, .BUILDINFO, a
freshly regenerated .MTREE, and everything under usr/. Dev-only files
(README.md, GBC_PLAN.md, src/, scripts/, the build venv) are excluded,
same as a real pacman package never ships its own build scripts.

Run via build-pkg.ps1, which sets up the uv-managed venv this needs
(zstandard) and then invokes this script with that venv's python.
"""

import gzip
import hashlib
import io
import re
import sys
import tarfile
from pathlib import Path

import zstandard

ROOT = Path(__file__).resolve().parent.parent
PKGINFO = ROOT / ".PKGINFO"
BUILDINFO = ROOT / ".BUILDINFO"
MTREE = ROOT / ".MTREE"
PAYLOAD_DIR = ROOT / "usr"


def read_pkginfo_field(name):
    text = PKGINFO.read_text(encoding="utf-8")
    m = re.search(rf"^{name}\s*=\s*(.+)$", text, re.MULTILINE)
    if not m:
        raise SystemExit(f"build_pkg: {name} not found in .PKGINFO")
    return m.group(1).strip()


def iter_payload_paths():
    """Yields (path, is_dir) for everything that goes in the archive,
    in a stable sorted order: metadata files first, then usr/ walked
    depth-first with directories before their contents."""
    yield PKGINFO, False
    yield BUILDINFO, False
    # .MTREE itself is added by the caller after this function runs,
    # since it doesn't describe itself.
    for p in sorted(PAYLOAD_DIR.rglob("*")):
        yield p, p.is_dir()


def build_mtree():
    """Regenerates .MTREE from the current on-disk payload (this is
    what makes the shipped MTREE accurate for sbc/gbc, not just the
    original bc/dc files the extracted package started with)."""
    lines = ["#mtree"]
    lines.append("/set type=file uid=0 gid=0 mode=644")
    for path, is_dir in iter_payload_paths():
        rel = "./" + path.relative_to(ROOT).as_posix()
        mtime = f"{path.stat().st_mtime:.1f}"
        if is_dir:
            continue
        size = path.stat().st_size
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        lines.append(f"{rel} time={mtime} size={size} sha256digest={digest}")

    lines.append("/set mode=755")
    for path, is_dir in iter_payload_paths():
        if not is_dir:
            continue
        rel = "./" + path.relative_to(ROOT).as_posix()
        mtime = f"{path.stat().st_mtime:.1f}"
        lines.append(f"{rel} time={mtime} type=dir")

    mtree_text = "\n".join(lines) + "\n"
    MTREE.write_bytes(gzip.compress(mtree_text.encode("utf-8")))
    print(f"build_pkg: regenerated .MTREE ({len(lines) - 2} entries)")


def _normalize(ti):
    """Fixed ownership and modes so the archive is the same whether it is
    built on Windows or on a Linux runner (checkout there loses exec bits)."""
    ti.uid = ti.gid = 0
    ti.uname = ti.gname = "root"
    ti.mtime = int(ti.mtime)
    if ti.isdir() or ti.name.startswith("usr/bin/"):
        ti.mode = 0o755
    else:
        ti.mode = 0o644
    return ti


def build_tar():
    """Builds the uncompressed pacman-layout tar in memory, GNU format
    to match what real makepkg produces."""
    buf = io.BytesIO()
    with tarfile.open(fileobj=buf, mode="w", format=tarfile.GNU_FORMAT) as tf:
        for name in (".PKGINFO", ".BUILDINFO", ".MTREE"):
            tf.add(ROOT / name, arcname=name, filter=_normalize)
        for path in sorted(PAYLOAD_DIR.rglob("*")):
            tf.add(path, arcname=path.relative_to(ROOT).as_posix(), recursive=False, filter=_normalize)
    return buf.getvalue()


def main():
    if not PKGINFO.exists():
        raise SystemExit(f"build_pkg: {PKGINFO} not found")
    if not PAYLOAD_DIR.exists():
        raise SystemExit(f"build_pkg: {PAYLOAD_DIR} not found")

    pkgname = read_pkginfo_field("pkgname")
    pkgver = read_pkginfo_field("pkgver")
    arch = read_pkginfo_field("arch")

    build_mtree()
    tar_bytes = build_tar()

    out_name = f"{pkgname}-{pkgver}-{arch}.pkg.tar.zst"
    out_path = ROOT / out_name
    cctx = zstandard.ZstdCompressor(level=19)
    out_path.write_bytes(cctx.compress(tar_bytes))

    print(f"build_pkg: wrote {out_path} ({out_path.stat().st_size:,} bytes)")


if __name__ == "__main__":
    sys.exit(main())
