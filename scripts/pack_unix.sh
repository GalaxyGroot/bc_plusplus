#!/usr/bin/env bash
# Usage: pack_unix.sh <rid>   (run from the repo root, after dotnet publish
# put sbc into out/sbc and gbc into out/gbc). Writes bc-plus-plus-<ver>-<rid>.tar.gz and
# prints its name as the last line.
set -eux
rid="$1"
ver=$(grep '^pkgver' .PKGINFO | sed 's/^pkgver *= *//' | tr -d '\r' | cut -d- -f1)
name="bc-plus-plus-${ver}-${rid}"
rm -rf "$name" "$name.tar.gz"
mkdir -p "$name/bin" "$name/share/bc"
ls -laR out | head -60 || true
cp out/sbc/sbc "$name/bin/sbc"
cp out/gbc/gbc "$name/bin/gbc"
cp usr/share/bc/scilib.bc usr/share/bc/scilib.help.txt usr/share/bc/gbc.help.txt "$name/share/bc/"
cp LICENSE "$name/LICENSE"
cp build/README-unix.txt "$name/README.txt"
chmod +x "$name/bin/sbc" "$name/bin/gbc"
tar -czf "$name.tar.gz" "$name"
ls -l "$name.tar.gz"
echo "$name"
