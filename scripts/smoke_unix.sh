#!/usr/bin/env bash
# Usage: smoke_unix.sh <package-name>   (tar.gz in the current directory)
set -eux
name="$1"
bc --version | head -1
rm -rf /tmp/t && mkdir -p /tmp/t && tar -xzf "$name.tar.gz" -C /tmp/t
d="/tmp/t/$name"
out=$(printf '2+2\nquit\n' | "$d/bin/sbc" -q);        echo "2+2 -> [$out]";      test "$out" = "4"
out=$(printf 'fact(5)\nquit\n' | "$d/bin/sbc" -q);    echo "fact(5) -> [$out]";  test "$out" = "120"
out=$(printf '1e3\nquit\n' | "$d/bin/sbc" -q);        echo "1e3 -> [$out]";      test "$out" = "1000"
stars=$(printf 'y = x\nquit\n' | "$d/bin/gbc" | grep -c '\*' || true)
echo "gbc rows with points: $stars"; test "$stars" -gt 0
