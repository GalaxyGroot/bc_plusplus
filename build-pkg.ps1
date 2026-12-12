# Builds <pkgname>-<pkgver>-<arch>.pkg.tar.zst from this directory.
#
# No system-wide zstd install: this creates a throwaway uv-managed venv
# (.build-venv, gitignored-style build artifact, not part of the package
# payload) with the `zstandard` Python package, then runs
# scripts/build_pkg.py through that venv's python to do the actual work
# (regenerate .MTREE, tar the payload, zstd-compress it).

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$venv = Join-Path $root ".build-venv"

if (-not (Get-Command uv -ErrorAction SilentlyContinue)) {
    throw "build-pkg.ps1: 'uv' not found on PATH. Install it first (see https://docs.astral.sh/uv/)."
}

if (-not (Test-Path (Join-Path $venv "Scripts\python.exe"))) {
    Write-Host "build-pkg: creating venv at $venv"
    uv venv $venv
}

Write-Host "build-pkg: installing zstandard"
uv pip install --python (Join-Path $venv "Scripts\python.exe") zstandard | Out-Null

Write-Host "build-pkg: running scripts/build_pkg.py"
& (Join-Path $venv "Scripts\python.exe") (Join-Path $root "scripts\build_pkg.py")
